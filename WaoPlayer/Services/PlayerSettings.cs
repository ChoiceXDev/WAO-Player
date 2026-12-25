using System.Text.Json;

namespace WaoPlayer.Services;

internal sealed class PlayerSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WAO Player",
        "settings.json");

    public string? FavoriteStationId { get; set; }
    public bool SnowfallEnabled { get; set; }
    public int VolumePercent { get; set; } = 70;
    public bool Muted { get; set; }
    public string? OutputDeviceId { get; set; }

    public static PlayerSettings Load()
    {
        var settings = new PlayerSettings();
        try
        {
            if (!File.Exists(settings._path))
            {
                return settings;
            }

            var json = File.ReadAllText(settings._path);
            var data = JsonSerializer.Deserialize<SettingsData>(json);
            if (data is null)
            {
                return settings;
            }

            settings.FavoriteStationId = data.FavoriteStationId;
            settings.SnowfallEnabled = data.SnowfallEnabled ?? false;
            settings.VolumePercent = Math.Clamp(data.VolumePercent ?? 70, 0, 100);
            settings.Muted = data.Muted;
            settings.OutputDeviceId = data.OutputDeviceId;
        }
        catch
        {
            // Broken settings fall back to defaults.
        }

        return settings;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var json = JsonSerializer.Serialize(new SettingsData
        {
            FavoriteStationId = FavoriteStationId,
            SnowfallEnabled = SnowfallEnabled,
            VolumePercent = VolumePercent,
            Muted = Muted,
            OutputDeviceId = OutputDeviceId
        }, JsonOptions);
        File.WriteAllText(_path, json);
    }

    private sealed class SettingsData
    {
        public string? FavoriteStationId { get; set; }
        public bool? SnowfallEnabled { get; set; }
        public int? VolumePercent { get; set; }
        public bool Muted { get; set; }
        public string? OutputDeviceId { get; set; }
    }
}
