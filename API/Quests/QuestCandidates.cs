using Nivalis;
using UnityEngine;
using UnityEngine.SceneManagement;
using Character = Nivalis.Character;

namespace NivalisModdingToolkit;

// Reads identity and eligibility facts for loaded, active characters (GET /quest-candidates).
internal static class QuestCandidates
{
    // Captures one NpcFacts row per loaded active character; unreadable characters are logged and counted.
    public static List<NpcFacts> Read(Action<string> log, out int skipped)
    {
        var rows = new List<NpcFacts>();
        skipped = 0;
        if (Character.instances == null) return rows;
        foreach (var npc in Character.instances)
        {
            if (npc == null) continue;
            var go = npc.gameObject;
            if (!go.activeInHierarchy || !go.scene.IsValid() || !go.scene.isLoaded) continue;
            try { rows.Add(Facts(npc)); }
            catch (Exception error) { skipped++; log($"Could not read quest facts for {go.name}: {error.Message}"); }
        }
        return rows;
    }

    // Response for GET /quest-candidates, nearest to the player first.
    public static object Capture(Action<string> log)
    {
        var rows = Read(log, out int skipped);
        var player = PlayerPosition();
        var npcs = rows.Select(npc => new
        {
            npc.InstanceId, npc.ObjectName, npc.PrefabKey, npc.Scene, Position = new QuestPoint(npc.X, npc.Y, npc.Z),
            DistanceFromPlayer = player == null ? (float?)null : Vector3.Distance(player.Value, new Vector3(npc.X, npc.Y, npc.Z)),
            Identity = npc.PersonGuid != null
                ? new { Kind = "person", PersonGuid = (string?)npc.PersonGuid, Prefab = (string?)null, Scene = (string?)null }
                : new { Kind = "selector", PersonGuid = (string?)null, Prefab = (string?)npc.PrefabKey, Scene = (string?)npc.Scene },
            npc.PersonAsset, npc.TechnicalName, npc.HasStory, npc.Vendor, npc.InConversation, npc.HasDialogueInteraction, npc.Working,
            Eligible = CrowdEligibility.QuestRoleRejection(npc) == null, Rejection = CrowdEligibility.QuestRoleRejection(npc)
        }).OrderBy(row => row.DistanceFromPlayer ?? float.MaxValue).ThenBy(row => row.InstanceId).ToArray();
        return new
        {
            CapturedAt = DateTimeOffset.Now, ActiveScene = SceneManager.GetActiveScene().name,
            Scope = "Active Nivalis.Character objects in loaded scenes. InstanceId is session-local diagnostics only; persist Identity. Eligibility uses the Click-to-Hello crowd rule.",
            PlayerPosition = player == null ? null : new QuestPoint(player.Value.x, player.Value.y, player.Value.z),
            Skipped = skipped, Count = npcs.Length, EligibleCount = npcs.Count(row => row.Eligible),
            PersonCount = npcs.Count(row => row.Identity.Kind == "person"), Npcs = npcs
        };
    }

    // Reads one character. Person (via CharacterNameDisplay) carries the save-persisted GUID when assigned.
    private static NpcFacts Facts(Character npc)
    {
        var display = npc.NameDisplay;
        var person = display == null ? null : display.person;
        var communication = npc.Communication;
        string? guid = person == null ? null : person.Guid;
        var position = npc.transform.position;
        return new NpcFacts(npc.GetInstanceID(), npc.gameObject.name, npc.gameObject.scene.name, position.x, position.y, position.z,
            string.IsNullOrWhiteSpace(guid) ? null : guid, person == null ? null : person.name,
            person == null ? null : person.articyTechnicalName, display != null,
            communication != null && communication.Head != null, display != null && display.hasStory,
            npc.Vendor != null || npc.PooledVendor != null,
            communication != null && (communication.IsConversation || communication.IsPlayerDialogue),
            npc.DialogueInteraction != null, display != null && display.IsWorking());
    }

    // Local player position, or null outside gameplay.
    internal static Vector3? PlayerPosition()
    {
        if (!Singleton<PlayerManager>.InstanceExist(out var manager)) return null;
        var character = manager.LocalPlayer?.Character;
        return character == null ? null : character.transform.position;
    }
}
