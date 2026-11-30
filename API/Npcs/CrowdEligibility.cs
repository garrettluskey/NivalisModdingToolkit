namespace NivalisModdingToolkit;

// Facts about one loaded character, read once on Unity's main thread. InstanceId is session-local.
public sealed record NpcFacts(int InstanceId, string ObjectName, string Scene, float X, float Y, float Z,
    string? PersonGuid, string? PersonAsset, string? TechnicalName, bool HasNameDisplay, bool HasHead,
    bool HasStory, bool Vendor, bool InConversation, bool HasDialogueInteraction, bool Working = false)
{
    // Prefab-derived key that is stable across sessions, unlike the instance ID.
    public string PrefabKey => CrowdEligibility.PrefabKey(ObjectName);
}

// The crowd-NPC eligibility rule shared by Click-to-Hello and mod-owned quests.
public static class CrowdEligibility
{
    // Returns why a character cannot be a crowd interaction target, or null when it can.
    // working: the game reports the character on shift (e.g. the player's employee), which hides its overhead displays.
    public static string? Rejection(bool hasNameDisplay, bool hasStory, bool vendor, bool inConversation, bool hasHead, bool working = false)
    {
        if (vendor) return "vendor";
        if (working) return "working";
        if (!hasNameDisplay) return "no-name-display";
        if (hasStory) return "has-story";
        if (inConversation) return "in-conversation";
        if (!hasHead) return "no-head";
        return null;
    }

    // Applies the shared rule to captured facts.
    public static string? Rejection(NpcFacts npc) =>
        Rejection(npc.HasNameDisplay, npc.HasStory, npc.Vendor, npc.InConversation, npc.HasHead, npc.Working);

    // Quest-role rule: the crowd rule without "working", since quest lines use the dialogue menu, not overhead displays.
    public static string? QuestRoleRejection(NpcFacts npc) =>
        Rejection(npc.HasNameDisplay, npc.HasStory, npc.Vendor, npc.InConversation, npc.HasHead);

    // Strips Unity's instantiation suffix so pooled copies of one prefab share a key.
    public static string PrefabKey(string objectName)
    {
        const string clone = "(Clone)";
        string name = objectName.Trim();
        while (name.EndsWith(clone, StringComparison.Ordinal)) name = name[..^clone.Length].TrimEnd();
        return name;
    }
}
