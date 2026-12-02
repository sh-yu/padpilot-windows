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

        var buttons = (Button)(state.Buttons & 0xF3FF);
        if (state.LeftTrigger >= 30)
            buttons |= Button.LT;
        if (state.RightTrigger >= 30)
            buttons |= Button.RT;
        pad = new(buttons, state.LX, state.LY, state.RX, state.RY);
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

internal sealed class WindowsInput : IDesktopInput
{
    private const uint KeyUp = 0x0002;
    private const uint ExtendedKey = 0x0001;
    private const uint MoveRelative = 0x0001;
    private const uint Wheel = 0x0800;
    private const uint HorizontalWheel = 0x1000;
    private static readonly int InputSize = Marshal.SizeOf<Input>();
    private readonly Input[] pair = new Input[2];
    private readonly Input[] single = new Input[1];

    public void Move(int x, int y) => Send(Mouse(MoveRelative, x, y));

    public void Scroll(int horizontal, int vertical)
    {
        if (vertical != 0)
            Send(Mouse(Wheel, data: 120 * vertical));
        if (horizontal != 0)
            Send(Mouse(HorizontalWheel, data: 120 * horizontal));
    }

    public bool Set(ActionKey action, bool down) => Send(Event(action, down));

    // An incomplete pair can leave a key held. Let the engine retry its release.
    public bool Tap(ActionKey action)
    {
        if (action == ActionKey.OnScreenKeyboard)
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
            return true;
        }

        pair[0] = Event(action, true);
        pair[1] = Event(action, false);
        return SendInput(2, pair, InputSize) != 1;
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

        return new Input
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
    }

    private static Input Mouse(uint flags, int x = 0, int y = 0, int data = 0) => new()
    {
        Data = new InputData { Mouse = new MouseInput { X = x, Y = y, Data = data, Flags = flags } }
    };

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int size);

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
    public static bool IsFullscreen()
    {
        var window = GetForegroundWindow();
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
    [DllImport("user32.dll", ExactSpelling = true)] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern int GetWindowLongW(nint window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, StringBuilder name, int length);
    [DllImport("user32.dll", ExactSpelling = true)] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out Rect value, int size);
}
