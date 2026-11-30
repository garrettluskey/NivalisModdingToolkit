using System.Text.Json;
namespace NivalisModdingToolkit;

// Composes the documented /health JSON document from plain values, so its shape is testable without Unity.
internal static class HealthReport
{
    // Version of the /health HTTP document format (bump it when keys disappear or change meaning).
    // Not ToolkitContract.Version, which versions the module contract and is reported separately as ContractVersion.
    public const int ApiVersion = 1;

    // Serializes the runtime identity, scene, overlay state, each module's switch, build and reload problem, and the
    // refused module files.
    public static string Json(string version, string buildId, string activeScene, bool overlayOpen,
        IReadOnlyCollection<ModuleHealth> modules, IReadOnlyCollection<string> skipped) => JsonSerializer.Serialize(new
    {
        Status = "ok",
        ApiVersion,
        Version = version,
        BuildId = buildId,
        ActiveScene = activeScene,
        // Any module's overlay; the key keeps the name InspectorOpen for ApiVersion 1 compatibility.
        InspectorOpen = overlayOpen,
        Modules = modules.ToDictionary(module => module.Id, module => module.On),
        ModuleBuilds = modules.ToDictionary(module => module.Id, module => module.BuildId),
        SkippedModules = skipped,
        ModuleProblems = modules.Where(module => module.Problem != null).ToDictionary(module => module.Id, module => module.Problem),
        ContractVersion = ToolkitContract.Version,
    });
}

// One installed module as /health reports it: its id, switch, loaded build (null while unloaded) and the reason its latest
// file is not loaded (null when there is none).
internal sealed record ModuleHealth(string Id, bool On, string? BuildId, string? Problem);
