using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
namespace NivalisModdingToolkit;

// The hotloaded runtime the permanent host loads: owns the Modules tab and one reload slot per discovered module.
public sealed class ToolkitCoordinator : IReloadableModule
{
    private ModuleSwitches switches = new();
    private ModulesMenu? menu;
    private InstalledModule[] installed = Array.Empty<InstalledModule>();
    private string[] skipped = Array.Empty<string>();
    private bool disposed;
    private bool overlayOpen;
    private Action<string> log = null!;
    private static string SettingsPath => ToolkitPaths.Config(ModuleSwitches.FileName);

    // Discovers module files (the toolkit's own and other mods' under BepInEx/plugins; ones added later appear after F7)
    // and prepares the settings tab for them.
    public void Initialize(Action<string> log, string? state)
    {
        this.log = log;
        switches = ModuleSwitches.Load(SettingsPath, log);
        string version = typeof(ToolkitCoordinator).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev";
        var services = new ModuleServices(() => disposed ? "{}" : HealthJson(version), () => overlayOpen);
        (installed, skipped) = InstallModules(services);
        menu = new ModulesMenu(installed.Select(entry => entry.Module).ToArray(), () => switches, ApplySwitches, log, SettingsFor);
        log($"Toolkit runtime {version} (module contract {ToolkitContract.Version}): modules {string.Join(", ", installed.Select(entry => entry.Module.Id))}.");
    }

    // Scans for module files and returns a reload slot for each accepted module plus the refusals, logging each refusal.
    private (InstalledModule[] Installed, string[] Skipped) InstallModules(ModuleServices services)
    {
        var candidates = ModuleDiscovery.Scan(ToolkitPaths.Modules, ToolkitPaths.Plugins, ToolkitPaths.RuntimeFileName)
            .Select(ModuleMetadataReader.Inspect);
        var (modules, refused) = ModuleCatalog.Select(candidates);
        foreach (var reason in refused) log($"Module skipped: {reason}");
        return (modules.Select(module => Install(module, services)).ToArray(), refused);
    }

    // Creates the reload slot for one accepted module, polled on Unity's clock with F7 forcing a reload; a rebuilt file
    // reloads only while it still matches the declaration.
    private InstalledModule Install(ModuleInfo module, ModuleServices services)
    {
        var slot = new FeatureSlot(module.Path, services,
            reloadRefusal: bytes => ModuleCatalog.ReloadRefusal(module, ModuleMetadataReader.Inspect(module.Path, bytes)),
            log: log,
            now: () => Time.realtimeSinceStartup,
            reloadRequested: () => Keyboard.current?.f7Key.wasPressedThisFrame == true);
        return new InstalledModule(module, slot);
    }

    // The /health document from this runtime's identity, the active scene and each installed module's state.
    private string HealthJson(string version) => HealthReport.Json(
        version,
        typeof(ToolkitCoordinator).Module.ModuleVersionId.ToString(),
        SceneManager.GetActiveScene().name,
        overlayOpen,
        installed.Select(entry => new ModuleHealth(entry.Module.Id, entry.Module.IsOn(switches), entry.Slot.BuildId, entry.Slot.Problem)).ToArray(),
        skipped);

    // Whether any loaded module's overlay panel is open; Update caches it so modules (ModuleServices.OverlayOpen) and
    // /health read a value instead of calling into other modules.
    private bool AnyOverlayOpen() => installed.Any(entry => entry.Slot.OverlayOpen);

    // The settings provider of a loaded module, or null when it is not loaded or has no settings.
    private IModuleSettings? SettingsFor(string id) => installed.FirstOrDefault(entry => entry.Module.Id == id)?.Slot.Settings;

    // The runtime keeps no state across its own reload; each feature carries its own.
    public string? CaptureState() => null;

    // Saves the switches and unloads features that were turned off.
    private void ApplySwitches(ModuleSwitches updated)
    {
        updated.Save(SettingsPath);
        switches = updated;
        foreach (var (module, slot) in installed)
            if (!module.IsOn(switches)) slot.Disable();
        log("Modules applied: " + string.Join(", ", installed.Select(entry => $"{entry.Module.Id}={entry.Module.IsOn(switches)}")) + ".");
    }

    // Runs the menu, then each enabled module in catalog order, refreshing the overlay flag after each so later modules
    // see this frame's state of earlier ones.
    public void Update()
    {
        menu?.Update();
        foreach (var (module, slot) in installed)
        {
            slot.Tick(module.IsOn(switches));
            overlayOpen = AnyOverlayOpen();
        }
    }

    // Lets features draw their IMGUI overlays.
    public void OnGUI()
    {
        foreach (var (_, slot) in installed) slot.OnGUI();
    }

    // Disposes the modules in reverse Update order (later modules may depend on earlier ones), then the menu; the runtime
    // counts as disposed (HealthJson returns "{}") even when a cleanup throws.
    public void Dispose()
    {
        var disposables = new List<IDisposable?>();
        for (int i = installed.Length - 1; i >= 0; i--) disposables.Add(installed[i].Slot);
        disposables.Add(menu);
        disposed = true;
        installed = Array.Empty<InstalledModule>();
        menu = null;
        ModuleCleanup.Dispose(disposables.ToArray());
    }

    // One accepted module and the reload slot that runs it.
    private sealed record InstalledModule(ModuleInfo Module, FeatureSlot Slot);
}
