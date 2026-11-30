using System.Text.Json;

namespace NivalisModdingToolkit;

// What talking to a character offers: a quest conversation to play (Lines non-empty) or why there is none (Kind).
// Advances is true only for the current step; reminders replay the previous step's last line without progress.
public sealed record QuestConversation(string Kind, string? QuestId, string? StepId, string? Role,
    IReadOnlyList<string> Lines, IReadOnlyList<string> Replies, bool Advances, long Revision)
{
    // No quest content for this character; the caller may show the generic greeting.
    public static QuestConversation None(string kind) => new(kind, null, null, null, Array.Empty<string>(), Array.Empty<string>(), false, 0);
}

// Session progress of one quest: the step to play next (null = first step, not started) or completion.
public sealed record QuestProgress(string? StepId, bool Completed);

// One quest role the clicked character currently resolves to.
public sealed record QuestRoleMatch(string QuestId, string Role);

// Session-only progress for mod-owned quests: a deterministic linear state machine over validated specs.
// Holds no game objects; a step advances only when its whole conversation was finished (Finish).
public sealed class QuestSession
{
    // The single reply shown under a step's last line when the spec authors none.
    public const string DefaultReply = "Continue";
    private readonly Dictionary<string, QuestProgress> progress = new(StringComparer.Ordinal);
    private Dictionary<string, QuestSpec> specs = new(StringComparer.Ordinal);
    private long revision;

    // Gameplay identity the progress belongs to; null outside gameplay. Progress never crosses epochs.
    public string? Epoch { get; private set; }

    // Replaces the playable spec set. Progress survives only while its quest and step still exist.
    public void SetSpecs(IEnumerable<QuestSpec> valid)
    {
        specs = valid.Where(spec => spec.Id != null).ToDictionary(spec => spec.Id!, StringComparer.Ordinal);
        foreach (string id in progress.Keys.ToList())
            if (!Fits(id, progress[id])) progress.Remove(id);
        revision++;
    }

    // Whether saved progress still points at an existing step (a completing one if completed) of the current spec.
    private bool Fits(string questId, QuestProgress state)
    {
        if (!specs.TryGetValue(questId, out var spec)) return false;
        if (state.StepId == null) return true;
        var step = Step(spec, state.StepId);
        return step != null && (!state.Completed || step.Completes);
    }

    // Binds progress to a gameplay epoch; a different epoch (another save, the title screen) clears everything.
    public bool SetEpoch(string? epoch)
    {
        if (epoch == Epoch) return false;
        bool hadProgress = progress.Count > 0;
        progress.Clear();
        Epoch = epoch;
        revision++;
        return hadProgress;
    }

    // What talking to a character with these roles offers, by precedence. Never changes progress.
    public QuestConversation Begin(IReadOnlyCollection<QuestRoleMatch> roles)
    {
        if (Epoch == null) return QuestConversation.None("no-gameplay");
        var ordered = roles.Where(match => specs.ContainsKey(match.QuestId))
            .OrderBy(match => progress.ContainsKey(match.QuestId) ? 0 : 1).ThenBy(match => match.QuestId, StringComparer.Ordinal).ToList();
        foreach (var match in ordered)
        {
            var step = CurrentStep(match.QuestId);
            if (step?.Npc == match.Role) return Conversation("step", match, step, step.Lines!, step.Replies, advances: true);
        }
        foreach (var match in ordered)
        {
            var current = State(match.QuestId);
            if (current.Completed || current.StepId == null) continue;
            var previous = specs[match.QuestId].Steps!.FirstOrDefault(step => step.Next == current.StepId);
            if (previous?.Npc == match.Role) return Conversation("reminder", match, previous, new[] { previous.Lines![^1] }, null, advances: false);
        }
        return QuestConversation.None(roles.Count == 0 ? "not-a-quest-npc" : "nothing-to-say");
    }

    // A conversation for one step, with the authored replies or the single default reply.
    private QuestConversation Conversation(string kind, QuestRoleMatch match, QuestStep step, string[] lines, string[]? replies, bool advances) =>
        new(kind, match.QuestId, step.Id, match.Role, lines, replies is { Length: > 0 } ? replies : new[] { DefaultReply }, advances, revision);

    // Applies a finished conversation: moves its step to the next step or completion. Rejects stale or non-advancing ones.
    public string Finish(QuestConversation conversation)
    {
        if (!conversation.Advances || conversation.QuestId == null) return conversation.Kind;
        if (conversation.Revision != revision || Epoch == null) return "stale";
        var step = CurrentStep(conversation.QuestId);
        if (step == null || step.Id != conversation.StepId) return "stale";
        progress[conversation.QuestId] = step.Completes ? new(step.Id, true) : new(step.Next, false);
        revision++;
        return step.Completes ? "completed" : "step-done";
    }

    // Clears one quest, or all quests when questId is null.
    public void Reset(string? questId)
    {
        if (questId == null) progress.Clear();
        else progress.Remove(questId);
        revision++;
    }

    // Current progress, with a not-started default.
    public QuestProgress State(string questId) => progress.GetValueOrDefault(questId) ?? new(null, false);

    // The step the player must play next, or null when completed or unknown.
    public QuestStep? CurrentStep(string questId)
    {
        if (!specs.TryGetValue(questId, out var spec)) return null;
        var state = State(questId);
        if (state.Completed) return null;
        return state.StepId == null ? spec.Steps![0] : Step(spec, state.StepId);
    }

    // The role the player must talk to next, or null when completed or unknown.
    public string? NextRole(string questId) => CurrentStep(questId)?.Npc;

    // State for module hotreload. Only plain data; restored progress still needs a matching epoch.
    public string Serialize() => JsonSerializer.Serialize(new SavedSession(Epoch,
        progress.ToDictionary(pair => pair.Key, pair => new SavedProgress(pair.Value.StepId, pair.Value.Completed))));

    // Restores hotreload state, including state from the former per-line format (its line index is dropped:
    // the step replays from its first line). Unreadable state starts empty.
    public static QuestSession Restore(string? state)
    {
        var session = new QuestSession();
        if (string.IsNullOrEmpty(state)) return session;
        try
        {
            var saved = JsonSerializer.Deserialize<SavedSession>(state);
            if (saved?.Quests == null) return session;
            session.Epoch = saved.Epoch;
            foreach (var (id, quest) in saved.Quests) session.progress[id] = new(quest.StepId, quest.Completed);
        }
        catch (JsonException) { }
        return session;
    }

    // Step by id.
    private static QuestStep? Step(QuestSpec spec, string id) => spec.Steps!.FirstOrDefault(step => step.Id == id);

    // Hotreload state document: the epoch and per-quest progress.
    private sealed record SavedSession(string? Epoch, Dictionary<string, SavedProgress>? Quests);

    // One quest's hotreload progress.
    private sealed record SavedProgress(string? StepId, bool Completed);
}
