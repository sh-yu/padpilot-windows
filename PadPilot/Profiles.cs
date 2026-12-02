namespace PadPilot;

internal enum ButtonMode { Hold, Press, Repeat }
internal enum Curve { Linear, Balanced, Precise }

internal sealed record Binding(ActionKey Action, ButtonMode Mode = ButtonMode.Hold, ActionKey LongAction = ActionKey.None)
{
    public static Binding For(ActionKey action) => new(action,
        Actions.PressOnly(action) ? ButtonMode.Press : ButtonMode.Hold);
}

internal sealed record Profile
{
    public static readonly Guid DesktopId = new("e79db23d-af37-43c5-9c17-68b84b4bc3c9");
    public static readonly Guid WebId = new("f26e8630-ef1a-42ee-9d2a-b61487ba5562");

    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "데스크톱";
    public string[] Applications { get; init; } = [];
    public int PointerSpeed { get; init; } = 1300;
    public int ScrollSpeed { get; init; } = 14;
    public int PointerDeadzone { get; init; } = 22;
    public int ScrollDeadzone { get; init; } = 22;
    public Curve PointerCurve { get; init; } = Curve.Balanced;
    public Curve ScrollCurve { get; init; } = Curve.Balanced;
    public int PrecisionPercent { get; init; } = 35;
    public bool InvertPointerY { get; init; }
    public bool InvertScrollY { get; init; }
    public bool HorizontalScroll { get; init; } = true;
    public bool FineScroll { get; init; }
    public bool PauseInFullscreen { get; init; }
    public bool OutputsEnabled { get; init; } = true;
    public int TriggerThreshold { get; init; } = 30;
    public int LongPressMs { get; init; } = 430;
    public int RepeatDelayMs { get; init; } = 380;
    public int RepeatIntervalMs { get; init; } = 140;
    public Dictionary<Button, Binding> Bindings { get; init; } = [];

    public static readonly Mapping[] Mappings =
    [
        new(Button.A, "A", ActionKey.Enter), new(Button.B, "B", ActionKey.Escape),
        new(Button.X, "X", ActionKey.MiddleClick), new(Button.Y, "Y", ActionKey.PadKeyboard),
        new(Button.LB, "LB", ActionKey.Backspace), new(Button.RB, "RB", ActionKey.Enter),
        new(Button.LT, "LT", ActionKey.RightClick), new(Button.RT, "RT", ActionKey.LeftClick),
        new(Button.Up, "방향 패드 ↑", ActionKey.Up), new(Button.Down, "방향 패드 ↓", ActionKey.Down),
        new(Button.Left, "방향 패드 ←", ActionKey.Left), new(Button.Right, "방향 패드 →", ActionKey.Right),
        new(Button.View, "보기", ActionKey.Tab), new(Button.Menu, "메뉴", ActionKey.PlayPause)
    ];

    public Binding BindingFor(Mapping mapping) =>
        Bindings.GetValueOrDefault(mapping.Button) ?? Binding.For(mapping.Default);

    public static Profile Desktop() => new() { Id = DesktopId };

    public static Profile Web() => new()
    {
        Id = WebId, Name = "웹서핑",
        Applications = ["chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "vivaldi.exe", "opera.exe", "waterfox.exe", "zen.exe"],
        PointerSpeed = 1500, PointerCurve = Curve.Precise, ScrollSpeed = 16, ScrollDeadzone = 20,
        HorizontalScroll = false, FineScroll = true,
        Bindings = new()
        {
            [Button.B] = Binding.For(ActionKey.WebBack),
            [Button.Y] = new(ActionKey.AddressBar, ButtonMode.Press, ActionKey.AddressAndPadKeyboard),
            [Button.LB] = new(ActionKey.PreviousTab, ButtonMode.Press),
            [Button.RB] = new(ActionKey.NextTab, ButtonMode.Press),
            [Button.Up] = new(ActionKey.PageUp, ButtonMode.Repeat),
            [Button.Down] = new(ActionKey.PageDown, ButtonMode.Repeat),
            [Button.Left] = new(ActionKey.WebBack, ButtonMode.Press),
            [Button.Right] = new(ActionKey.WebForward, ButtonMode.Press),
            [Button.View] = new(ActionKey.FindOnPage, ButtonMode.Press, ActionKey.PadKeyboard),
            [Button.Menu] = new(ActionKey.NewTab, ButtonMode.Press, ActionKey.CloseTab)
        }
    };

    public Profile UpdateBuiltInDefaults()
    {
        var recommended = Id == WebId ? Web() : Id == DesktopId ? Desktop() : null;
        if (recommended is null)
            return this;

        var updated = new Dictionary<Button, Binding>(Bindings ?? []);
        Replace(Button.A, Binding.For(ActionKey.LeftClick));
        Replace(Button.B, Binding.For(ActionKey.RightClick));
        Replace(Button.LT, Binding.For(ActionKey.VolumeDown));
        Replace(Button.RT, Binding.For(ActionKey.VolumeUp));
        if (Id == WebId)
        {
            Replace(Button.B, new(ActionKey.WebBack, ButtonMode.Press, ActionKey.RightClick));
            Replace(Button.Y, new(ActionKey.AddressBar, ButtonMode.Press, ActionKey.AddressAndKeyboard));
            Replace(Button.View, new(ActionKey.FindOnPage, ButtonMode.Press, ActionKey.ReopenTab));
            Replace(Button.LT, new(ActionKey.PageUp, ButtonMode.Repeat));
            Replace(Button.RT, new(ActionKey.PageDown, ButtonMode.Repeat));
            Replace(Button.Up, Binding.For(ActionKey.Up));
            Replace(Button.Down, Binding.For(ActionKey.Down));
        }
        else
        {
            Replace(Button.Y, Binding.For(ActionKey.Escape));
        }
        return this with { Bindings = updated };

        void Replace(Button button, Binding previous)
        {
            if (updated.GetValueOrDefault(button) == previous)
                updated[button] = recommended.BindingFor(Mappings.First(mapping => mapping.Button == button));
        }
    }

    public Profile Normalize() => this with
    {
        Id = Id == Guid.Empty ? Guid.NewGuid() : Id,
        Name = string.IsNullOrWhiteSpace(Name) ? "프로필" : Name.Trim()[..Math.Min(40, Name.Trim().Length)],
        Applications = (Applications ?? []).Select(NormalizeExecutable).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
        PointerSpeed = Math.Clamp(PointerSpeed, 300, 3600),
        ScrollSpeed = Math.Clamp(ScrollSpeed, 2, 40),
        PointerDeadzone = Math.Clamp(PointerDeadzone, 5, 55),
        ScrollDeadzone = Math.Clamp(ScrollDeadzone, 5, 55),
        PointerCurve = Enum.IsDefined(PointerCurve) ? PointerCurve : Curve.Balanced,
        ScrollCurve = Enum.IsDefined(ScrollCurve) ? ScrollCurve : Curve.Balanced,
        PrecisionPercent = Math.Clamp(PrecisionPercent, 10, 100),
        TriggerThreshold = Math.Clamp(TriggerThreshold, 10, 240),
        LongPressMs = Math.Clamp(LongPressMs, 180, 1200),
        RepeatDelayMs = Math.Clamp(RepeatDelayMs, 100, 1500),
        RepeatIntervalMs = Math.Clamp(RepeatIntervalMs, 70, 1000),
        Bindings = (Bindings ?? []).Where(pair => pair.Value is not null && Enum.IsDefined(pair.Value.Action))
            .ToDictionary(pair => pair.Key, pair => pair.Value with
            {
                Action = Actions.Current(pair.Value.Action),
                LongAction = Enum.IsDefined(pair.Value.LongAction) ? Actions.Current(pair.Value.LongAction) : ActionKey.None,
                Mode = Enum.IsDefined(pair.Value.Mode) ? pair.Value.Mode : ButtonMode.Press
            })
    };

    public static string? NormalizeExecutable(string? input)
    {
        var name = input?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 122 ||
            name.Any(character => char.IsControl(character) || "<>:\"/\\|?*".Contains(character)))
            return null;
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe";
    }
}

internal sealed record Settings
{
    public bool StartWithWindows { get; init; }
    public bool AutoSwitch { get; init; } = true;
    public const int CurrentPresetVersion = 3;
    public int WebPresetVersion { get; init; } = CurrentPresetVersion;
    public Guid DefaultProfileId { get; init; } = Profile.DesktopId;
    public Profile[] Profiles { get; init; } = [Profile.Desktop(), Profile.Web()];

    public Profile Choose(string? executable, Guid? manual = null)
    {
        if (manual is Guid id && Profiles.FirstOrDefault(profile => profile.Id == id) is { } selected)
            return selected;
        if (AutoSwitch && executable is not null &&
            Profiles.FirstOrDefault(profile => profile.Applications.Contains(executable, StringComparer.OrdinalIgnoreCase)) is { } matched)
            return matched;
        return Profiles.FirstOrDefault(profile => profile.Id == DefaultProfileId) ?? Profiles[0];
    }

    public Settings Normalize()
    {
        var profiles = (Profiles ?? []).OfType<Profile>().Select(profile => profile.Normalize()).DistinctBy(profile => profile.Id).ToArray();
        return profiles.Length == 0 ? this with { Profiles = [Profile.Desktop(), Profile.Web()] } : this with { Profiles = profiles };
    }
}

internal sealed record LegacySettings
{
    public int PointerSpeed { get; init; } = 1300;
    public int ScrollSpeed { get; init; } = 14;
    public int Deadzone { get; init; } = 22;
    public bool PauseInFullscreen { get; init; }
    public bool StartWithWindows { get; init; }
    public Dictionary<Button, ActionKey>? Bindings { get; init; }

    public Settings Migrate() => new()
    {
        StartWithWindows = StartWithWindows,
        Profiles =
        [
            Profile.Desktop() with
            {
                PointerSpeed = PointerSpeed, ScrollSpeed = ScrollSpeed, PointerDeadzone = Deadzone,
                ScrollDeadzone = Deadzone, PauseInFullscreen = PauseInFullscreen,
                Bindings = (Bindings ?? []).Where(pair => Enum.IsDefined(pair.Value))
                    .ToDictionary(pair => pair.Key, pair => Binding.For(pair.Value))
            },
            Profile.Web()
        ]
    };
}
