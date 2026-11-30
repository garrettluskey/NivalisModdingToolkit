using System.Text.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NivalisModdingToolkit;

// Builds the runtime status JSON that GET /mod-quests merges per quest (current step, next target, playability).
internal static class QuestStatusReport
{
    // Holding a quest NPC at a spot is not offered: crowd NPCs follow the game's saved ghost simulation (Quests/PHASE0.md G7).
    public const string Spot = "unsupported: quest NPCs keep their crowd routine between conversations (Quests/PHASE0.md G7)";

    // During a conversation the speaker is held by the game's own dialogue AI action and released when the menu closes (G7).
    public const string Conversation = "native dialogue action while the menu is open; released on close (Quests/PHASE0.md G7)";

    // Full runtime snapshot; Unity reads happen on the main thread inside Click-to-Hello's Update.
    public static string Build(QuestPlayback playback, string? suppressed, object? lastEvent, object? lastCommand, object? bubble, object? menu, object? marker, object? speaker, Action<string> log)
    {
        var loaded = QuestCandidates.Read(log, out _);
        var bindings = playback.Bindings(loaded).ToDictionary(b => b.Match, b => b.Resolution);
        var player = QuestCandidates.PlayerPosition();
        var quests = playback.Quests.Select(quest => Describe(quest, playback, bindings, loaded, player)).ToArray();
        return JsonSerializer.Serialize(new
        {
            Runtime = "Click-to-Hello quest playback",
            Persistence = "session-only: kept through Click-to-Hello hotreload within one gameplay load; cleared by a new gameplay load, disabling Click-to-Hello, or a coordinator reload (F7). Never written to saves.",
            PublishedAt = Time.realtimeSinceStartup, ActiveScene = SceneManager.GetActiveScene().name,
            playback.Session.Epoch, playback.InGameplay, Suppressed = suppressed, LastEvent = lastEvent, LastCommand = lastCommand,
            Menu = menu ?? new { MenuOpen = false }, Bubble = bubble, Marker = marker,
            Hold = new { Spot, Conversation, Speaker = speaker }, Quests = quests
        });
    }

    // One quest's progress, next target, and why it is (not) playable right now.
    private static object Describe(DeployedQuest quest, QuestPlayback playback, IReadOnlyDictionary<QuestRoleMatch, NpcResolution> bindings,
        IReadOnlyList<NpcFacts> loaded, Vector3? player)
    {
        var spec = quest.Spec;
        if (!quest.Valid || spec?.Id == null) return new { Id = spec?.Id, quest.File, Playable = false, Reason = "Spec is invalid; see Errors in GET /mod-quests." };
        string? unsupported = QuestPlayback.Unsupported(spec);
        var state = playback.Session.State(spec.Id);
        var steps = spec.Steps!;
        int stepIndex = Math.Max(0, state.StepId == null ? 0 : Array.FindIndex(steps, s => s.Id == state.StepId));
        string? role = playback.Session.NextRole(spec.Id);
        var resolution = role == null ? null : bindings.GetValueOrDefault(new QuestRoleMatch(spec.Id, role));
        var target = resolution?.InstanceId is int id ? loaded.FirstOrDefault(n => n.InstanceId == id) : null;
        string status = state.Completed ? "completed" : state.StepId == null ? "not-started" : "active";
        string? reason = unsupported != null ? $"Capability '{unsupported}' is gated (Quests/PHASE0.md)."
            : !playback.InGameplay ? "No gameplay loaded."
            : state.Completed ? "Completed this session. Reset to replay: POST /mod-quests/action?action=reset&quest=" + spec.Id
            : resolution?.Status != "resolved" ? $"Next NPC '{role}' is {resolution?.Status ?? "unresolved"}: {resolution?.Note}"
            : null;
        return new
        {
            spec.Id, quest.File, Status = status, Step = state.StepId ?? steps[0].Id, StepNumber = stepIndex + 1, StepCount = steps.Length,
            LinesInStep = steps[stepIndex].Lines!.Length, Replies = steps[stepIndex].Replies ?? new[] { QuestSession.DefaultReply },
            Next = role == null ? null : new
            {
                Role = role, Description = spec.Npcs![role].Role, Resolution = resolution?.Status, Scene = target?.Scene,
                Position = target == null ? null : new QuestPoint(target.X, target.Y, target.Z),
                DistanceFromPlayer = target == null || player == null ? (float?)null : Vector3.Distance(player.Value, new Vector3(target.X, target.Y, target.Z))
            },
            Playable = reason == null, Reason = reason
        };
    }
}
