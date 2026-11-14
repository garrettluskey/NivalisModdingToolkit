using BepInEx;
using System.Text.Json;

namespace NpcInspector;

public sealed record FeatureSettings(bool Inspector = true, bool Api = true, bool Greeting = true)
{
    private static string FilePath => Path.Combine(Paths.ConfigPath, "npc-modules.json");

    public static FeatureSettings Load(Action<string> log)
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<FeatureSettings>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch (Exception error) { log($"Could not read module settings; using defaults: {error.Message}"); return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Paths.ConfigPath);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(FilePath + ".tmp", FilePath, true);
    }
}
