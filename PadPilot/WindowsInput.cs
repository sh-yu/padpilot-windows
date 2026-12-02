using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PadPilot;

internal static class Gamepad
{
    public static bool Read(int slot, out PadState pad)
    {
        pad = default;
        if (XInputGetState((uint)slot, out var state) != 0)
            return false;

        pad = new((Button)(state.Buttons & 0xF3FF), state.LX, state.LY, state.RX, state.RY,
            state.LeftTrigger, state.RightTrigger);
        return true;
    }

    [DllImport("xinput1_4.dll", ExactSpelling = true)]
    private static extern uint XInputGetState(uint slot, out XInputState state);

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LX, LY, RX, RY;
    }
}

internal enum TextDelivery { Complete, Blocked, Partial, TargetChanged }

internal sealed class WindowsInput(Action<bool> openPadKeyboard) : IDesktopInput
{
    private const uint KeyUp = 0x0002;
    private const uint ExtendedKey = 0x0001;
    private const uint UnicodeKey = 0x0004;
    private const uint MoveRelative = 0x0001;
    private const uint Wheel = 0x0800;
    private const uint HorizontalWheel = 0x1000;
    private static readonly int InputSize = Marshal.SizeOf<Input>();
    private readonly Input[] batch = new Input[6];
    private readonly Dictionary<ActionKey, Input[]> pendingReleases = [];
    private readonly Input[] single = new Input[1];

    public void Move(int x, int y) => Send(Mouse(MoveRelative, x, y));

    public void Scroll(int horizontalDelta, int verticalDelta)
    {
        if (verticalDelta != 0)
            Send(Mouse(Wheel, data: verticalDelta));
        if (horizontalDelta != 0)
            Send(Mouse(HorizontalWheel, data: horizontalDelta));
    }

    public bool Set(ActionKey action, bool down)
    {
        if (down)
            return Send(Event(action, true));
        if (!pendingReleases.TryGetValue(action, out var remaining))
            return action >= ActionKey.OnScreenKeyboard || Send(Event(action, false));

        var released = (int)SendInput((uint)remaining.Length, remaining, InputSize);
        if (released < remaining.Length)
        {
            pendingReleases[action] = remaining[released..];
            return false;
        }

        pendingReleases.Remove(action);
        return true;
    }

    public bool Tap(ActionKey action)
    {
        if (action is ActionKey.PadKeyboard or ActionKey.AddressAndPadKeyboard)
        {
            openPadKeyboard(action == ActionKey.AddressAndPadKeyboard);
            return true;
        }

        if (action is ActionKey.OnScreenKeyboard or ActionKey.AddressAndKeyboard)
        {
            if (action == ActionKey.AddressAndKeyboard && !Shortcut(action, 0x4C, Control))
                return false;

            OpenKeyboard();
            return true;
        }

        if (action is ActionKey.ScrollUp or ActionKey.ScrollDown)
        {
            Scroll(0, action == ActionKey.ScrollUp ? 120 : -120);
            return true;
        }

        var (key, modifiers, extended) = action switch
        {
            ActionKey.WebBack => (0x25, Alt, true),
            ActionKey.WebForward => (0x27, Alt, true),
            ActionKey.AddressBar => (0x4C, Control, false),
            ActionKey.PreviousTab => (0x21, Control, true),
            ActionKey.NextTab => (0x22, Control, true),
            ActionKey.NewTab => (0x54, Control, false),
            ActionKey.CloseTab => (0x57, Control, false),
            ActionKey.ReopenTab => (0x54, Control | Shift, false),
            ActionKey.FindOnPage => (0x46, Control, false),
            ActionKey.Reload => (0x74, 0, false),
            ActionKey.ZoomIn => (0x6B, Control, false),
            ActionKey.ZoomOut => (0x6D, Control, false),
            ActionKey.ZoomReset => (0x30, Control, false),
            ActionKey.Bookmark => (0x44, Control, false),
            ActionKey.Downloads => (0x4A, Control, false),
            ActionKey.History => (0x48, Control, false),
            ActionKey.PageTop => (0x24, Control, true),
            ActionKey.PageBottom => (0x23, Control, true),
            ActionKey.Copy => (0x43, Control, false),
            ActionKey.Paste => (0x56, Control, false),
            ActionKey.SelectAll => (0x41, Control, false),
            _ => (0, 0, false)
        };
        if (key != 0)
            return Shortcut(action, key, modifiers, extended);

        batch[0] = Event(action, true);
        batch[1] = Event(action, false);
        return SendInput(2, batch, InputSize) != 1;
    }

    public TextDelivery SendText(nint target, string text, bool enter)
    {
        var inputs = new Input[text.Length * 2 + (enter ? 2 : 0)];
        for (var index = 0; index < text.Length; index++)
        {
            inputs[index * 2] = UnicodeEvent(text[index], down: true);
            inputs[index * 2 + 1] = UnicodeEvent(text[index], down: false);
        }
        if (enter)
        {
            inputs[^2] = KeyEvent(0x0D, extended: false, down: true);
            inputs[^1] = KeyEvent(0x0D, extended: false, down: false);
        }

        if (target == 0 || ForegroundWindow.Get().Window != target)
            return TextDelivery.TargetChanged;
        if (ModifierKeys.Any(modifier => GetAsyncKeyState(modifier.Key) < 0) ||
            GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0)
            return TextDelivery.Blocked;

        var sent = (int)SendInput((uint)inputs.Length, inputs, InputSize);
        if ((sent & 1) != 0)
            Send(inputs[sent]); // Try to release a key from an incomplete pair.
        return sent == inputs.Length ? TextDelivery.Complete : sent == 0 ? TextDelivery.Blocked : TextDelivery.Partial;
    }

    private static Input UnicodeEvent(char value, bool down) => new()
    {
        Type = 1,
        Data = new InputData
        {
            Keyboard = new KeyboardInput { ScanCode = value, Flags = UnicodeKey | (down ? 0 : KeyUp) }
        }
    };

    private const int Control = 1;
    private const int Shift = 2;
    private const int Alt = 4;
    private static readonly (int Flag, int Key, int LeftKey)[] ModifierKeys =
        [(Control, 0x11, 0xA2), (Shift, 0x10, 0xA0), (Alt, 0x12, 0xA4)];

    public bool TryFocusAddress(nint target)
    {
        if (ForegroundWindow.Get().Window != target)
            return false;
        if (!Shortcut(ActionKey.AddressBar, 0x4C, Control, extended: false, out var delivered))
            Set(ActionKey.AddressBar, false);
        return delivered;
    }

    private bool Shortcut(ActionKey action, int key, int modifiers, bool extended = false) =>
        Shortcut(action, key, modifiers, extended, out _);

    private bool Shortcut(ActionKey action, int key, int modifiers, bool extended, out bool delivered)
    {
        delivered = false;
        Span<int> pressed = stackalloc int[2];
        var count = 0;
        foreach (var (flag, generic, left) in ModifierKeys)
        {
            var alreadyDown = GetAsyncKeyState(generic) < 0;
            if ((modifiers & flag) != 0)
            {
                if (!alreadyDown)
                    pressed[count++] = left;
            }
            else if (alreadyDown)
            {
                return true;
            }
        }
        if (GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0 || GetAsyncKeyState(key) < 0)
            return true;

        for (var index = 0; index < count; index++)
            batch[index] = KeyEvent(pressed[index], extended: false, down: true);
        batch[count] = KeyEvent(key, extended, down: true);
        batch[count + 1] = KeyEvent(key, extended, down: false);
        for (var index = 0; index < count; index++)
            batch[count + 2 + index] = KeyEvent(pressed[count - index - 1], extended: false, down: false);

        var length = (count + 1) * 2;
        var sent = (int)SendInput((uint)length, batch, InputSize);
        delivered = sent == length;
        var releaseStart = Math.Max(sent, length - sent);
        if (releaseStart < length)
        {
            pendingReleases[action] = batch[releaseStart..length];
            return false;
        }

        return true;
    }

    private static void OpenKeyboard()
    {
        try
        {
            using var keyboard = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "osk.exe"))
            {
                UseShellExecute = true
            });
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            System.Media.SystemSounds.Exclamation.Play();
            Debug.WriteLine(error.Message);
        }
    }

    private bool Send(Input input)
    {
        single[0] = input;
        return SendInput(1, single, InputSize) == 1;
    }

    private static Input Event(ActionKey action, bool down)
    {
        var mouseFlag = action switch
        {
            ActionKey.LeftClick => down ? 0x0002u : 0x0004u,
            ActionKey.RightClick => down ? 0x0008u : 0x0010u,
            ActionKey.MiddleClick => down ? 0x0020u : 0x0040u,
            _ => 0u
        };
        if (mouseFlag != 0)
            return Mouse(mouseFlag);

        var (key, extended) = action switch
        {
            ActionKey.Enter => (0x0D, false), ActionKey.Escape => (0x1B, false),
            ActionKey.Tab => (0x09, false), ActionKey.Space => (0x20, false),
            ActionKey.Backspace => (0x08, false), ActionKey.Up => (0x26, true),
            ActionKey.Down => (0x28, true), ActionKey.Left => (0x25, true),
            ActionKey.Right => (0x27, true), ActionKey.PageUp => (0x21, true),
            ActionKey.PageDown => (0x22, true), ActionKey.Home => (0x24, true),
            ActionKey.End => (0x23, true), ActionKey.Shift => (0xA0, false),
            ActionKey.Ctrl => (0xA2, false), ActionKey.Alt => (0xA4, false),
            ActionKey.Windows => (0x5B, true), ActionKey.VolumeUp => (0xAF, true),
            ActionKey.VolumeDown => (0xAE, true), ActionKey.Mute => (0xAD, true),
            ActionKey.PlayPause => (0xB3, true), ActionKey.PreviousTrack => (0xB1, true),
            ActionKey.NextTrack => (0xB0, true),
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

        return KeyEvent(key, extended, down);
    }

    private static Input KeyEvent(int key, bool extended, bool down) => new()
    {
        Type = 1,
        Data = new InputData
        {
            Keyboard = new KeyboardInput
            {
                VirtualKey = (ushort)key,
                Flags = (down ? 0 : KeyUp) | (extended ? ExtendedKey : 0)
            }
        }
    };

    private static Input Mouse(uint flags, int x = 0, int y = 0, int data = 0) => new()
    {
        Data = new InputData { Mouse = new MouseInput { X = x, Y = y, Data = data, Flags = flags } }
    };

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int size);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetAsyncKeyState(int virtualKey);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y, Data;
        public uint Flags, Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey, ScanCode;
        public uint Flags, Time;
        public nint ExtraInfo;
    }
}

internal static class ForegroundWindow
{
    public static (nint Window, uint ProcessId) Get()
    {
        var window = GetForegroundWindow();
        GetWindowThreadProcessId(window, out var processId);
        return (window, processId);
    }

    public static string? Executable(uint processId)
    {
        if (processId == 0)
            return null;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName + ".exe";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    public static bool IsFullscreen(nint window)
    {
        if (window == 0 || window == GetShellWindow())
            return false;

        var title = new StringBuilder(128);
        GetClassNameW(window, title, title.Capacity);
        if (title.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            return false;
        if (IsZoomed(window) && (GetWindowLongW(window, -16) & 0x00C00000) == 0x00C00000)
            return false;
        if (DwmGetWindowAttribute(window, 9, out var bounds, Marshal.SizeOf<Rect>()) != 0 &&
            !GetWindowRect(window, out bounds))
            return false;

        var monitor = Screen.FromHandle(window).Bounds;
        return bounds.Left <= monitor.Left && bounds.Top <= monitor.Top &&
            bounds.Right >= monitor.Right && bounds.Bottom >= monitor.Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", ExactSpelling = true)] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", ExactSpelling = true)] private static extern nint GetShellWindow();
    [DllImport("user32.dll", ExactSpelling = true)] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, StringBuilder name, int length);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out Rect value, int size);
}
