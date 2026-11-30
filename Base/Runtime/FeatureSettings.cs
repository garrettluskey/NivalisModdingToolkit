using System.Text.Json;

namespace NivalisModdingToolkit;

// The Modules-tab switches, persisted as JSON at a path the caller chooses.
public sealed record FeatureSettings(bool Inspector = true, bool Api = true, bool Greeting = true, bool SceneEditor = false, bool NoClip = false)
{
    public const string FileName = "modules.json";

    // Reads saved switches; a missing or unreadable file yields the defaults.
    public static FeatureSettings Load(string path, Action<string> log)
    {
        if (!File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize<FeatureSettings>(File.ReadAllText(path)) ?? new(); }
        catch (Exception error) { log($"Could not read module settings; using defaults: {error.Message}"); return new(); }
    }

    // Writes the switches atomically, creating the folder when needed.
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, true);
    }
}
