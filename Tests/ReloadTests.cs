using NivalisModdingToolkit;
using NivalisModdingToolkit.Tests;
using System.Runtime.CompilerServices;

// Fault injection uses process-wide environment variables; keep loader cases isolated.
[CollectionDefinition("Reload", DisableParallelization = true)]
public sealed class ReloadCollection { }

[Collection("Reload")]
public sealed class ReloadTests : IDisposable
{
    private readonly List<string> messages = new();
    private readonly ReloadController loader;
    private readonly string? previousInit = Environment.GetEnvironmentVariable("NPC_TEST_FAIL_INIT");
    private readonly string? previousUpdate = Environment.GetEnvironmentVariable("NPC_TEST_FAIL_UPDATE");
    private readonly string? previousOverlay = Environment.GetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY");
    private const string Suspended = "Module suspended after a failure; rebuild or press F7 to retry";
    private static byte[] Fixture(int version) => FixtureFiles.Bytes(version);

    public ReloadTests()
    {
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", null);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", null);
        loader = new ReloadController(messages.Add);
    }

    [Fact]
    public void InitialModuleRunsAndUnchangedBytesDoNotReload()
    {
        loader.Reload(Fixture(1));
        loader.Update();
        Assert.Contains("tick:1", messages);
        loader.Reload(Fixture(1));
        Assert.DoesNotContain("disposed", messages);
    }

    [Fact]
    public void ReplacementTransfersStateRunsNewCodeAndReleasesOldContext()
    {
        loader.Reload(Fixture(1));
        loader.Update();
        Replace(loader, Fixture(2));
        loader.Update();
        Assert.Contains("disposed", messages);
        Assert.Contains("tick:2", messages);
        Assert.Contains("behavior:v1", messages);
        Assert.Contains("behavior:v2", messages);
        var retired = Assert.IsType<WeakReference>(loader.RetiredContext);
        for (int i = 0; i < 10 && retired.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.False(retired.IsAlive, "The retired module context should be collectible.");
    }

    [Fact]
    public void InvalidDllRetainsWorkingModuleWithoutRepeatedRetries()
    {
        loader.Reload(Fixture(1));
        loader.Reload(new byte[] { 0, 1, 2 });
        loader.Update();
        Assert.Contains("tick:1", messages);
        int count = messages.Count;
        loader.Reload(new byte[] { 0, 1, 2 });
        Assert.Equal(count, messages.Count);
    }

    [Fact]
    public void FailedInitializationRetainsWorkingModule()
    {
        loader.Reload(Fixture(1));
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", "1");
        loader.Reload(Fixture(2), true);
        loader.Update();
        Assert.Contains("tick:1", messages);
        Assert.Contains(messages, message => message.Contains("previous module retained"));
        Assert.Contains("previous module retained", loader.Fault);
    }

    // A failing callback suspends the module until a forced reload, which starts it without the suspended state.
    [Fact]
    public void CallbackFailureSuspendsUntilForcedReload()
    {
        loader.Reload(Fixture(1));
        loader.Update();
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", "1");
        loader.Update();
        Assert.Contains(messages, message => message.Contains(Suspended));
        Assert.Contains(Suspended, loader.Fault);
        int count = messages.Count;
        loader.Update();
        loader.OnGUI();
        Assert.Equal(count, messages.Count);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
        messages.Clear();
        loader.Reload(Fixture(1), true);
        loader.Update();
        loader.OnGUI();
        Assert.Contains("tick:1", messages);
        Assert.Contains("gui:1", messages);
        Assert.Null(loader.Fault);
    }

    // A rebuild (a different file, not forced) replaces a suspended module and starts fresh instead of reading its state.
    [Fact]
    public void RebuildReplacesASuspendedModule()
    {
        loader.Reload(Fixture(1));
        loader.Update();
        loader.Update();
        string? suspendedBuild = loader.BuildId;
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", "1");
        loader.Update();
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
        messages.Clear();
        loader.Reload(Fixture(2));
        loader.Update();
        Assert.NotEqual(suspendedBuild, loader.BuildId);
        Assert.Null(loader.Fault);
        Assert.Contains("behavior:v2", messages);
        Assert.Contains("tick:1", messages);
    }

    // A rejected rebuild of a suspended module keeps the suspension visible in the fault.
    [Fact]
    public void RejectedRebuildOfASuspendedModuleReportsTheSuspension()
    {
        loader.Reload(Fixture(1));
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", "1");
        loader.Update();
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", "1");
        loader.Reload(Fixture(2));
        Assert.Contains("previous module retained", loader.Fault);
        Assert.EndsWith("; retained module is suspended", loader.Fault);
    }

    // Optional interfaces are exposed only while a module is loaded and not suspended.
    [Fact]
    public void CapabilityIsWithheldWhileSuspended()
    {
        Assert.Null(loader.Capability<IFeatureModule>());
        loader.Reload(Fixture(1));
        Assert.NotNull(loader.Capability<IFeatureModule>());
        Assert.Null(loader.Capability<IModuleOverlay>());
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", "1");
        loader.Update();
        Assert.Null(loader.Capability<IFeatureModule>());
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
        loader.Reload(Fixture(2), true);
        Assert.NotNull(loader.Capability<IFeatureModule>());
        Assert.NotNull(loader.Capability<IModuleOverlay>());
    }

    // A query answers the fallback when nothing is loaded or the module lacks the capability, and otherwise reads it.
    [Fact]
    public void QueryReadsTheCapabilityOrAnswersTheFallback()
    {
        Assert.Equal(-1, loader.Query<IFeatureModule, int>(_ => 5, -1));
        loader.Reload(Fixture(1));
        Assert.Equal(5, loader.Query<IFeatureModule, int>(_ => 5, -1));
        Assert.False(loader.Query<IModuleOverlay, bool>(overlay => overlay.OverlayOpen, false));
        loader.Reload(Fixture(2));
        Assert.True(loader.Query<IModuleOverlay, bool>(overlay => overlay.OverlayOpen, false));
        Assert.Null(loader.Fault);
    }

    // A query that throws suspends the module once, like a callback failure: callbacks stop and later queries answer the
    // fallback.
    [Fact]
    public void ThrowingQuerySuspendsTheModuleAndRecordsTheFault()
    {
        loader.Reload(Fixture(2));
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", "1");
        Assert.False(loader.Query<IModuleOverlay, bool>(overlay => overlay.OverlayOpen, false));
        Assert.False(loader.Query<IModuleOverlay, bool>(overlay => overlay.OverlayOpen, false));
        Assert.Single(messages, message => message.Contains(Suspended));
        Assert.Contains("test overlay failure", loader.Fault);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", null);
        Assert.False(loader.Query<IModuleOverlay, bool>(overlay => overlay.OverlayOpen, false));
        loader.Update();
        Assert.DoesNotContain("tick:1", messages);
        loader.Dispose();
        Assert.Null(loader.Fault);
    }

    [Fact]
    public void ShutdownStopsCallbacks()
    {
        loader.Reload(Fixture(1));
        loader.Dispose();
        Assert.Contains("disposed", messages);
        int count = messages.Count;
        loader.Update();
        loader.OnGUI();
        Assert.Equal(count, messages.Count);
    }

    [Fact]
    public void ReloadingOneModuleLeavesOtherModulesAndTheirStateAlone()
    {
        var otherMessages = new List<string>();
        using var other = new ReloadController(otherMessages.Add);
        loader.Reload(Fixture(1));
        other.Reload(Fixture(1));
        other.Update();
        var otherBuild = other.BuildId;
        loader.Reload(Fixture(2));
        other.Update();
        Assert.Equal(otherBuild, other.BuildId);
        Assert.Null(other.RetiredContext);
        Assert.DoesNotContain("disposed", otherMessages);
        Assert.Contains("tick:2", otherMessages);
        loader.Reload(new byte[] { 0 });
        other.Update();
        Assert.Contains("tick:3", otherMessages);
    }

    [Fact]
    public void DisabledModuleCanLoadSameBytesAgain()
    {
        loader.Reload(Fixture(1));
        loader.Update();
        loader.Dispose();
        Assert.Null(loader.BuildId);
        messages.Clear();
        loader.Reload(Fixture(1));
        loader.Update();
        Assert.Contains("behavior:v1", messages);
        Assert.Contains("tick:1", messages);
    }

    [Fact]
    public void SharedServicesAreConfiguredBeforeInitialization()
    {
        bool overlayOpen = true;
        var services = new ModuleServices(() => "{}", () => overlayOpen);
        using var configured = new ReloadController(messages.Add, module => ((IFeatureModule)module).Configure(services));
        configured.Reload(Fixture(1));
        Assert.Contains("configured:True", messages);
        overlayOpen = false;
        configured.Reload(Fixture(2));
        Assert.Contains("configured:False", messages);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Replace(ReloadController loader, byte[] bytes) => loader.Reload(bytes, true);

    public void Dispose()
    {
        loader.Dispose();
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", previousInit);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", previousUpdate);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", previousOverlay);
    }
}
