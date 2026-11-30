namespace NivalisModdingToolkit;

// Marks a module assembly for discovery: its unique id, its Settings → Modules label and the contract it was built for.
// Usage: [assembly: ToolkitModule("team.feature", "My Feature", ToolkitContract.Version, EnabledByDefault = false)]
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ToolkitModuleAttribute : Attribute
{
    // Declares the module; pass ToolkitContract.Version so the toolkit can refuse modules built for another contract.
    public ToolkitModuleAttribute(string id, string label, int contractVersion)
    {
        Id = id;
        Label = label;
        ContractVersion = contractVersion;
    }

    public string Id { get; }
    public string Label { get; }
    public int ContractVersion { get; }
    public bool EnabledByDefault { get; set; }
    // Update order among modules: lower runs earlier and is disposed later; ties are ordered by id.
    public int Order { get; set; }
}

// The version of the module contract (IFeatureModule, IReloadableModule, ModuleServices, IModuleSettings, IModuleOverlay) this host offers.
public static class ToolkitContract
{
    public const int Version = 1;
}
