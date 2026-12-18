using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AirClassToolbar.Services;

public sealed class QuickLinkItem
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class AppSettings
{
    public string DeviceName { get; set; } = $"AirClass-{Environment.MachineName}";
    public bool EnablePin { get; set; } = false;
    public bool EnableHls { get; set; } = false;
    public bool UseHlsPlaybin2 { get; set; } = false;
    public bool AutoFullscreen { get; set; } = false;
    public string ShadeImagePath { get; set; } = "";
    public bool ShadeHideText { get; set; } = false;
    public string ShadeTextColor { get; set; } = "#F8FAFC";
    public List<QuickLinkItem> QuickLinks { get; set; } = CreateDefaultLinks();

    public static List<QuickLinkItem> CreateDefaultLinks() => new()
    {
        new QuickLinkItem { Name = "大墩數位站", Url = "https://chenhan12345.github.io/" },
        new QuickLinkItem { Name = "Google", Url = "https://www.google.com/" },
        new QuickLinkItem { Name = "YouTube", Url = "https://www.youtube.com/" },
        new QuickLinkItem { Name = "", Url = "" },
        new QuickLinkItem { Name = "", Url = "" }
    };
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
                    s.QuickLinks ??= AppSettings.CreateDefaultLinks();
                    while (s.QuickLinks.Count < 5)
                        s.QuickLinks.Add(new QuickLinkItem());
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
