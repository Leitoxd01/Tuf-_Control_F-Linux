// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TufControl;

internal sealed class Preset
{
    public string AsusProfile { get; set; } = "Balanced";
}

internal sealed class AppSettings
{
    public Preset Cool { get; set; } = new() { AsusProfile = "Balanced" };
    public Preset Balanced { get; set; } = new() { AsusProfile = "Balanced" };
    public Preset Gaming { get; set; } = new() { AsusProfile = "Performance" };
    public bool AutoByPower { get; set; } = false;
    public bool AutoAtStart { get; set; } = false;
    public string AcPreset { get; set; } = "Gaming";
    public string BatteryPreset { get; set; } = "Fresco";
    public bool StartWithDesktop { get; set; } = false;
    public bool MinimizeToTray { get; set; } = true;
    public bool AutoRefreshRate { get; set; } = false;
    public string LastKeyboardColor { get; set; } = "00D4FF";
    public string LastKeyboardMode { get; set; } = "Static";
    public string LastBrightness { get; set; } = "med";

    public Preset GetPreset(string name) => name switch
    {
        "Fresco" => Cool,
        "Gaming" => Gaming,
        _ => Balanced
    };
}

internal static class SettingsStore
{
    private static string ConfigDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "tuf-control");
    private static string SettingsFile => Path.Combine(ConfigDirectory, "settings.json");
    private static string AutostartFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "autostart", "tuf-control.desktop");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile)) ?? new AppSettings();
            return Sanitize(settings);
        }
        catch { return new AppSettings(); }
    }

    private static AppSettings Sanitize(AppSettings settings)
    {
        settings.Cool ??= new Preset { AsusProfile = "Balanced" };
        settings.Balanced ??= new Preset { AsusProfile = "Balanced" };
        settings.Gaming ??= new Preset { AsusProfile = "Performance" };
        settings.Cool.AsusProfile = ValidProfile(settings.Cool.AsusProfile, "Balanced");
        settings.Balanced.AsusProfile = ValidProfile(settings.Balanced.AsusProfile, "Balanced");
        settings.Gaming.AsusProfile = ValidProfile(settings.Gaming.AsusProfile, "Performance");
        if (settings.AcPreset is not ("Fresco" or "Equilibrado" or "Gaming")) settings.AcPreset = "Gaming";
        if (settings.BatteryPreset is not ("Fresco" or "Equilibrado" or "Gaming")) settings.BatteryPreset = "Fresco";
        if (string.IsNullOrWhiteSpace(settings.LastKeyboardColor) || !Regex.IsMatch(settings.LastKeyboardColor, "^[a-fA-F0-9]{6}$"))
            settings.LastKeyboardColor = "00D4FF";
        if (string.IsNullOrWhiteSpace(settings.LastKeyboardMode))
            settings.LastKeyboardMode = "Static";
        if (settings.LastBrightness is not ("off" or "low" or "med" or "high"))
            settings.LastBrightness = "med";
        return settings;
    }

    private static string ValidProfile(string? profile, string fallback) =>
        profile is "LowPower" or "Balanced" or "Performance" or "Quiet" or "Custom" ? profile : fallback;

    public static void Save(AppSettings settings)
    {
        Sanitize(settings);
        Directory.CreateDirectory(ConfigDirectory);
        if (OperatingSystem.IsLinux())
        {
            try { File.SetUnixFileMode(ConfigDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
            catch { /* best effort */ }
        }
        var tempFile = Path.Combine(ConfigDirectory, ".settings." + Path.GetRandomFileName());
        File.WriteAllText(tempFile, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        if (OperatingSystem.IsLinux())
        {
            try { File.SetUnixFileMode(tempFile, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
            catch { /* best effort */ }
        }
        File.Move(tempFile, SettingsFile, true);
    }

    // Only manages this application's own autostart entry; never changes system-wide services.
    public static void SetAutostart(bool enabled)
    {
        if (!enabled)
        {
            if (File.Exists(AutostartFile)) File.Delete(AutostartFile);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(AutostartFile)!);
        var launch = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", "tuf-control");
        // Desktop Exec fields are not shell commands; escape backslashes and quotes.
        launch = launch.Replace("\\", "\\\\").Replace("\"", "\\\"");
        File.WriteAllText(AutostartFile,
            "[Desktop Entry]\nType=Application\nName=TUF Control\n" +
            "Exec=\"" + launch + "\"\nTerminal=false\n" +
            "X-GNOME-Autostart-enabled=true\nOnlyShowIn=KDE;\n");
    }
}
