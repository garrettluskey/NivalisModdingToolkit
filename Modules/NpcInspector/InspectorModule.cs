using System.Text.Json;
namespace NivalisModdingToolkit;

public sealed class InspectorModule : IFeatureModule
{
    private ModuleServices services = null!;
    private NpcOverlay overlay = null!;
    public void Configure(ModuleServices services) => this.services = services;
    public void Initialize(Action<string> log, string? state)
    {
        var saved = state == null ? new ViewState(false, false) : JsonSerializer.Deserialize<ViewState>(state)!;
        overlay = new NpcOverlay(log, saved.Visible, saved.IncludeInactive);
    }
    public string CaptureState() => JsonSerializer.Serialize(new ViewState(overlay.Visible, overlay.IncludeInactive));
    public void Update() { overlay.Update(); services.InspectorOpen = overlay.Visible; }
    public void OnGUI() => overlay.OnGUI();
    public void Dispose() { overlay?.Dispose(); services.InspectorOpen = false; }
    private sealed record ViewState(bool Visible, bool IncludeInactive);
}
