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

internal readonly record struct Mapping(Button Button, string Label, ActionKey Default);

internal readonly record struct PadState(Button Buttons, short LX, short LY, short RX, short RY, byte LT = 0, byte RT = 0)
{
    public Button DigitalButtons(int threshold, Button previous = 0)
    {
        var buttons = Buttons;
        if (LT >= threshold - ((previous & Button.LT) != 0 ? 8 : 0))
            buttons |= Button.LT;
        if (RT >= threshold - ((previous & Button.RT) != 0 ? 8 : 0))
            buttons |= Button.RT;
        return buttons;
    }
}

internal interface IDesktopInput
{
    bool Set(ActionKey action, bool down);
    bool Tap(ActionKey action);
    void Move(int x, int y);
    void Scroll(int horizontalDelta, int verticalDelta);
}

internal sealed class InputEngine(IDesktopInput desktop)
{
    private const Button PauseChord = Button.LeftStick | Button.RightStick;
    private readonly HashSet<ActionKey> held = [];
    private readonly HashSet<ActionKey> desired = [];
    private readonly HashSet<ActionKey> taps = [];
    private readonly double[] buttonTime = new double[Profile.Mappings.Length];
    private readonly double[] repeatAfter = new double[Profile.Mappings.Length];
    private Button previous;
    private Button longFired;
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

    public void Update(PadState pad, Profile profile, double seconds)
    {
        var left = Stick(pad.LX, pad.LY, profile.PointerDeadzone, profile.PointerCurve);
        var right = Stick(profile.HorizontalScroll ? pad.RX : (short)0, pad.RY, profile.ScrollDeadzone, profile.ScrollCurve);
        var buttons = pad.DigitalButtons(profile.TriggerThreshold, previous);

        if (!armed)
        {
            ReleaseAll();
            armed = held.Count == 0 && buttons == 0 && left == Vector2.Zero && right == Vector2.Zero;
            return;
        }

        desired.Clear();
        taps.Clear();
        for (var index = 0; index < Profile.Mappings.Length; index++)
        {
            var mapping = Profile.Mappings[index];
            var down = (buttons & mapping.Button) != 0;
            var wasDown = (previous & mapping.Button) != 0;
            if (down || wasDown)
                ReadBinding(index, mapping.Button, profile.BindingFor(mapping), profile, down, wasDown, seconds * 1000);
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
        previous = buttons;

        var elapsed = (float)Math.Clamp(seconds, 0, 0.05);
        var speed = (buttons & Button.LeftStick) != 0 ? profile.PointerSpeed * (profile.PrecisionPercent / 100f) : profile.PointerSpeed;
        var pointer = Integrate(left * new Vector2(1, profile.InvertPointerY ? 1 : -1), speed * elapsed, ref pointerRemainder);
        if (pointer != (0, 0))
            desktop.Move(pointer.X, pointer.Y);

        var quantum = profile.FineScroll ? 15 : 120;
        var scroll = Integrate(right * new Vector2(1, profile.InvertScrollY ? -1 : 1),
            profile.ScrollSpeed * 120f / quantum * elapsed, ref scrollRemainder);
        if (scroll != (0, 0))
            desktop.Scroll(scroll.X * quantum, scroll.Y * quantum);
    }

    private void ReadBinding(int index, Button button, Binding binding, Profile profile, bool down, bool wasDown, double milliseconds)
    {
        if (down && !wasDown)
        {
            buttonTime[index] = 0;
            repeatAfter[index] = profile.RepeatDelayMs;
            longFired &= ~button;
        }
        else if (down)
        {
            buttonTime[index] += milliseconds;
        }

        if (binding.LongAction != ActionKey.None)
        {
            if (down && (longFired & button) == 0 && buttonTime[index] >= profile.LongPressMs)
            {
                taps.Add(binding.LongAction);
                longFired |= button;
            }
            else if (!down && (longFired & button) == 0 && binding.Action != ActionKey.None)
            {
                taps.Add(binding.Action);
            }
            return;
        }

        if (!down || binding.Action == ActionKey.None)
            return;
        if (binding.Mode == ButtonMode.Hold && !Actions.PressOnly(binding.Action))
        {
            desired.Add(binding.Action);
            return;
        }
        if (!wasDown)
        {
            taps.Add(binding.Action);
            return;
        }
        if (binding.Mode == ButtonMode.Repeat && Actions.CanRepeat(binding.Action) && buttonTime[index] >= repeatAfter[index])
        {
            taps.Add(binding.Action);
            repeatAfter[index] = buttonTime[index] + profile.RepeatIntervalMs;
        }
    }

    public void Suspend()
    {
        ReleaseAll();
        previous = longFired = 0;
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

    private static Vector2 Stick(short x, short y, int deadzone, Curve curve)
    {
        var value = new Vector2(x / (x < 0 ? 32768f : 32767f), y / (y < 0 ? 32768f : 32767f));
        var length = value.Length();
        var cutoff = deadzone / 100f;
        if (length <= cutoff)
            return Vector2.Zero;

        var magnitude = (Math.Min(1, length) - cutoff) / (1 - cutoff);
        var speed = curve switch
        {
            Curve.Linear => magnitude,
            Curve.Precise => magnitude * magnitude * magnitude,
            _ => magnitude * magnitude
        };
        return value / length * speed;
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
