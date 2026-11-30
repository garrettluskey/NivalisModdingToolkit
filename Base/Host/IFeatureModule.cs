namespace NivalisModdingToolkit;

// A reloadable feature module that the runtime hands shared services before it initializes.
public interface IFeatureModule : IReloadableModule
{
    // Receives the shared services before Initialize.
    // Shared managed services only; implementations must release their references on disposal.
    void Configure(ModuleServices services);
}

// Read-only state the runtime shares with every feature module (open overlays, health report source).
public sealed class ModuleServices
{
    private readonly Func<bool> overlayOpen;

    // Takes the runtime's /health document source and the query for whether any module's overlay is open.
    public ModuleServices(Func<string> healthJson, Func<bool> overlayOpen)
    {
        HealthJson = healthJson;
        this.overlayOpen = overlayOpen;
    }

    // Whether any module's overlay (an IModuleOverlay panel such as the NPC Inspector) is open; pause input while true.
    public bool OverlayOpen => overlayOpen();

    // The runtime's /health document as JSON ("{}" once the runtime is disposed).
    public Func<string> HealthJson { get; }
}
