using System;
using System.IO;
using System.Text.Json;

namespace DeepDim.Core;

public sealed class AppSettings
{
    public int Level { get; set; } = 100;

    /// <summary>Overlay opacity at level 0. Clamped to <see cref="DimCurve.HardMaxOverlay"/>.</summary>
    public double MaxOverlayOpacity { get; set; } = 0.9;

    /// <summary>Hotkey step size in levels.</summary>
    public int Step { get; set; } = 5;

    public string HotkeyBrighter { get; set; } = "Ctrl+Alt+PageUp";
    public string HotkeyDimmer { get; set; } = "Ctrl+Alt+PageDown";

    /// <summary>Panic button: straight back to 100%.</summary>
    public string HotkeyFull { get; set; } = "Ctrl+Alt+Home";

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeepDim", "settings.json");

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public void Normalize()
    {
        Level = Math.Clamp(Level, 0, 100);
        MaxOverlayOpacity = Math.Clamp(MaxOverlayOpacity, 0, DimCurve.HardMaxOverlay);
        Step = Math.Clamp(Step, 1, 50);
    }

    public static (AppSettings Settings, bool Existed) Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json);
                if (s is not null)
                {
                    s.Normalize();
                    return (s, true);
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // fall through to defaults; a broken file shouldn't stop the app starting
        }
        return (new AppSettings(), false);
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }
}
