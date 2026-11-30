using System.Text.Json;
namespace NivalisModdingToolkit;

internal sealed record GreetingSettings(float Range = 8, float Duration = 3)
{
    public static GreetingSettings FromValues(IReadOnlyDictionary<string, float> values)
    {
        if (values.Count != 2 || !values.TryGetValue("range", out var range) || !values.TryGetValue("duration", out var duration)
            || !float.IsFinite(range) || range < 1 || range > 20
            || !float.IsFinite(duration) || duration < 1 || duration > 10)
            throw new ArgumentException("Range must be 1–20 metres and duration must be 1–10 seconds.");
        return new(range, duration);
    }
    public static GreetingSettings Load(string path, Action<string> log)
    {
        try
        {
            if (!File.Exists(path)) return new();
            var saved = JsonSerializer.Deserialize<GreetingSettings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Empty settings.");
            return FromValues(new Dictionary<string, float> { ["range"] = saved.Range, ["duration"] = saved.Duration });
        }
        catch (Exception error) { log($"Could not read greeting settings; using defaults: {error.Message}"); return new(); }
    }
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, true);
    }
}
