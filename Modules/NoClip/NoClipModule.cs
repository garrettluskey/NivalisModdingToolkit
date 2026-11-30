using UnityEngine;
using UnityEngine.InputSystem;
using NivalisModdingToolkit;

// The id is the saved-settings key in modules.json; do not rename it.
[assembly: ToolkitModule("noclip", "No-clip (F5)", ToolkitContract.Version)]

namespace NivalisModdingToolkit;

// Feature entry point: F5 toggles no-clip and a small label shows while it is on.
public sealed class NoClipModule : IFeatureModule
{
    private NoClipSession? session;
    private GUIStyle? style;
    private Action<string> log = _ => { };

    // No shared services are needed.
    public void Configure(ModuleServices services) { }

    // Prepares the session; a hotreload during flight resumes it on the first Update.
    public void Initialize(Action<string> log, string? state)
    {
        this.log = log;
        session = new NoClipSession(new NativeNoClipBody(), log, resume: state == "on");
        log("No-clip ready. F5 toggles it; E/Q move up/down while flying.");
    }

    // Carries flight across a hotreload of this feature.
    public string? CaptureState() => session?.Active == true ? "on" : null;

    // Reads the hotkey and tracks whether the game ended flight.
    public void Update() => Guarded(() =>
    {
        session!.Update();
        if (Keyboard.current?.f5Key.wasPressedThisFrame == true) session.Toggle();
    });

    // Shows a reminder while flying, since saving is blocked.
    public void OnGUI() => Guarded(() =>
    {
        if (session!.Active != true) return;
        style ??= new GUIStyle(GUI.skin.label) { fontSize = 16 };
        GUI.Label(new Rect(Screen.width / 2f - 220, 8, 440, 24), "NO-CLIP (F5 off) | E up, Q down | saving blocked", style);
    });

    // Lands the player back in normal movement and unblocks saving.
    public void Dispose()
    {
        session?.Dispose();
        session = null;
    }

    // Runs a callback; on failure lands the player before the host suspends this module, so saving is never left
    // blocked behind a suspended, label-less module. The original error is logged first and always rethrown.
    private void Guarded(Action callback)
    {
        if (session == null) return;
        try { callback(); }
        catch (Exception error)
        {
            log($"No-clip failed; landing the player: {error}");
            try { session.Dispose(); }
            catch (Exception cleanup) { log($"No-clip could not land the player: {cleanup}"); }
            throw;
        }
    }
}
