namespace NivalisModdingToolkit;

// A character the player should talk to next: the resolved NPC of a quest's current step. InstanceId is session-local.
public sealed record QuestTarget(string QuestId, string StepId, string Role, int InstanceId);

// Shows the player which characters have a quest step for them. Playback chooses the targets; implementations only display them.
public interface IQuestMarker
{
    // Marks exactly these characters and unmarks every other one this marker placed. Called every frame, so it must be cheap.
    void Show(IReadOnlyList<QuestTarget> targets);

    // Removes every mark this marker placed (scene change, new gameplay load, reload, disable).
    void Clear();

    // Marker state for GET /mod-quests Runtime.Marker; null when nothing is marked.
    object? Describe();
}

// Decides who carries the quest marker: the resolved NPC of each quest's current step, only while it is playable.
public sealed class QuestGuide
{
    private readonly IQuestMarker marker;

    // The characters marked by the last recomputation.
    public IReadOnlyList<QuestTarget> Targets { get; private set; } = Array.Empty<QuestTarget>();

    // The marker is injected so the decision stays independent of the native name tag (tests use a fake).
    public QuestGuide(IQuestMarker marker) => this.marker = marker;

    // Recomputes the targets from session progress and live role bindings and points the marker at them.
    public void Update(bool inGameplay, QuestSession session, IEnumerable<(QuestRoleMatch Match, NpcResolution Resolution)> bindings)
    {
        Targets = Select(inGameplay, session, bindings);
        marker.Show(Targets);
    }

    // Keeps the marker on the last computed targets between (throttled) recomputations.
    public void Refresh() => marker.Show(Targets);

    // Removes every mark until the next Update.
    public void Clear()
    {
        Targets = Array.Empty<QuestTarget>();
        marker.Clear();
    }

    // Marker state for the runtime status.
    public object? Describe() => marker.Describe();

    // One target per binding whose role plays its quest's current step and is resolved to a loaded character.
    public static IReadOnlyList<QuestTarget> Select(bool inGameplay, QuestSession session, IEnumerable<(QuestRoleMatch Match, NpcResolution Resolution)> bindings)
    {
        if (!inGameplay || session.Epoch == null) return Array.Empty<QuestTarget>();
        var targets = new List<QuestTarget>();
        foreach (var (match, resolution) in bindings)
        {
            var step = session.CurrentStep(match.QuestId);
            if (step?.Id == null || step.Npc != match.Role) continue;
            if (resolution.Status != "resolved" || resolution.InstanceId is not int id) continue;
            targets.Add(new(match.QuestId, step.Id, match.Role, id));
        }
        return targets;
    }
}
