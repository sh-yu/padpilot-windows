using PadPilot;

var desktop = new RecordingInput();
var engine = new InputEngine(desktop);
var settings = new Settings();
var neutral = default(PadState);
var click = neutral with { Buttons = Button.A };

engine.Update(click, settings, 0.015);
Check(desktop.Held.Count == 0, "A held at connect must not click");
engine.Update(neutral, settings, 0.015);
engine.Update(click, settings, 0.015);
Check(desktop.Held.SetEquals([ActionKey.LeftClick]), "A must hold the left mouse button");
engine.Update(click with { LX = 32767, LY = 12000 }, settings, 0.015);
Check(desktop.Pointer is (> 0, < 0) && desktop.Held.Contains(ActionKey.LeftClick), "Moving while holding A must drag");

desktop.RejectNextRelease = true;
engine.Suspend();
Check(desktop.Held.Count == 1, "Simulated Windows rejection must leave a pending release");
engine.Suspend();
Check(desktop.Held.Count == 0, "Suspending again must retry a pending release");
engine.Update(click, settings, 0.015);
Check(desktop.Held.Count == 0, "Resuming while holding A must not click");
engine.Update(neutral, settings, 0.015);

var chord = neutral with { Buttons = Button.LeftStick | Button.RightStick };
Check(!engine.ToggleRequested(chord), "An already held chord must not toggle on startup");
Check(!engine.ToggleRequested(neutral), "Neutral must not toggle");
Check(engine.ToggleRequested(chord), "Pressing both sticks must request a toggle");
Check(!engine.ToggleRequested(chord), "Holding both sticks must not toggle repeatedly");
engine.ResetController();
Check(!engine.ToggleRequested(chord), "A replacement pad must release the chord before toggling");

engine.Update(neutral, settings, 0.015);
desktop.Pointer = default;
engine.Update(neutral with { LX = 3000, LY = -3000 }, settings, 0.05);
Check(desktop.Pointer == (0, 0), "Stick drift inside the deadzone must be ignored");
for (var frame = 0; frame < 30; frame++)
    engine.Update(neutral with { RX = 32767, RY = 32767 }, settings, 0.015);
Check(desktop.Wheel is (> 0, > 0), "Right stick must accumulate sub-frame scroll in both axes");

var media = neutral with { Buttons = Button.RT };
engine.Update(media, settings, 0.015);
engine.Update(media, settings, 0.015);
Check(desktop.Taps.SequenceEqual([ActionKey.VolumeUp]), "A held trigger must fire one media tap");
engine.Update(neutral, settings, 0.015);
engine.Update(media, settings, 0.015);
Check(desktop.Taps.Count == 2, "A new trigger press must fire again");

var shared = settings with { Bindings = new() { [Button.B] = ActionKey.LeftClick } };
engine.Update(neutral with { Buttons = Button.A | Button.B }, shared, 0.015);
engine.Update(neutral with { Buttons = Button.B }, shared, 0.015);
Check(desktop.Held.SetEquals([ActionKey.LeftClick]), "A shared binding must stay held until both buttons release");
engine.ResetController();
Check(desktop.Held.Count == 0, "Disconnecting must release all held input");

var shortcut = settings with { Bindings = new() { [Button.View] = ActionKey.Ctrl } };
engine.Update(neutral, shortcut, 0.015);
desktop.Transitions.Clear();
engine.Update(neutral with { Buttons = Button.A | Button.View }, shortcut, 0.015);
engine.Update(neutral, shortcut, 0.015);
Check(desktop.Transitions.SequenceEqual([
    (ActionKey.Ctrl, true), (ActionKey.LeftClick, true), (ActionKey.LeftClick, false), (ActionKey.Ctrl, false)
]), "Modifiers must wrap other actions pressed and released in the same poll");

Console.WriteLine("Passed: neutral gate, drag, release retry, pause chord, disconnect, deadzone, wheel, media taps, shared bindings and modifiers.");

static void Check(bool passed, string message)
{
    if (!passed)
        throw new InvalidOperationException(message);
}

internal sealed class RecordingInput : IDesktopInput
{
    public HashSet<ActionKey> Held { get; } = [];
    public List<ActionKey> Taps { get; } = [];
    public List<(ActionKey, bool)> Transitions { get; } = [];
    public (int X, int Y) Pointer { get; set; }
    public (int X, int Y) Wheel { get; private set; }
    public bool RejectNextRelease { get; set; }

    public bool Set(ActionKey action, bool down)
    {
        if (!down && RejectNextRelease)
        {
            RejectNextRelease = false;
            return false;
        }
        Transitions.Add((action, down));
        if (down)
            Held.Add(action);
        else
            Held.Remove(action);
        return true;
    }

    public bool Tap(ActionKey action)
    {
        Taps.Add(action);
        return true;
    }

    public void Move(int x, int y) => Pointer = (Pointer.X + x, Pointer.Y + y);
    public void Scroll(int horizontal, int vertical) => Wheel = (Wheel.X + horizontal, Wheel.Y + vertical);
}
