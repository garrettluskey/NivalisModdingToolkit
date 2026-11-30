using BepInEx;
using System.Text.Json;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NivalisModdingToolkit;

internal sealed class NpcOverlay : IDisposable
{
    private readonly Action<string> log;
    private bool refreshPending;
    private NpcRow[] rows = Array.Empty<NpcRow>();
    private bool visible;
    private bool includeInactive;
    private int page;
    private string status = "No snapshot yet";
    private GUIStyle? textStyle;
    private static readonly string OutputPath = Path.Combine(ToolkitPaths.Data, "npcs.json");
    private int PageSize => Math.Max(1, (Screen.height - 150) / 24);

    public bool Visible => visible;
    public bool IncludeInactive => includeInactive;

    public NpcOverlay(Action<string> log, bool visible, bool includeInactive)
    {
        this.log = log;
        this.visible = visible;
        this.includeInactive = includeInactive;
        refreshPending = visible;
    }

    public void Close()
    {
        visible = false;
        refreshPending = false;
        rows = Array.Empty<NpcRow>();
        textStyle = null;
    }

    public void Dispose() => Close();

    public void Update()
    {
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
            var snapshot = NpcReader.Capture(includeInactive, log);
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

    public void OnGUI()
    {
        if (!visible) return;
        textStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = false };
        float width = Math.Min(Screen.width - 24, 1200);
        GUI.Box(new Rect(12, 12, width, Math.Min(Screen.height - 24, 125 + PageSize * 24)), "");
        GUI.Label(new Rect(24, 20, width - 24, 24), $"NPC Inspector (hotload) [{typeof(NpcOverlay).Module.ModuleVersionId.ToString()[..8]}] | F8 close | F9 refresh | PgUp/PgDn | F10 inactive", textStyle);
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

