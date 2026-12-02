using System.Numerics;

namespace PadPilot;

[Flags]
internal enum Button : uint
{
    Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008,
    Menu = 0x0010, View = 0x0020, LeftStick = 0x0040, RightStick = 0x0080,
    LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000,
    LT = 0x10000, RT = 0x20000
}

internal enum ActionKey
{
    None, LeftClick, RightClick, MiddleClick, Enter, Escape, Tab, Space, Backspace,
    Up, Down, Left, Right, PageUp, PageDown, Home, End, Shift, Ctrl, Alt, Windows,
    VolumeUp, VolumeDown, Mute, PlayPause, PreviousTrack, NextTrack, OnScreenKeyboard
}

internal readonly record struct Mapping(Button Button, string Label, ActionKey Default);

internal sealed record Settings
{
    public int PointerSpeed { get; init; } = 1300;
    public int ScrollSpeed { get; init; } = 14;
    public int Deadzone { get; init; } = 22;
    public bool PauseInFullscreen { get; init; }
    public bool StartWithWindows { get; init; }
    public Dictionary<Button, ActionKey> Bindings { get; init; } = [];

    public static readonly Mapping[] Mappings =
    [
        new(Button.A, "A", ActionKey.LeftClick), new(Button.B, "B", ActionKey.RightClick),
        new(Button.X, "X", ActionKey.MiddleClick), new(Button.Y, "Y", ActionKey.Escape),
        new(Button.LB, "LB", ActionKey.Backspace), new(Button.RB, "RB", ActionKey.Enter),
        new(Button.LT, "LT", ActionKey.VolumeDown), new(Button.RT, "RT", ActionKey.VolumeUp),
        new(Button.Up, "방향 패드 ↑", ActionKey.Up), new(Button.Down, "방향 패드 ↓", ActionKey.Down),
        new(Button.Left, "방향 패드 ←", ActionKey.Left), new(Button.Right, "방향 패드 →", ActionKey.Right),
        new(Button.View, "보기", ActionKey.Tab), new(Button.Menu, "메뉴", ActionKey.PlayPause)
    ];

    public ActionKey Binding(Mapping mapping) => Bindings.GetValueOrDefault(mapping.Button, mapping.Default);
}

internal readonly record struct PadState(Button Buttons, short LX, short LY, short RX, short RY);

internal interface IDesktopInput
{
    bool Set(ActionKey action, bool down);
    bool Tap(ActionKey action);
    void Move(int x, int y);
    void Scroll(int horizontal, int vertical);
}

internal sealed class InputEngine(IDesktopInput desktop)
{
    private const Button PauseChord = Button.LeftStick | Button.RightStick;
    private readonly HashSet<ActionKey> held = [];
    private readonly HashSet<ActionKey> desired = [];
    private readonly HashSet<ActionKey> taps = [];
    private Button previous;
    private bool armed;
    private bool chordAllowed;
    private Vector2 pointerRemainder;
    private Vector2 scrollRemainder;

    public bool ToggleRequested(PadState pad)
    {
        var chordDown = (pad.Buttons & PauseChord) == PauseChord;
        if (!chordDown)
        {
            chordAllowed = true;
            return false;
        }

        var requested = chordAllowed;
        chordAllowed = false;
        return requested;
    }

    public void Update(PadState pad, Settings settings, double seconds)
    {
        var left = Stick(pad.LX, pad.LY, settings.Deadzone);
        var right = Stick(pad.RX, pad.RY, settings.Deadzone);

        if (!armed)
        {
            ReleaseAll();
            armed = held.Count == 0 && pad.Buttons == 0 && left == Vector2.Zero && right == Vector2.Zero;
            return;
        }

        desired.Clear();
        taps.Clear();
        foreach (var mapping in Settings.Mappings)
        {
            if ((pad.Buttons & mapping.Button) == 0)
                continue;

            var action = settings.Binding(mapping);
            if (action == ActionKey.None)
                continue;

            if (action is >= ActionKey.VolumeUp and <= ActionKey.OnScreenKeyboard)
            {
                if ((previous & mapping.Button) == 0)
                    taps.Add(action);
            }
            else
            {
                desired.Add(action);
            }
        }

        ReleaseUndesired(modifiers: false);
        ReleaseUndesired(modifiers: true);
        PressDesired(modifiers: true);
        PressDesired(modifiers: false);
        foreach (var action in taps)
        {
            if (!held.Contains(action) && !desktop.Tap(action))
                held.Add(action);
        }
        previous = pad.Buttons;

        var elapsed = (float)Math.Clamp(seconds, 0, 0.05);
        var pointer = Integrate(left * new Vector2(1, -1), settings.PointerSpeed * elapsed, ref pointerRemainder);
        if (pointer != (0, 0))
            desktop.Move(pointer.X, pointer.Y);

        var scroll = Integrate(right, settings.ScrollSpeed * elapsed, ref scrollRemainder);
        if (scroll != (0, 0))
            desktop.Scroll(scroll.X, scroll.Y);
    }

    public void Suspend()
    {
        ReleaseAll();
        previous = 0;
        armed = false;
        pointerRemainder = scrollRemainder = Vector2.Zero;
    }

    public void ResetController()
    {
        Suspend();
        chordAllowed = false;
    }

    private void ReleaseAll()
    {
        desired.Clear();
        ReleaseUndesired(modifiers: false);
        ReleaseUndesired(modifiers: true);
    }

    private void ReleaseUndesired(bool modifiers) => held.RemoveWhere(action =>
        IsModifier(action) == modifiers && !desired.Contains(action) && desktop.Set(action, false));

    private void PressDesired(bool modifiers)
    {
        foreach (var action in desired)
        {
            if (IsModifier(action) == modifiers && !held.Contains(action) && desktop.Set(action, true))
                held.Add(action);
        }
    }

    private static bool IsModifier(ActionKey action) => action is >= ActionKey.Shift and <= ActionKey.Windows;

    private static Vector2 Stick(short x, short y, int deadzone)
    {
        var value = new Vector2(x / (x < 0 ? 32768f : 32767f), y / (y < 0 ? 32768f : 32767f));
        var length = value.Length();
        var cutoff = deadzone / 100f;
        if (length <= cutoff)
            return Vector2.Zero;

        var magnitude = (Math.Min(1, length) - cutoff) / (1 - cutoff);
        return value / length * (magnitude * magnitude);
    }

    private static (int X, int Y) Integrate(Vector2 value, float scale, ref Vector2 remainder)
    {
        if (value.X == 0 || Math.Sign(value.X) != Math.Sign(remainder.X))
            remainder.X = 0;
        if (value.Y == 0 || Math.Sign(value.Y) != Math.Sign(remainder.Y))
            remainder.Y = 0;

        var distance = remainder + value * scale;
        var whole = ((int)distance.X, (int)distance.Y);
        remainder = distance - new Vector2(whole.Item1, whole.Item2);
        return whole;
    }
}
