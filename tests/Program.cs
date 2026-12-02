using PadPilot;

var desktop = new RecordingInput();
var engine = new InputEngine(desktop);
var settings = Profile.Desktop();
var neutral = default(PadState);
var click = neutral with { RT = 100 };

engine.Update(click, settings, 0.015);
Check(desktop.Held.Count == 0, "RT held at connect must not click");
engine.Update(neutral, settings, 0.015);
engine.Update(click, settings, 0.015);
Check(desktop.Held.SetEquals([ActionKey.LeftClick]), "RT must hold the left mouse button");
engine.Update(click with { LX = 32767, LY = 12000 }, settings, 0.015);
Check(desktop.Pointer is (> 0, < 0) && desktop.Held.Contains(ActionKey.LeftClick), "Moving while holding RT must drag");

desktop.RejectNextRelease = true;
engine.Suspend();
Check(desktop.Held.Count == 1, "Simulated Windows rejection must leave a pending release");
engine.Suspend();
Check(desktop.Held.Count == 0, "Suspending again must retry a pending release");
engine.Update(click, settings, 0.015);
Check(desktop.Held.Count == 0, "Resuming while holding RT must not click");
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

var media = neutral with { Buttons = Button.Menu };
var mediaProfile = settings with { Bindings = new() { [Button.Menu] = Binding.For(ActionKey.VolumeUp) } };
engine.Update(media, mediaProfile, 0.015);
engine.Update(media, mediaProfile, 0.015);
Check(desktop.Taps.SequenceEqual([ActionKey.VolumeUp]), "A held media button must fire one media tap");
engine.Update(neutral, settings, 0.015);
engine.Update(media, mediaProfile, 0.015);
Check(desktop.Taps.Count == 2, "A new media button press must fire again");

var shared = settings with { Bindings = new() { [Button.B] = Binding.For(ActionKey.LeftClick) } };
engine.Update(neutral with { Buttons = Button.B, RT = 100 }, shared, 0.015);
engine.Update(neutral with { Buttons = Button.B }, shared, 0.015);
Check(desktop.Held.SetEquals([ActionKey.LeftClick]), "A shared binding must stay held until both buttons release");
engine.ResetController();
Check(desktop.Held.Count == 0, "Disconnecting must release all held input");

var shortcut = settings with { Bindings = new() { [Button.View] = Binding.For(ActionKey.Ctrl) } };
engine.Update(neutral, shortcut, 0.015);
desktop.Transitions.Clear();
engine.Update(neutral with { Buttons = Button.View, RT = 100 }, shortcut, 0.015);
engine.Update(neutral, shortcut, 0.015);
Check(desktop.Transitions.SequenceEqual([
    (ActionKey.Ctrl, true), (ActionKey.LeftClick, true), (ActionKey.LeftClick, false), (ActionKey.Ctrl, false)
]), "Modifiers must wrap other actions pressed and released in the same poll");

Console.WriteLine("Passed: neutral gate, drag, release retry, pause chord, disconnect, deadzone, wheel, media taps, shared bindings and modifiers.");

var web = Profile.Web();
desktop = new RecordingInput();
engine = new InputEngine(desktop);
engine.Update(neutral, web, 0.015);

var address = neutral with { Buttons = Button.Y };
engine.Update(address, web, 0.015);
engine.Update(address, web, 0.15);
Check(desktop.Taps.Count == 0, "The short action must wait for release");
engine.Update(neutral, web, 0.015);
Check(desktop.Taps.SequenceEqual([ActionKey.AddressBar]), "A short Y press must focus the address bar");
desktop.Taps.Clear();
engine.Update(address, web, 0.015);
engine.Update(address, web, 0.45);
engine.Update(address, web, 0.45);
engine.Update(neutral, web, 0.015);
Check(desktop.Taps.SequenceEqual([ActionKey.AddressAndPadKeyboard]), "A long Y press must open the address keyboard once");

desktop.Taps.Clear();
engine.Update(address, web, 0.015);
engine.Suspend();
engine.Update(address, settings, 0.015);
engine.Update(neutral, settings, 0.015);
Check(desktop.Taps.Count == 0, "Profile switching must cancel a pending short action");
engine.Suspend();
engine.Update(neutral, web, 0.015);

var pageDown = neutral with { Buttons = Button.Down };
engine.Update(pageDown, web, 0.015);
engine.Update(pageDown, web, 0.30);
Check(desktop.Taps.SequenceEqual([ActionKey.PageDown]), "Page repeat must respect the initial delay");
engine.Update(pageDown, web, 0.10);
engine.Update(pageDown, web, 0.10);
Check(desktop.Taps.Count == 2, "Page repeat must respect the interval");
engine.Update(pageDown, web, 0.05);
Check(desktop.Taps.Count == 3, "The third page action must fire after the interval");

engine.Update(neutral with { RX = 32767 }, web, 0.05);
Check(desktop.Wheel == (0, 0), "The web preset must ignore purely horizontal stick input");
engine.Update(neutral with { RY = 32767 }, web, 0.015);
Check(desktop.Wheel is (0, > 0 and < 120), "Fine scroll must emit a sub-notch wheel delta");
engine.Update(neutral with { RY = 32767 }, web with { InvertScrollY = true }, 0.05);
Check(desktop.Wheel.Y < 0, "Inverting the right stick must invert vertical scrolling");

desktop.Pointer = default;
engine.Update(neutral with { LX = 32767 }, web, 0.025);
var normal = desktop.Pointer.X;
desktop.Pointer = default;
engine.Update(neutral with { LX = 32767, Buttons = Button.LeftStick }, web, 0.025);
Check(desktop.Pointer.X > 0 && desktop.Pointer.X < normal, "L3 precision must slow down the cursor");

using var legacy = JsonStream("""
    {
      "PointerSpeed": 1234, "ScrollSpeed": 10, "Deadzone": 27,
      "PauseInFullscreen": true, "StartWithWindows": true,
      "Bindings": { "Y": "PlayPause", "RB": "RightClick" }
    }
    """);
var migrated = SettingsJson.Read(legacy);
var migratedDesktop = migrated.Choose("notepad.exe");
Check(migrated.StartWithWindows && migratedDesktop is
    { PointerSpeed: 1234, ScrollSpeed: 10, PointerDeadzone: 27, ScrollDeadzone: 27, PauseInFullscreen: true },
    "Legacy startup, stick and fullscreen settings must migrate");
Check(migratedDesktop.Bindings[Button.Y] == Binding.For(ActionKey.PlayPause) &&
    migratedDesktop.Bindings[Button.RB] == Binding.For(ActionKey.RightClick), "Legacy bindings must retain their behavior");
Check(migrated.Choose("CHROME.EXE").Id == Profile.WebId &&
    migrated.Choose("firefox.exe", Profile.DesktopId).Id == Profile.DesktopId &&
    (migrated with { AutoSwitch = false }).Choose("firefox.exe").Id == Profile.DesktopId,
    "Browser association must be case-insensitive and respect manual and disabled modes");

using var saved = JsonStream(SettingsJson.Write(migrated));
var reloaded = SettingsJson.Read(saved);
Check(reloaded.Choose("chrome.exe").Bindings[Button.Y] == web.Bindings[Button.Y], "Saved dual browser actions must reload");
using var exported = JsonStream(SettingsJson.Write(web));
var imported = SettingsJson.ReadProfile(exported);
Check(imported.Applications.Contains("msedge.exe") && imported.Bindings[Button.Down].Mode == ButtonMode.Repeat,
    "Export and import must retain app rules and button modes");

Console.WriteLine("Passed: legacy and profile round trips, app selection, short/long actions, switch safety, repeat, trigger hysteresis, fine scroll and precision.");


desktop = new RecordingInput();
engine = new InputEngine(desktop);
engine.Update(neutral, web, 0.015);
engine.Update(neutral with { LT = 100 }, web, 0.015);
Check(desktop.Held.SetEquals([ActionKey.RightClick]) && desktop.Taps.Count == 0,
    "LT must immediately press the right mouse button");
engine.Update(neutral with { LT = 26, RT = 100 }, web, 0.015);
Check(desktop.Held.SetEquals([ActionKey.RightClick, ActionKey.LeftClick]),
    "RT must press the left mouse button and LT must remain held inside its hysteresis");
engine.Update(neutral, web, 0.015);
Check(desktop.Held.Count == 0, "Both trigger clicks must release");
engine.Update(neutral with { Buttons = Button.A | Button.X }, web, 0.015);
Check(desktop.Held.SetEquals([ActionKey.Enter, ActionKey.MiddleClick]), "Web A and X must map to Enter and middle click");
engine.Update(neutral with { Buttons = Button.B }, web, 0.015);
engine.Update(neutral with { Buttons = Button.Left }, web, 0.015);
Check(desktop.Taps.SequenceEqual([ActionKey.WebBack, ActionKey.WebBack]), "Web B and D-pad left must navigate back");

var text = new KeyboardText();
foreach (var character in "ㅎㅏㄴㄱㅡㄹ ㅇㅣㅂㄹㅕㄱ @a.io")
    Check(text.Append(character), "Keyboard buffer must accept ordinary input");
Check(text.ToString() == "한글 입력 @a.io", "Hangul, spaces, symbols and Latin must compose together");
text.Backspace();
Check(text.ToString() == "한글 입력 @a.i", "Backspace must delete one entered key");
text.Clear();
foreach (var character in "ㅇㅗㅏ ㄷㅏㄹㄱㅏ ㄱㅏㅂㅅ")
    text.Append(character);
Check(text.ToString() == "와 달가 값", "Compound vowels and split final consonants must compose");
text.Backspace();
Check(text.ToString() == "와 달가 갑", "Backspace must remove half of a compound final");
text.Clear();
for (var index = 0; index < 240; index++)
    Check(text.Append('a'), "The keyboard must accept up to 240 input keys");
Check(!text.Append('b'), "The keyboard must refuse input beyond its buffer limit");

var previousWeb = Profile.Web() with
{
    Bindings = new()
    {
        [Button.B] = new(ActionKey.WebBack, ButtonMode.Press, ActionKey.RightClick),
        [Button.Y] = new(ActionKey.AddressBar, ButtonMode.Press, ActionKey.AddressAndKeyboard),
        [Button.LT] = new(ActionKey.PageUp, ButtonMode.Repeat),
        [Button.RT] = new(ActionKey.PageDown, ButtonMode.Repeat),
        [Button.View] = new(ActionKey.History, ButtonMode.Press)
    }
};
var previousDesktop = Profile.Desktop() with
{
    Bindings = new()
    {
        [Button.LT] = Binding.For(ActionKey.VolumeDown),
        [Button.RT] = Binding.For(ActionKey.VolumeUp),
        [Button.Y] = Binding.For(ActionKey.OnScreenKeyboard)
    }
};
var oldBook = SettingsJson.Write(new Settings { Profiles = [previousDesktop, previousWeb] });
var oldData = System.Text.Json.Nodes.JsonNode.Parse(oldBook)!.AsObject();
oldData.Remove("WebPresetVersion");
using var oldWebStream = JsonStream(oldData.ToJsonString());
var updated = SettingsJson.Read(oldWebStream);
var upgraded = updated.Choose("chrome.exe");
Check(upgraded.Bindings[Button.B] == Binding.For(ActionKey.WebBack) &&
    upgraded.Bindings[Button.Y].LongAction == ActionKey.AddressAndPadKeyboard &&
    upgraded.Bindings[Button.LT] == Binding.For(ActionKey.RightClick) &&
    upgraded.Bindings[Button.RT] == Binding.For(ActionKey.LeftClick),
    "Upgrading must update legacy browser defaults");
Check(upgraded.Bindings[Button.View] == previousWeb.Bindings[Button.View],
    "Upgrading must preserve a user-customized browser action");
var updatedDesktop = updated.Choose(null);
Check(updatedDesktop.Bindings[Button.LT] == Binding.For(ActionKey.RightClick) &&
    updatedDesktop.Bindings[Button.RT] == Binding.For(ActionKey.LeftClick) &&
    updatedDesktop.Bindings[Button.Y] == Binding.For(ActionKey.PadKeyboard), "Desktop defaults and old keyboard bindings must upgrade");
using var importedLegacyKeyboard = JsonStream(SettingsJson.Write(previousDesktop));
Check(SettingsJson.ReadProfile(importedLegacyKeyboard).Bindings[Button.Y] == Binding.For(ActionKey.PadKeyboard),
    "Import must convert the old keyboard action without changing unrelated bindings");
oldData["WebPresetVersion"] = 2;
using var revisionTwo = JsonStream(oldData.ToJsonString());
Check(SettingsJson.Read(revisionTwo).Choose("chrome.exe").Bindings[Button.RT] == Binding.For(ActionKey.LeftClick),
    "Profiles previously saved by 1.2 must receive the trigger upgrades");

using var sameVersion = JsonStream(oldBook);
Check(SettingsJson.Read(sameVersion).Choose("chrome.exe").Bindings[Button.B] == previousWeb.Bindings[Button.B],
    "A current settings file can explicitly retain an old binding");

Console.WriteLine("Passed: trigger clicks, web ABXY, keyboard composition and legacy keyboard and preset upgrades.");

static MemoryStream JsonStream(string value) => new(System.Text.Encoding.UTF8.GetBytes(value));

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
