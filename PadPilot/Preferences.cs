using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace PadPilot;

internal static class Preferences
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "PadPilot";
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PadPilot");
    private static readonly string FilePath = Path.Combine(DirectoryPath, "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static Settings Load()
    {
        var settings = new Settings();
        try
        {
            using var input = File.OpenRead(FilePath);
            settings = JsonSerializer.Deserialize<Settings>(input, JsonOptions) ?? settings;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // Defaults keep the controls available if the saved settings cannot be read.
        }

        return settings with
        {
            PointerSpeed = Math.Clamp(settings.PointerSpeed, 300, 3000),
            ScrollSpeed = Math.Clamp(settings.ScrollSpeed, 3, 32),
            Deadzone = Math.Clamp(settings.Deadzone, 10, 45),
            Bindings = (settings.Bindings ?? []).Where(entry => Enum.IsDefined(entry.Value))
                .ToDictionary(entry => entry.Key, entry => entry.Value)
        };
    }

    public static void Save(Settings settings, bool updateStartup)
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, JsonOptions));
        if (!updateStartup)
        {
            File.Move(temporary, FilePath, overwrite: true);
            return;
        }

        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        var previous = run.GetValue(RunName);
        var previousKind = previous is null ? RegistryValueKind.None : run.GetValueKind(RunName);
        SetStartup(run, settings.StartWithWindows ? $"\"{Application.ExecutablePath}\" --tray" : null,
            RegistryValueKind.String);
        try
        {
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch
        {
            SetStartup(run, previous, previousKind);
            throw;
        }
    }

    private static void SetStartup(RegistryKey key, object? value, RegistryValueKind kind)
    {
        if (value is null)
            key.DeleteValue(RunName, throwOnMissingValue: false);
        else
            key.SetValue(RunName, value, kind);
    }
}
