using System.Text.Json;

namespace NivalisModdingToolkit;

// Authored, mod-owned quest definition (Quests/<slug>/A4-spec.json). Holds no save state.
public sealed record QuestSpec(int Schema, string? Id, string? Title, int Phase, string[]? Capabilities,
    Dictionary<string, QuestNpc>? Npcs, QuestStep[]? Steps)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
    };

    // Parses spec JSON; returns null with an error message when the document is not a spec object.
    public static QuestSpec? Parse(string json, out string? error, out JsonDocument? document)
    {
        error = null;
        document = null;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (document.RootElement.ValueKind != JsonValueKind.Object) { error = "Spec must be a JSON object."; return null; }
            return document.RootElement.Deserialize<QuestSpec>(Options);
        }
        catch (JsonException exception) { error = $"Invalid JSON: {exception.Message}"; return null; }
    }
}

// A role in the quest: who and where, for players and authors, bound to a cross-session NPC identity.
public sealed record QuestNpc(string? Role, NpcIdentitySpec? Identity);

// Either a Person GUID (stable, save-persisted) or a role selector re-resolved every session.
public sealed record NpcIdentitySpec(string? Kind, string? PersonGuid, string? Prefab, string? Scene, QuestPoint? Near, float Radius);

// One conversation with an NPC in the native dialogue menu: its lines in order, then the player's optional replies.
// Next links the linear Phase 1 flow; every reply simply continues it.
public sealed record QuestStep(string? Id, string? Npc, string[]? Lines, string[]? Replies, string? Next, bool Completes);

// World position in native units.
public sealed record QuestPoint(float X, float Y, float Z);

// One deployed spec file and its validation result. Spec is null when the file is unreadable or not a spec.
public sealed record DeployedQuest(string File, QuestSpec? Spec, IReadOnlyList<string> Errors)
{
    public bool Valid => Errors.Count == 0 && Spec != null;

    // Where build.sh --quest deploys specs, under the BepInEx root.
    public static string Folder(string dataRoot) => Path.Combine(dataRoot, "quests");

    // Reads and validates every *.json in the deploy folder, by name. The file name must equal the spec id.
    public static IReadOnlyList<DeployedQuest> LoadAll(string folder, Action<string> log)
    {
        if (!Directory.Exists(folder)) return Array.Empty<DeployedQuest>();
        return Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal).Select(file => Load(file, log)).ToArray();
    }

    // Validates one deployed file.
    private static DeployedQuest Load(string file, Action<string> log)
    {
        string text;
        try { text = System.IO.File.ReadAllText(file); }
        catch (Exception error) { log($"Could not read quest spec {file}: {error.Message}"); return new(Path.GetFileName(file), null, new[] { "Unreadable file." }); }
        var errors = QuestSpecValidator.Validate(text).ToList();
        var spec = QuestSpec.Parse(text, out _, out var document);
        document?.Dispose();
        if (spec?.Id != null && Path.GetFileNameWithoutExtension(file) != spec.Id) errors.Add("Deployed file name must equal the spec id.");
        return new(Path.GetFileName(file), spec, errors);
    }

    // Cheap change detector for the deploy folder: names, sizes and write times.
    public static string Signature(string folder) => !Directory.Exists(folder) ? "" : string.Join("|",
        new DirectoryInfo(folder).GetFiles("*.json").OrderBy(f => f.Name, StringComparer.Ordinal).Select(f => $"{f.Name}:{f.Length}:{f.LastWriteTimeUtc.Ticks}"));
}
