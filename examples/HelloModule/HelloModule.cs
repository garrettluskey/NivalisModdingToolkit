using NivalisModdingToolkit;
using UnityEngine;

// Declares this assembly as a toolkit module: a unique id (prefix it with your team), its Settings → Modules label,
// the contract it was built for, and whether it starts switched on.
[assembly: ToolkitModule("example.hello", "Hello Module (example)", ToolkitContract.Version, EnabledByDefault = false)]

namespace HelloModule;

// Minimal toolkit module: shows a corner label and counts hot reloads, carrying the count across each reload.
public sealed class HelloModule : IFeatureModule
{
    private int reloads;
    private GUIStyle? style;

    // Receives the toolkit's shared services; this module needs none.
    public void Configure(ModuleServices services) { }

    // Restores state captured by the previous instance; only prepare managed state here (no game objects or events).
    public void Initialize(Action<string> log, string? state)
    {
        reloads = state == null ? 0 : int.Parse(state) + 1;
        log($"Hello module ready (hot reload #{reloads}).");
    }

    // Hands state to the next instance when this module's file changes and it is hot-reloaded.
    public string? CaptureState() => reloads.ToString();

    // Runs every frame while the module is switched on; create live resources here, after the old instance is gone.
    public void Update() { }

    // Draws IMGUI overlays while the module is switched on.
    public void OnGUI()
    {
        style ??= new GUIStyle(GUI.skin.label) { fontSize = 16 };
        GUI.Label(new Rect(12, Screen.height - 32, 520, 24), $"Hello from a toolkit module (hot reload #{reloads})", style);
    }

    // Releases everything this module created; called on switch-off, hot reload, F7, or after Initialize throws.
    public void Dispose() { }
}
