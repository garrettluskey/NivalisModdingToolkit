namespace NivalisModdingToolkit;

// A reloadable feature module that the runtime hands shared services before it initializes.
public interface IFeatureModule : IReloadableModule
{
    // Receives the shared services before Initialize.
    // Shared managed services only; implementations must release their references on disposal.
    void Configure(ModuleServices services);
}

// Managed state the runtime shares with every feature module (inspector visibility, health report source).
public sealed class ModuleServices
{
    public bool InspectorOpen { get; set; }
    public Func<string> HealthJson { get; set; } = () => "{}";
}
