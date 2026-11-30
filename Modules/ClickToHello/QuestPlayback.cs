using BepInEx;
using Nivalis;
using UnityEngine;
using UnityEngine.SceneManagement;
using Character = Nivalis.Character;

namespace NivalisModdingToolkit;

// Binds deployed quest specs to live characters and the gameplay epoch, and applies talks to the session.
internal sealed class QuestPlayback
{
    private static readonly string Folder = DeployedQuest.Folder(ToolkitPaths.Data);
    private readonly Action<string> log;
    private readonly QuestNpcResolver resolver = new();
    private string? signature;
    private float nextScan, nextEpoch;
    private int scene;

    public QuestSession Session { get; }
    public IReadOnlyList<DeployedQuest> Quests { get; private set; } = Array.Empty<DeployedQuest>();
    public bool InGameplay { get; private set; }

    // state is Click-to-Hello hotreload state (session progress), or null for a fresh session.
    public QuestPlayback(Action<string> log, string? state) { this.log = log; Session = QuestSession.Restore(state); }

    // Rescans deployed specs (every 2 s), tracks the gameplay epoch, and drops role pins on scene change.
    public void Refresh()
    {
        float now = Time.unscaledTime;
        if (now >= nextScan) { nextScan = now + 2; Rescan(); }
        int activeScene = SceneManager.GetActiveScene().handle;
        if (activeScene != scene) { resolver.Clear(); scene = activeScene; }
        if (now < nextEpoch) return;
        nextEpoch = now + 0.5f;
        string? epoch = GameplayEpoch.Read();
        InGameplay = epoch != null;
        if (epoch != null && Session.SetEpoch(epoch)) log($"Quest session progress cleared: new gameplay load ({epoch}).");
    }

    // Reloads specs when the deploy folder changes; progress survives where its quest and step still exist.
    private void Rescan()
    {
        string current = DeployedQuest.Signature(Folder);
        if (current == signature) return;
        signature = current;
        Quests = DeployedQuest.LoadAll(Folder, log);
        Session.SetSpecs(Quests.Where(q => q.Valid && Supported(q.Spec!)).Select(q => q.Spec!));
        log($"Quest playback loaded {Quests.Count(q => q.Valid)} of {Quests.Count} deployed specs.");
    }

    // Phase 1 playback supports the dialogue menu and session progress only; mod-progress stays gated (G2).
    public static string? Unsupported(QuestSpec spec) =>
        spec.Capabilities?.FirstOrDefault(c => c is not (QuestSpecValidator.DialogueMenu or "session-progress"));

    // Whether the runtime can play every capability the spec requests.
    private static bool Supported(QuestSpec spec) => Unsupported(spec) == null;

    // The conversation a character offers the player by quest precedence, or none (caller shows the greeting). No progress.
    public QuestConversation Talk(Character npc)
    {
        if (!InGameplay) return QuestConversation.None("no-gameplay");
        var loaded = QuestCandidates.Read(log, out _);
        int id = npc.GetInstanceID();
        var roles = Bindings(loaded).Where(b => b.Resolution.InstanceId == id).Select(b => b.Match).ToList();
        var offer = Session.Begin(roles);
        if (offer.QuestId != null) log($"Quest {offer.QuestId}/{offer.StepId}: {offer.Kind} on {npc.name} (#{id}).");
        return offer;
    }

    // Live resolution of every playable role, pinned for the scene like GET /mod-quests.
    public IEnumerable<(QuestRoleMatch Match, NpcResolution Resolution)> Bindings(IReadOnlyList<NpcFacts> loaded)
    {
        foreach (var quest in Quests.Where(q => q.Valid && Supported(q.Spec!)))
            foreach (var (role, npc) in quest.Spec!.Npcs!)
                yield return (new(quest.Spec.Id!, role), resolver.Resolve($"{quest.Spec.Id}/{role}", npc.Identity!, loaded));
    }

    // The loaded character currently bound to a quest role, for API talk requests.
    public Character? Find(string questId, string role)
    {
        var binding = Bindings(QuestCandidates.Read(log, out _)).FirstOrDefault(b => b.Match == new QuestRoleMatch(questId, role));
        if (binding.Resolution?.InstanceId is not int id) return null;
        foreach (var npc in Character.instances)
            if (npc != null && npc.GetInstanceID() == id) return npc;
        return null;
    }
}
