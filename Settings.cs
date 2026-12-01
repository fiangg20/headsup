using System.Text.Json;

namespace HeadsUp;

internal sealed class Settings
{
    public int Sensitivity { get; set; } = 6;
    public double CeilingDb { get; set; } = -22;
    public bool ManualAlert { get; set; }
    public double AlertDb { get; set; } = -45;
    public bool Chime { get; set; } = true;
    public bool Banner { get; set; } = true;
    public bool Toast { get; set; } = true;
    public bool StartWithWindows { get; set; }

    private static string FilePath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(root, "HeadsUp", "settings.json");
        }
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
                if (loaded != null)
                {
                    loaded.Sensitivity = Math.Clamp(loaded.Sensitivity, 1, 10);
                    loaded.CeilingDb = Math.Clamp(loaded.CeilingDb, -75.0, -3.0);
                    loaded.AlertDb = Math.Clamp(loaded.AlertDb, -75.0, -6.0);
                    return loaded;
                }
            }
        }
        catch
        {
        }

        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch
        {
        }
    }
}
