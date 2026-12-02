using System.Text.Json;
using Microsoft.Win32;

namespace PadPilot;

internal static class Preferences
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "PadPilot";
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PadPilot");
    private static readonly string FilePath = Path.Combine(DirectoryPath, "settings.json");

    public static Settings Load()
    {
        try
        {
            using var input = File.OpenRead(FilePath);
            return SettingsJson.Read(input);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public static void Export(string path, Profile profile) =>
        File.WriteAllText(path, SettingsJson.Write(profile));

    public static Profile Import(string path)
    {
        using var input = File.OpenRead(path);
        return SettingsJson.ReadProfile(input);
    }

    public static void Save(Settings settings, bool updateStartup)
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, SettingsJson.Write(settings));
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
