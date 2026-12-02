using System.Text.Json;
using System.Text.Json.Serialization;

namespace PadPilot;

internal static class SettingsJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static Settings Read(Stream input)
    {
        using var document = JsonDocument.Parse(input);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            return new();

        var settings = document.RootElement.TryGetProperty(nameof(Settings.Profiles), out _)
            ? document.RootElement.Deserialize<Settings>(Options)
            : document.RootElement.Deserialize<LegacySettings>(Options)?.Migrate();

        if (settings is null)
            return new();
        if (!document.RootElement.TryGetProperty(nameof(Settings.WebPresetVersion), out var revision) ||
            revision.ValueKind != JsonValueKind.Number || !revision.TryGetInt32(out var version) || version < Settings.CurrentPresetVersion)
        {
            settings = settings with
            {
                WebPresetVersion = Settings.CurrentPresetVersion,
                Profiles = (settings.Profiles ?? []).OfType<Profile>().Select(profile => profile.UpdateBuiltInDefaults()).ToArray()
            };
        }
        return settings.Normalize();
    }

    public static Profile ReadProfile(Stream input)
    {
        using var document = JsonDocument.Parse(input);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty(nameof(Profile.Name), out _) ||
            !document.RootElement.TryGetProperty(nameof(Profile.Bindings), out _))
            throw new JsonException("Missing profile properties.");

        return (document.RootElement.Deserialize<Profile>(Options) ??
            throw new JsonException("Missing profile data.")).Normalize();
    }

    public static string Write(Settings settings) => JsonSerializer.Serialize(settings, Options);

    public static string Write(Profile profile) => JsonSerializer.Serialize(profile, Options);
}
