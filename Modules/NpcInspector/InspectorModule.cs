using System.Text.Json;
using NivalisModdingToolkit;

// Order = -2: updates first, so its panel visibility (read by other modules through ModuleServices.OverlayOpen) is
// current for the rest of the frame. The id is the saved-settings key in modules.json; do not rename it.
[assembly: ToolkitModule("inspector", "NPC Inspector", ToolkitContract.Version, EnabledByDefault = true, Order = -2)]

namespace NivalisModdingToolkit;

// The NPC Inspector feature: runs the NPC overlay and reports it as an open overlay while its panel is visible.
public sealed class InspectorModule : IFeatureModule, IModuleOverlay
{
    private NpcOverlay overlay = null!;

    // Uses no shared services; the runtime reads OverlayOpen instead.
    public void Configure(ModuleServices services) { }

    // Restores the panel's visibility and filter from the previous instance's state.
    public void Initialize(Action<string> log, string? state)
    {
        var saved = state == null ? new ViewState(false, false) : JsonSerializer.Deserialize<ViewState>(state)!;
        overlay = new NpcOverlay(log, saved.Visible, saved.IncludeInactive);
    }

    // Whether the inspector panel is visible.
    public bool OverlayOpen => overlay.Visible;

    // Saves the panel's visibility and filter for the next instance.
    public string CaptureState() => JsonSerializer.Serialize(new ViewState(overlay.Visible, overlay.IncludeInactive));

    // Forwards Update to the overlay.
    public void Update() => overlay.Update();

    // Forwards IMGUI drawing to the overlay.
    public void OnGUI() => overlay.OnGUI();

    // Releases the overlay, tolerating an Initialize that never created it.
    public void Dispose() => overlay?.Dispose();

    // The panel state carried across hot reloads.
    private sealed record ViewState(bool Visible, bool IncludeInactive);
}
