using System.Reflection;
using System.Text.Json;
using UnityEngine.SceneManagement;
namespace NivalisModdingToolkit;

// The hotloaded runtime the permanent host loads: owns the Modules tab and one reload slot per installed feature.
public sealed class ToolkitCoordinator : IReloadableModule
{
    private FeatureSettings features = new();
    private ModulesMenu? menu;
    private readonly List<(FeatureDescriptor Feature, FeatureSlot Slot)> installed = new();
    private readonly ModuleServices services = new();
    private Action<string> log = null!;
    private static string SettingsPath => ToolkitPaths.Config(FeatureSettings.FileName);

    // Finds the installed feature modules (features added later appear after F7) and prepares the settings tab for them.
    public void Initialize(Action<string> log, string? state)
    {
        this.log = log;
        features = FeatureSettings.Load(SettingsPath, log);
        foreach (var feature in FeatureCatalog.Installed(file => File.Exists(Path.Combine(ToolkitPaths.Modules, file))))
            installed.Add((feature, new FeatureSlot(feature.FileName, services, log)));
        string version = typeof(ToolkitCoordinator).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev";
        services.HealthJson = () => JsonSerializer.Serialize(new {
            Status = "ok", ApiVersion = 1, Version = version, BuildId = typeof(ToolkitCoordinator).Module.ModuleVersionId.ToString(),
            ActiveScene = SceneManager.GetActiveScene().name, InspectorOpen = services.InspectorOpen,
            Modules = installed.ToDictionary(entry => entry.Feature.Id, entry => entry.Feature.IsOn(features)),
            ModuleBuilds = installed.ToDictionary(entry => entry.Feature.Id, entry => entry.Slot.BuildId),
            Capabilities = new[] { "npcs", "quests", "dialogue", "dialogue-current", "items", "recipes", "screenshot", "ui", "ui-actions" }
        });
        menu = new ModulesMenu(installed.Select(entry => entry.Feature).ToArray(), () => features, ApplyFeatures, log,
            id => installed.FirstOrDefault(entry => entry.Feature.Id == id).Slot?.Settings);
        log($"Toolkit runtime {version}: installed features {string.Join(", ", installed.Select(entry => entry.Feature.Id))}.");
    }

    // The runtime keeps no state across its own reload; each feature carries its own.
    public string? CaptureState() => null;

    // Saves the switches and unloads features that were turned off.
    private void ApplyFeatures(FeatureSettings updated)
    {
        updated.Save(SettingsPath);
        features = updated;
        foreach (var (feature, slot) in installed)
            if (!feature.IsOn(features)) slot.Disable();
        log("Modules applied: " + string.Join(", ", installed.Select(entry => $"{entry.Feature.Id}={entry.Feature.IsOn(features)}")) + ".");
    }

    // Runs the menu, then each enabled feature in catalog order.
    public void Update()
    {
        menu?.Update();
        foreach (var (feature, slot) in installed) slot.Tick(feature.IsOn(features));
    }

    // Lets features draw their IMGUI overlays.
    public void OnGUI()
    {
        foreach (var (_, slot) in installed) slot.OnGUI();
    }

    // Disposes features (the scene editor first, so its edits roll back) and the menu.
    public void Dispose()
    {
        var slots = installed.Select(entry => entry.Slot).OrderBy(slot => slot.FileName.StartsWith("SceneObjectEditor") ? 0 : 1);
        ModuleCleanup.Dispose(slots.Cast<IDisposable?>().Append(menu).ToArray());
        installed.Clear();
        menu = null;
        services.HealthJson = () => "{}";
    }
}
