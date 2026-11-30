using System.Text.Json;
using System.Text.RegularExpressions;

namespace NivalisModdingToolkit;

// Offline and runtime check that a quest spec stays within Phase 1 (mod-owned, crowd NPCs, no native writes).
public static class QuestSpecValidator
{
    public const int SchemaVersion = 1;
    public const int MaxNpcs = 6, MaxSteps = 12, MaxLines = 4, MaxLineLength = 140, MaxReplies = 3, MaxReplyLength = 60;
    public const float MaxSelectorRadius = 25f;

    // The one playback capability: steps play in the native dialogue menu (Quests/PHASE0.md, G3).
    public const string DialogueMenu = "dialogue-menu";

    // Capabilities a Phase 1 spec may request. Runtime support for each is reported separately (/mod-quests).
    public static readonly IReadOnlySet<string> Allowed = new HashSet<string> { DialogueMenu, "session-progress", "mod-progress" };

    // Former capabilities, rejected with the replacement to use.
    private static readonly IReadOnlyDictionary<string, string> Retired = new Dictionary<string, string> { ["overhead-line"] = DialogueMenu };

    // Capabilities that would write native game/save state; rejected until Phase 2 feasibility evidence exists.
    public static readonly IReadOnlySet<string> Native = new HashSet<string>
    {
        "native-quest-log", "native-quest-start", "native-save-write", "native-dialogue-injection",
        "native-dialogue-start", "item-grant", "money-grant"
    };

    private static readonly string[] SessionIdNames = { "instanceid", "characterid", "snapshotid" };
    private static readonly Regex Slug = new("^[a-z0-9]+(-[a-z0-9]+)*$");
    private static readonly Regex Key = new("^[a-z][a-z0-9-]*$");
    private static readonly Regex Guid32 = new("^[0-9a-fA-F]{32}$|^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$");

    // Parses and validates spec text. questDirectory, when given, also checks that the id matches the quest folder.
    public static IReadOnlyList<string> Validate(string json, string? questDirectory = null)
    {
        var spec = QuestSpec.Parse(json, out string? error, out var document);
        using (document)
        {
            if (spec == null) return new[] { error ?? "Spec is empty." };
            var errors = new List<string>();
            ScanSessionIds(document!.RootElement, "$", errors);
            ScanUnknownFields(document.RootElement, errors);
            Validate(spec, questDirectory, errors);
            return errors;
        }
    }

    // Applies all spec rules, appending human-readable errors.
    public static void Validate(QuestSpec spec, string? questDirectory, List<string> errors)
    {
        CheckHeader(spec, questDirectory, errors);
        CheckCapabilities(spec.Capabilities, errors);
        CheckNpcs(spec.Npcs, errors);
        CheckSteps(spec, errors);
    }

    // Schema, slug, title and phase.
    private static void CheckHeader(QuestSpec spec, string? questDirectory, List<string> errors)
    {
        if (spec.Schema != SchemaVersion) errors.Add($"schema must be {SchemaVersion}.");
        if (spec.Id == null || !Slug.IsMatch(spec.Id)) errors.Add("id must be a lowercase kebab-case slug.");
        else if (questDirectory != null && spec.Id != Path.GetFileName(Path.TrimEndingDirectorySeparator(questDirectory)))
            errors.Add("id must equal the quest folder name.");
        if (string.IsNullOrWhiteSpace(spec.Title) || spec.Title.Length > 60) errors.Add("title is required (at most 60 characters).");
        if (spec.Phase != 1) errors.Add("phase must be 1; native quest integration (Phase 2) is gated (Quests/PHASE0.md, G5).");
    }

    // Rejects native-write and unknown capabilities.
    private static void CheckCapabilities(string[]? capabilities, List<string> errors)
    {
        if (capabilities == null || capabilities.Length == 0) { errors.Add("capabilities must list at least one capability."); return; }
        foreach (string capability in capabilities)
        {
            if (Native.Contains(capability)) errors.Add($"capability '{capability}' writes native game state; Phase 1 quests are mod-owned.");
            else if (Retired.TryGetValue(capability, out string? replacement)) errors.Add($"capability '{capability}' is retired; use '{replacement}'.");
            else if (!Allowed.Contains(capability)) errors.Add($"capability '{capability}' is unknown.");
        }
        if (capabilities.Distinct().Count() != capabilities.Length) errors.Add("capabilities must not repeat.");
        if (!capabilities.Contains(DialogueMenu)) errors.Add($"capabilities must include '{DialogueMenu}' (how steps are presented).");
    }

    // Each NPC role needs a resolvable cross-session identity. Eligibility is observed live (/mod-quests), not authored.
    private static void CheckNpcs(Dictionary<string, QuestNpc>? npcs, List<string> errors)
    {
        if (npcs == null || npcs.Count == 0 || npcs.Count > MaxNpcs) { errors.Add($"npcs must contain 1-{MaxNpcs} roles."); return; }
        var identities = new HashSet<string>();
        foreach (var (key, npc) in npcs)
        {
            string at = $"npcs.{key}";
            if (!Key.IsMatch(key)) errors.Add($"{at}: key must be lowercase kebab-case.");
            if (npc == null) { errors.Add($"{at}: is null."); continue; }
            if (string.IsNullOrWhiteSpace(npc.Role)) errors.Add($"{at}.role describes the person's role/place and is required.");
            string? identity = CheckIdentity(npc.Identity, at, errors);
            if (identity != null && !identities.Add(identity)) errors.Add($"{at}: identity duplicates another role; reuse one role key instead.");
        }
    }

    // Validates one identity and returns a normalized comparison key when valid.
    private static string? CheckIdentity(NpcIdentitySpec? identity, string at, List<string> errors)
    {
        if (identity == null) { errors.Add($"{at}.identity is required."); return null; }
        if (identity.Kind == "person")
        {
            if (identity.PersonGuid == null || !Guid32.IsMatch(identity.PersonGuid)) { errors.Add($"{at}.identity.personGuid must be a Person GUID from /quest-candidates."); return null; }
            if (identity.Prefab != null || identity.Near != null) errors.Add($"{at}.identity: person identities must not also carry selector fields.");
            return "person:" + identity.PersonGuid.Replace("-", "").ToLowerInvariant();
        }
        if (identity.Kind != "selector") { errors.Add($"{at}.identity.kind must be 'person' or 'selector' (unresolved identities cannot ship)."); return null; }
        if (identity.PersonGuid != null) errors.Add($"{at}.identity: selector identities must not carry personGuid.");
        if (string.IsNullOrWhiteSpace(identity.Prefab) || identity.Prefab.Contains("(Clone)") || int.TryParse(identity.Prefab, out _))
            errors.Add($"{at}.identity.prefab must be a prefab key from /quest-candidates (no '(Clone)' or numeric IDs).");
        if (string.IsNullOrWhiteSpace(identity.Scene)) errors.Add($"{at}.identity.scene is required.");
        if (identity.Near == null || !float.IsFinite(identity.Near.X) || !float.IsFinite(identity.Near.Y) || !float.IsFinite(identity.Near.Z))
            errors.Add($"{at}.identity.near must be a finite world position.");
        if (!(identity.Radius > 0 && identity.Radius <= MaxSelectorRadius)) errors.Add($"{at}.identity.radius must be in (0, {MaxSelectorRadius}].");
        return $"selector:{identity.Prefab}|{identity.Scene}|{identity.Near?.X:0.#}|{identity.Near?.Y:0.#}|{identity.Near?.Z:0.#}";
    }

    // Linear flow: unique steps, known NPCs, bounded lines, every step reachable, ends on one completing step.
    private static void CheckSteps(QuestSpec spec, List<string> errors)
    {
        var steps = spec.Steps;
        if (steps == null || steps.Length == 0 || steps.Length > MaxSteps) { errors.Add($"steps must contain 1-{MaxSteps} steps."); return; }
        var byId = new Dictionary<string, QuestStep>();
        foreach (var step in steps)
        {
            if (step?.Id == null || !Key.IsMatch(step.Id)) { errors.Add("steps[].id must be lowercase kebab-case."); continue; }
            if (!byId.TryAdd(step.Id, step)) errors.Add($"steps.{step.Id}: duplicate id.");
            if (step.Npc == null || spec.Npcs?.ContainsKey(step.Npc) != true) errors.Add($"steps.{step.Id}.npc must name a role in npcs.");
            if (step.Lines == null || step.Lines.Length == 0 || step.Lines.Length > MaxLines) errors.Add($"steps.{step.Id}.lines must contain 1-{MaxLines} lines.");
            else if (step.Lines.Any(line => string.IsNullOrWhiteSpace(line) || line.Length > MaxLineLength))
                errors.Add($"steps.{step.Id}.lines must be non-empty and at most {MaxLineLength} characters.");
            CheckReplies(step, errors);
            if (step.Completes != (step.Next == null)) errors.Add($"steps.{step.Id}: exactly the final step (no next) must complete the quest.");
        }
        if (byId.Count != steps.Length) return;
        var visited = new HashSet<string>();
        for (var current = steps[0]; current != null; current = current.Next == null ? null : byId.GetValueOrDefault(current.Next))
        {
            if (!visited.Add(current.Id!)) { errors.Add($"steps.{current.Id}: flow loops; Phase 1 flow is linear."); break; }
            if (current.Next != null && !byId.ContainsKey(current.Next)) errors.Add($"steps.{current.Id}.next '{current.Next}' does not exist.");
        }
        foreach (string orphan in byId.Keys.Where(id => !visited.Contains(id))) errors.Add($"steps.{orphan}: unreachable from the first step.");
        foreach (string unused in spec.Npcs?.Keys.Where(key => steps.All(step => step.Npc != key)) ?? Enumerable.Empty<string>())
            errors.Add($"npcs.{unused}: role is not used by any step.");
    }

    // Optional player replies under the step's last line: 1-3 distinct short strings. Each one continues the linear flow.
    private static void CheckReplies(QuestStep step, List<string> errors)
    {
        if (step.Replies == null) return;
        string at = $"steps.{step.Id}.replies";
        if (step.Replies.Length == 0 || step.Replies.Length > MaxReplies) errors.Add($"{at} must contain 1-{MaxReplies} replies, or be omitted for a single Continue.");
        else if (step.Replies.Any(reply => string.IsNullOrWhiteSpace(reply) || reply.Length > MaxReplyLength))
            errors.Add($"{at} must be non-empty and at most {MaxReplyLength} characters each.");
        else if (step.Replies.Distinct(StringComparer.OrdinalIgnoreCase).Count() != step.Replies.Length) errors.Add($"{at} must not repeat.");
    }

    // Authored fields per object. Anything else (copied observations, notes, handoff metadata) is rejected to keep one shallow spec.
    private static readonly string[] RootFields = { "schema", "id", "title", "phase", "capabilities", "npcs", "steps" };
    private static readonly string[] NpcFields = { "role", "identity" };
    private static readonly string[] IdentityFields = { "kind", "personGuid", "prefab", "scene", "near", "radius" };
    private static readonly string[] StepFields = { "id", "npc", "lines", "replies", "next", "completes" };

    // Rejects fields outside the authored schema, including the retired per-role "evidence" observation block.
    private static void ScanUnknownFields(JsonElement root, List<string> errors)
    {
        if (root.ValueKind != JsonValueKind.Object) return;
        CheckFields(root, "$", RootFields, errors);
        if (TryField(root, "npcs", out var npcs) && npcs.ValueKind == JsonValueKind.Object)
            foreach (var npc in npcs.EnumerateObject().Where(n => n.Value.ValueKind == JsonValueKind.Object))
            {
                CheckFields(npc.Value, $"npcs.{npc.Name}", NpcFields, errors);
                if (TryField(npc.Value, "identity", out var identity) && identity.ValueKind == JsonValueKind.Object)
                {
                    CheckFields(identity, $"npcs.{npc.Name}.identity", IdentityFields, errors);
                    if (TryField(identity, "near", out var near) && near.ValueKind == JsonValueKind.Object)
                        CheckFields(near, $"npcs.{npc.Name}.identity.near", new[] { "x", "y", "z" }, errors);
                }
            }
        if (TryField(root, "steps", out var steps) && steps.ValueKind == JsonValueKind.Array)
            foreach (var step in steps.EnumerateArray().Where(s => s.ValueKind == JsonValueKind.Object))
                CheckFields(step, "steps[]", StepFields, errors);
    }

    // Match the deserializer's case-insensitive property lookup.
    private static bool TryField(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            { value = property.Value; return true; }
        value = default;
        return false;
    }

    // Appends one error per property not in the allowed list (case-insensitive, like the deserializer).
    private static void CheckFields(JsonElement element, string at, string[] allowed, List<string> errors)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (allowed.Contains(property.Name, StringComparer.OrdinalIgnoreCase) || SessionIdNames.Contains(property.Name.ToLowerInvariant())) continue;
            errors.Add(property.Name.Equals("evidence", StringComparison.OrdinalIgnoreCase)
                ? $"{at}.evidence: not part of the spec; eligibility is observed live by GET /mod-quests."
                : $"{at}.{property.Name}: unknown field; the spec holds only authored quest content.");
        }
    }

    // Session-local IDs (instance/character/snapshot) must never be persisted as identities.
    private static void ScanSessionIds(JsonElement element, string path, List<string> errors)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (var item in element.EnumerateArray()) ScanSessionIds(item, $"{path}[{index++}]", errors);
            return;
        }
        if (element.ValueKind != JsonValueKind.Object) return;
        foreach (var property in element.EnumerateObject())
        {
            if (SessionIdNames.Contains(property.Name.ToLowerInvariant()))
                errors.Add($"{path}.{property.Name}: session-local IDs must not be persisted; use a person or selector identity.");
            ScanSessionIds(property.Value, $"{path}.{property.Name}", errors);
        }
    }
}
