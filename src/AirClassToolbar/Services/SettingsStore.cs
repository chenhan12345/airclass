using System;
using System.IO;
using System.Text.Json;

namespace AirClassToolbar.Services;

public sealed class AppSettings
{
    public string DeviceName { get; set; } = $"AirClass-{Environment.MachineName}";
    public bool EnablePin { get; set; } = false;
    public bool EnableHls { get; set; } = false;
    public bool UseHlsPlaybin2 { get; set; } = false;
    public bool AutoFullscreen { get; set; } = false;
}

public static class SettingsStore
{
    private static readonly string SettingsPath = Path.Combine(AppContext.BaseDirectory, "settings.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var s = JsonSerializer.Deserialize<AppSettings>(json);
                if (s != null)
                {
                    if (string.IsNullOrWhiteSpace(s.DeviceName))
                        s.DeviceName = $"AirClass-{Environment.MachineName}";
                    return s;
                }
            }
        }
        catch { }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOpts);
            File.WriteAllText(SettingsPath, json);
        }
        catch { }
    }
}
