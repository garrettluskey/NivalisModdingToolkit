namespace NivalisModdingToolkit;

// One accepted feature module: its file and the declaration it was accepted with.
internal sealed record ModuleInfo(string Path, ToolkitModuleMetadata Declaration)
{
    public string Id => Declaration.Id;
    public string Label => Declaration.Label;
    public bool EnabledByDefault => Declaration.EnabledByDefault;
    public int Order => Declaration.Order;

    // This module's effective switch (its default until the player changes it).
    public bool IsOn(ModuleSwitches switches) => switches.IsOn(Id, EnabledByDefault);

    // The given switches with this module switched on or off.
    public ModuleSwitches With(ModuleSwitches switches, bool on) => switches.With(Id, on);

    // True when any module's effective switch differs between the two sets of switches; an explicit entry equal to the
    // module's default is not a change.
    public static bool AnyChanged(IEnumerable<ModuleInfo> modules, ModuleSwitches draft, ModuleSwitches applied) =>
        modules.Any(module => module.IsOn(draft) != module.IsOn(applied));
}
