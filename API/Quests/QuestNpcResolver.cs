namespace NivalisModdingToolkit;

// Outcome of binding a quest role to a loaded character this session. InstanceId is never persisted.
public sealed record NpcResolution(string Status, int? InstanceId, int Matches, int Ineligible, bool Pinned, string? Note);

// Resolves spec identities against loaded characters and pins the choice for the rest of the session.
public sealed class QuestNpcResolver
{
    private readonly Dictionary<string, int> pins = new();

    // pinKey is "<questId>/<role>"; a pinned character is kept while it still matches and stays eligible.
    public NpcResolution Resolve(string pinKey, NpcIdentitySpec identity, IReadOnlyList<NpcFacts> loaded)
    {
        var matches = loaded.Where(npc => Matches(identity, npc)).ToList();
        var eligible = matches.Where(npc => CrowdEligibility.QuestRoleRejection(npc) == null).ToList();
        int ineligible = matches.Count - eligible.Count;
        if (pins.TryGetValue(pinKey, out int pinned) && eligible.Any(npc => npc.InstanceId == pinned))
            return new("resolved", pinned, eligible.Count, ineligible, true, null);
        pins.Remove(pinKey);
        if (eligible.Count == 0)
            return new(ineligible > 0 ? "ineligible" : "absent", null, 0, ineligible, false,
                ineligible > 0 ? "Matching characters are story NPCs, vendors, in conversation, or lack a head/name display." : "No loaded character matches; travel to the scene or wait for the crowd to spawn.");
        if (identity.Kind == "person" && eligible.Count > 1)
            return new("ambiguous", null, eligible.Count, ineligible, false, "Several loaded characters share this Person GUID.");
        var chosen = identity.Kind == "person" ? eligible[0] : eligible.OrderBy(npc => Distance(identity.Near!, npc)).First();
        pins[pinKey] = chosen.InstanceId;
        return new("resolved", chosen.InstanceId, eligible.Count, ineligible, false,
            identity.Kind == "selector" ? "Role selector: the individual can differ between sessions." : null);
    }

    // Drops every pin, for example after an active-scene change.
    public void Clear() => pins.Clear();

    // Identity match before eligibility filtering.
    private static bool Matches(NpcIdentitySpec identity, NpcFacts npc)
    {
        if (identity.Kind == "person")
            return npc.PersonGuid != null && identity.PersonGuid != null && Normalize(npc.PersonGuid) == Normalize(identity.PersonGuid);
        if (identity.Kind != "selector" || identity.Near == null) return false;
        return string.Equals(npc.PrefabKey, identity.Prefab, StringComparison.OrdinalIgnoreCase)
            && string.Equals(npc.Scene, identity.Scene, StringComparison.Ordinal)
            && Distance(identity.Near, npc) <= identity.Radius;
    }

    // Compares GUIDs written with or without hyphens.
    private static string Normalize(string guid) => guid.Replace("-", "").ToLowerInvariant();

    // Straight-line distance in world units.
    private static float Distance(QuestPoint point, NpcFacts npc)
    {
        float dx = point.X - npc.X, dy = point.Y - npc.Y, dz = point.Z - npc.Z;
        return MathF.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
