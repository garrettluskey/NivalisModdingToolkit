using BepInEx;
using Il2CppInterop.Runtime;
using Nivalis;
using System.Text.Json;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NpcInspector;

public sealed class Inspector : IReloadableModule
{
    private Action<string> log = null!;
    private bool refreshPending;
    private InspectorApi? api;
    private bool apiStarted;
    private ClickGreeting? greeting;
    private FeatureSettings features = new();
    private ModulesMenu? modulesMenu;
    private NpcRow[] rows = Array.Empty<NpcRow>();
    private bool visible;
    private bool includeInactive;
    private int page;
    private string status = "No snapshot yet";
    private GUIStyle? textStyle;
    private static readonly string OutputPath = Path.Combine(Paths.BepInExRootPath, "NpcInspector", "npcs.json");
    private int PageSize => Math.Max(1, (Screen.height - 150) / 24);

    public void Initialize(Action<string> logger, string? state)
    {
        log = logger;
        features = FeatureSettings.Load(log);
        greeting = features.Greeting ? new ClickGreeting(log) : null;
        modulesMenu = new ModulesMenu(() => features, ApplyFeatures, log);
        if (state != null)
        {
            var saved = JsonSerializer.Deserialize<ViewState>(state)!;
            visible = saved.Visible;
            includeInactive = saved.IncludeInactive;
        }
        refreshPending = visible;
        if (!features.Inspector) { visible = false; refreshPending = false; }
    }

    public string CaptureState() => JsonSerializer.Serialize(new ViewState(visible, includeInactive));

    public void Dispose()
    {
        modulesMenu?.Dispose();
        modulesMenu = null;
        greeting?.Dispose();
        greeting = null;
        api?.Dispose();
        api = null;
        rows = Array.Empty<NpcRow>();
        textStyle = null;
    }

    private sealed record ViewState(bool Visible, bool IncludeInactive);

    private void ApplyFeatures(FeatureSettings updated)
    {
        updated.Save();
        if (!updated.Inspector) { visible = false; refreshPending = false; rows = Array.Empty<NpcRow>(); }
        if (!updated.Api) { api?.Dispose(); api = null; apiStarted = false; }
        if (!updated.Greeting) { greeting?.Dispose(); greeting = null; }
        else if (greeting == null) greeting = new ClickGreeting(log);
        features = updated;
        log($"Modules applied: inspector={features.Inspector}, API={features.Api}, greeting={features.Greeting}.");
    }

    public void Update()
    {
        modulesMenu?.Update();
        if (features.Api && !apiStarted)
        {
            apiStarted = true;
            try
            {
                api = new InspectorApi(
                    inactive => JsonSerializer.Serialize(CaptureSnapshot(inactive)),
                    () => JsonSerializer.Serialize(new { Status = "ok", ApiVersion = 1,
                        BuildId = typeof(Inspector).Module.ModuleVersionId.ToString(),
                        ActiveScene = SceneManager.GetActiveScene().name, InspectorOpen = visible,
                        Modules = features }), log);
            }
            catch (Exception error) { log($"NPC API could not start; F7 retries: {error.Message}"); }
        }
        api?.Update();
        greeting?.Update(visible);
        if (!features.Inspector) return;
        if (refreshPending) { refreshPending = false; Refresh(); }
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.f8Key.wasPressedThisFrame)
        {
            visible = !visible;
            if (visible) Refresh();
        }
        if (keyboard.f9Key.wasPressedThisFrame) Refresh();
        if (!visible) return;
        if (keyboard.f10Key.wasPressedThisFrame)
        {
            includeInactive = !includeInactive;
            Refresh();
        }
        int lastPage = Math.Max(0, (rows.Length - 1) / PageSize);
        if (keyboard.pageDownKey.wasPressedThisFrame) page = Math.Min(page + 1, lastPage);
        if (keyboard.pageUpKey.wasPressedThisFrame) page = Math.Max(page - 1, 0);
        page = Math.Min(page, lastPage);
    }

    private void Refresh()
    {
        try
        {
            var snapshot = CaptureSnapshot(includeInactive);
            rows = snapshot.Npcs;
            page = 0;
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath)!);
            File.WriteAllText(OutputPath + ".tmp", JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(OutputPath + ".tmp", OutputPath, true);
            status = $"{rows.Length} NPCs | {snapshot.CapturedAt:HH:mm:ss} | skipped {snapshot.Skipped} | JSON saved";
            log($"{status}: {OutputPath}");
        }
        catch (Exception error)
        {
            status = "Refresh/export failed; see BepInEx/LogOutput.log. Previous snapshot may be stale.";
            log(error.ToString());
        }
    }

    private NpcSnapshot CaptureSnapshot(bool includeInactive)
    {
            var result = new List<NpcRow>();
            var camera = Camera.main;
            int skipped = 0;
            foreach (var obj in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Character>()))
            {
                var npc = obj.Cast<Character>();
                if (npc == null) continue;
                var go = npc.gameObject;
                var scene = go.scene;
                // Resources also returns prefab assets; only instantiated, loaded scene objects belong here.
                if (!scene.IsValid() || !scene.isLoaded) continue;
                if (!includeInactive && !go.activeInHierarchy) continue;
                try
                {
                    var position = npc.transform.position;
                    var communication = npc.Communication;
                    var head = communication == null ? null : communication.Head;
                    result.Add(new NpcRow(
                        npc.GetInstanceID(), go.name, scene.name, scene.handle,
                        HierarchyPath(npc.transform), npc.Type.ToString(),
                        go.activeInHierarchy, npc.enabled,
                        new Point(position.x, position.y, position.z),
                        camera == null ? null : Vector3.Distance(camera.transform.position, position),
                        npc.DialogueInteraction != null,
                        head == null ? null : HierarchyPath(head)));
                }
                catch (Exception error)
                {
                    skipped++;
                    log($"Could not inspect NPC {go.name}: {error.Message}");
                }
            }
            var capturedRows = result.OrderBy(row => row.DistanceFromCamera ?? float.MaxValue)
                .ThenBy(row => row.Scene).ThenBy(row => row.InstanceId).ToArray();
            var capturedAt = DateTimeOffset.Now;
            return new NpcSnapshot(capturedAt, SceneManager.GetActiveScene().name,
                "Nivalis.Character objects in all loaded scenes, including persistent objects; prefab assets excluded",
                includeInactive, skipped, capturedRows.Length, capturedRows);
    }

    private static string HierarchyPath(Transform transform)
    {
        var parts = new List<string>();
        for (var current = transform; current != null; current = current.parent)
            parts.Add($"{current.name}[{current.GetSiblingIndex()}]");
        parts.Reverse();
        return string.Join("/", parts);
    }

    public void OnGUI()
    {
        if (!visible) return;
        textStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = false };
        float width = Math.Min(Screen.width - 24, 1200);
        GUI.Box(new Rect(12, 12, width, Math.Min(Screen.height - 24, 125 + PageSize * 24)), "");
        GUI.Label(new Rect(24, 20, width - 24, 24), $"NPC Inspector (hotload) [{typeof(Inspector).Module.ModuleVersionId.ToString()[..8]}] | F8 close | F9 refresh | PgUp/PgDn | F10 inactive", textStyle);
        GUI.Label(new Rect(24, 46, width - 24, 24), status, textStyle);
        GUI.Label(new Rect(24, 72, width - 24, 24),
            $"Snapshot | all loaded scenes | inactive: {includeInactive} | page {page + 1}/{Math.Max(1, (rows.Length + PageSize - 1) / PageSize)}", textStyle);
        int start = page * PageSize;
        for (int i = start; i < Math.Min(rows.Length, start + PageSize); i++)
        {
            var row = rows[i];
            string distance = row.DistanceFromCamera is float d ? $"{d:0.0}m" : "?m";
            string line = $"{distance} | #{row.InstanceId} | {row.ObjectName} | {row.CharacterType} | {row.Scene}";
            if (!row.Active) line += " [inactive]";
            GUI.Label(new Rect(24, 104 + (i - start) * 24, width - 24, 24), line, textStyle);
        }
    }
}

public sealed record Point(float X, float Y, float Z);
public sealed record NpcRow(int InstanceId, string ObjectName, string Scene, int SceneHandle,
    string HierarchyPath, string CharacterType, bool Active, bool ComponentEnabled, Point Position,
    float? DistanceFromCamera, bool HasDialogueInteraction, string? HeadTransformPath);

public sealed record NpcSnapshot(DateTimeOffset CapturedAt, string ActiveScene, string Scope,
    bool IncludeInactive, int Skipped, int Count, NpcRow[] Npcs);
