using NivalisModdingToolkit;

#if V2
// v2 omits the named arguments, so reading it covers their defaults (EnabledByDefault false, Order 0).
[assembly: ToolkitModule("fixture.module", "Fixture Module", ToolkitContract.Version)]
#elif V3
// v3 applies its own look-alike ToolkitModuleAttribute (below), which must not count as a declaration.
#pragma warning disable CS0436 // the local look-alike deliberately shadows the host's attribute
[assembly: ToolkitModule("fixture.module", "Fixture Module", ToolkitContract.Version)]
#pragma warning restore CS0436
#else
[assembly: ToolkitModule("fixture.module", "Fixture Module", ToolkitContract.Version, EnabledByDefault = true, Order = 7)]
#endif

namespace NivalisModdingToolkit;

// Reload test module that logs its lifecycle and fails on demand through NPC_TEST_FAIL_* environment variables; only v2
// shows an (always open) overlay.
#if V2
public sealed class FixtureModule : IFeatureModule, IModuleOverlay
#else
public sealed class FixtureModule : IFeatureModule
#endif
{
    private ModuleServices? services;
    private Action<string> log = null!;
    private int count;

    // Keeps the shared services so Initialize can report them.
    public void Configure(ModuleServices services) => this.services = services;

    // Logs the services and build version, then restores the tick count (throws when NPC_TEST_FAIL_INIT=1).
    public void Initialize(Action<string> logger, string? state)
    {
        log = logger;
        if (services != null) log($"configured:{services.OverlayOpen}");
#if V2
        log("behavior:v2");
#else
        log("behavior:v1");
#endif
        if (Environment.GetEnvironmentVariable("NPC_TEST_FAIL_INIT") == "1") throw new Exception("test initialization failure");
        count = int.Parse(state ?? "0");
    }

#if V2
    // Always open, except that it throws when NPC_TEST_FAIL_OVERLAY=1.
    public bool OverlayOpen => Environment.GetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY") == "1"
        ? throw new Exception("test overlay failure")
        : true;
#endif

    // Hands the tick count to the next build.
    public string CaptureState() => count.ToString();

    // Logs the next tick (throws when NPC_TEST_FAIL_UPDATE=1).
    public void Update()
    {
        if (Environment.GetEnvironmentVariable("NPC_TEST_FAIL_UPDATE") == "1") throw new Exception("test callback failure");
        log($"tick:{++count}");
    }

    // Logs the current tick count.
    public void OnGUI() => log($"gui:{count}");

    // Logs its disposal.
    public void Dispose() => log("disposed");
}

#if V3
// A look-alike of the host's attribute, defined (with a MethodDefinition constructor) in this assembly; the metadata reader
// must ignore it.
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ToolkitModuleAttribute : Attribute
{
    // Takes the same arguments as the host's attribute and ignores them.
    public ToolkitModuleAttribute(string id, string label, int contractVersion) { }
}
#endif
