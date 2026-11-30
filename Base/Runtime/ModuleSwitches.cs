using System.Text.Json;

namespace NivalisModdingToolkit;

// The Settings → Modules switches, keyed by module id (case-insensitive) and persisted as a JSON object of id → bool.
// Modules without an entry use their own default; entries for modules that are not installed are kept.
internal sealed class ModuleSwitches
{
    public const string FileName = "modules.json";
    // Pre-discovery files saved the switches under these property names; each maps to the built-in module's id.
    internal static readonly IReadOnlyDictionary<string, string> LegacyIds = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Inspector"] = "inspector", ["Api"] = "api", ["Greeting"] = "greeting", ["SceneEditor"] = "sceneeditor", ["NoClip"] = "noclip",
    };
    private readonly Dictionary<string, bool> switches;

    // No explicit switches: every module uses its default.
    public ModuleSwitches() : this(new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)) { }

    // Wraps an owned, case-insensitive copy of the switches.
    private ModuleSwitches(Dictionary<string, bool> switches) => this.switches = switches;

    // The module's switch, or its default when the player never changed it.
    public bool IsOn(string id, bool enabledByDefault) => switches.TryGetValue(id, out bool on) ? on : enabledByDefault;

    // A copy with one module switched on or off.
    public ModuleSwitches With(string id, bool on) =>
        new(new Dictionary<string, bool>(switches, StringComparer.OrdinalIgnoreCase) { [id] = on });

    // A copy without explicit switches for the given modules, so they use their defaults again; other entries are kept.
    public ModuleSwitches WithDefaults(IEnumerable<string> ids)
    {
        var remaining = new Dictionary<string, bool>(switches, StringComparer.OrdinalIgnoreCase);
        foreach (var id in ids) remaining.Remove(id);
        return new(remaining);
    }

    // Reads saved switches, mapping pre-discovery keys to module ids; a missing or unreadable file yields all defaults.
    public static ModuleSwitches Load(string path, Action<string> log)
    {
        if (!File.Exists(path)) return new();
        try
        {
            var saved = JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(path)) ?? new();
            var switches = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, on) in saved) switches[LegacyIds.GetValueOrDefault(key, key)] = on;
            return new(switches);
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            log($"Could not read module settings from {path}; using defaults: {error.Message}");
            return new();
        }
    }

    // Writes the switches atomically (sorted by id), creating the folder when needed.
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sorted = new SortedDictionary<string, bool>(switches, StringComparer.OrdinalIgnoreCase);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(sorted, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, true);
    }
}
