using BepInEx;
using System.Collections.Specialized;
using System.Text.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NivalisModdingToolkit;

// GET /mod-quests: deployed specs (authored input), live role resolution and playback runtime state (observations).
internal sealed class ModQuestCatalog
{
    // The playback runtime republishes at least once per second; older status means it stopped updating.
    private const float StaleSeconds = 5;
    private static string Folder => DeployedQuest.Folder(ToolkitPaths.Data);
    private readonly QuestNpcResolver resolver = new();
    private int scene;

    // Validates every deployed spec, resolves its roles, and merges the runtime's per-quest playback state.
    public object Capture(Action<string> log)
    {
        int activeScene = SceneManager.GetActiveScene().handle;
        if (activeScene != scene) { resolver.Clear(); scene = activeScene; }
        var loaded = QuestCandidates.Read(log, out int skipped);
        using var runtime = Runtime();
        var quests = DeployedQuest.LoadAll(Folder, log).Select(quest => Describe(quest, loaded, runtime?.RootElement)).ToArray();
        return new
        {
            CapturedAt = DateTimeOffset.Now, ActiveScene = SceneManager.GetActiveScene().name, Folder, FolderExists = Directory.Exists(Folder),
            Scope = "Spec = authored input. Roles = this endpoint's live resolution. Runtime = Click-to-Hello session playback state.",
            SkippedNpcs = skipped, Count = quests.Length,
            Runtime = runtime == null ? null : (object)new
            {
                Running = true, Epoch = Get(runtime.RootElement, "Epoch"), InGameplay = Get(runtime.RootElement, "InGameplay"),
                Suppressed = Get(runtime.RootElement, "Suppressed"), Persistence = Get(runtime.RootElement, "Persistence"),
                LastEvent = Get(runtime.RootElement, "LastEvent"), LastCommand = Get(runtime.RootElement, "LastCommand"),
                Menu = Get(runtime.RootElement, "Menu"), Bubble = Get(runtime.RootElement, "Bubble"),
                Marker = Get(runtime.RootElement, "Marker"), Hold = Get(runtime.RootElement, "Hold")
            },
            Quests = quests
        };
    }

    // One deployed file: validation, per-role resolution, capability status, and playback state.
    private object Describe(DeployedQuest quest, IReadOnlyList<NpcFacts> loaded, JsonElement? runtime)
    {
        var spec = quest.Spec;
        var roles = !quest.Valid ? null : spec!.Npcs!.ToDictionary(pair => pair.Key,
            pair => resolver.Resolve($"{spec.Id}/{pair.Key}", pair.Value.Identity!, loaded));
        JsonElement? state = null;
        if (runtime?.TryGetProperty("Quests", out var list) == true)
            foreach (var item in list.EnumerateArray())
                if (item.TryGetProperty("Id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == spec?.Id) state = item.Clone();
        var capabilities = (spec?.Capabilities ?? Array.Empty<string>()).Distinct().ToDictionary(c => c, c => Capability(c, runtime != null));
        string? reason = !quest.Valid ? "Spec is invalid; see Errors."
            : runtime == null ? "Playback runtime is not running: enable Click-to-Hello in Settings → Modules (or it is loading/suspended)."
            : state == null ? "Playback runtime has not loaded this spec yet; retry in a few seconds."
            : state.Value.GetProperty("Playable").GetBoolean() ? null : Get(state.Value, "Reason")?.ToString();
        return new
        {
            quest.File, spec?.Id, spec?.Title, Valid = quest.Valid, quest.Errors,
            Roles = roles, AllRolesResolved = roles != null && roles.Values.All(r => r.Status == "resolved"),
            Capabilities = capabilities, Playable = quest.Valid && reason == null, PlayabilityReason = reason, Runtime = state
        };
    }

    // Phase 1 capability status given whether the playback runtime is running.
    private static string Capability(string capability, bool running) => capability switch
    {
        QuestSpecValidator.DialogueMenu => running ? "implemented: native dialogue menu with mod text (Click-to-Hello)" : "unavailable: Click-to-Hello is not running",
        "session-progress" => running ? "implemented: session-only playback (Click-to-Hello)" : "unavailable: Click-to-Hello is not running",
        "mod-progress" => "gated: no verified loaded-save identity (Quests/PHASE0.md G2)",
        _ => "rejected"
    };

    // POST /mod-quests/action: queue a talk/reset for the playback runtime; the outcome appears in Runtime.LastCommand.
    public static object Send(NameValueCollection query)
    {
        var command = QuestCommand.Parse(query, out string? error) ?? throw new ApiFailure(400, error!);
        using (var runtime = Runtime())
            if (runtime == null) throw new ApiFailure(409, "Playback runtime is not running: enable Click-to-Hello.");
        if (!QuestRuntimeChannel.TrySend(command.ToLine())) throw new ApiFailure(409, "Another quest action is still pending; retry.");
        return new { Queued = true, command.Nonce, command.Action, command.Quest, command.Role,
            Check = "GET /mod-quests: Runtime.LastCommand with this Nonce, then the quest's Runtime." };
    }

    // The runtime's status document when fresh, else null.
    private static JsonDocument? Runtime()
    {
        if (QuestRuntimeChannel.ReadStatus() is not { } json) return null;
        var document = JsonDocument.Parse(json);
        if (document.RootElement.TryGetProperty("PublishedAt", out var at) && Time.realtimeSinceStartup - at.GetSingle() <= StaleSeconds) return document;
        document.Dispose();
        return null;
    }

    // A copied property value (detached from the disposed document), or null.
    private static object? Get(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.Clone() : null;
}
