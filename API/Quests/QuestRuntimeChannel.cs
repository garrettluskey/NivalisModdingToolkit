namespace NivalisModdingToolkit;

// Process-local string slots between the Click-to-Hello playback (owner) and the Local API (reader/command sender).
// Features have no binary references to each other; only BCL strings cross, so no collectible context is retained.
public static class QuestRuntimeChannel
{
    private const string StatusKey = "NivalisModdingToolkit.QuestRuntime.Status";
    private const string CommandKey = "NivalisModdingToolkit.QuestRuntime.Command";

    // Playback publishes its JSON status; null withdraws it (module disabled or unloaded).
    public static void Publish(string? json) => AppDomain.CurrentDomain.SetData(StatusKey, json);

    // Latest published status JSON, or null when no playback runtime is loaded.
    public static string? ReadStatus() => AppDomain.CurrentDomain.GetData(StatusKey) as string;

    // Queues one command line; false when another is still pending (the runtime takes one per frame).
    public static bool TrySend(string command)
    {
        if (AppDomain.CurrentDomain.GetData(CommandKey) is string) return false;
        AppDomain.CurrentDomain.SetData(CommandKey, command);
        return true;
    }

    // Takes the pending command, if any. Called by the playback runtime on Unity's main thread.
    public static string? Take()
    {
        var command = AppDomain.CurrentDomain.GetData(CommandKey) as string;
        if (command != null) AppDomain.CurrentDomain.SetData(CommandKey, null);
        return command;
    }
}

// A test/debug request for the playback runtime: talk to a quest role as if clicked, or reset session progress.
public sealed record QuestCommand(string Action, string? Quest, string? Role, string Nonce)
{
    private static readonly System.Text.RegularExpressions.Regex Name = new("^[a-z0-9]+(-[a-z0-9]+)*$");

    // Validates POST /mod-quests/action query parameters; returns null with a client error message.
    public static QuestCommand? Parse(System.Collections.Specialized.NameValueCollection query, out string? error)
    {
        string? action = query["action"], quest = query["quest"], role = query["role"];
        error = action is not ("talk" or "reset") ? "action must be talk or reset."
            : quest != null && !Name.IsMatch(quest) ? "quest must be a quest id from GET /mod-quests."
            : action == "talk" && (quest == null || role == null || !Name.IsMatch(role)) ? "talk needs quest and role (a key of the spec's npcs)."
            : action == "reset" && role != null ? "reset takes only an optional quest."
            : null;
        return error == null ? new(action!, quest, role, Guid.NewGuid().ToString("N")[..12]) : null;
    }

    // One tab-separated line for the channel.
    public string ToLine() => string.Join('\t', Action, Quest ?? "", Role ?? "", Nonce);

    // Inverse of ToLine; null for malformed input.
    public static QuestCommand? FromLine(string line)
    {
        var parts = line.Split('\t');
        if (parts.Length != 4) return null;
        return new(parts[0], parts[1] == "" ? null : parts[1], parts[2] == "" ? null : parts[2], parts[3]);
    }
}
