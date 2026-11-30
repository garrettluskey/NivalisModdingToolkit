using NivalisModdingToolkit;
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
    private static byte[] Fixture(int version) => File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", $"v{version}", "Fixture.dll"));

    public ReloadTests()
    {
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", null);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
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
    }

    [Fact]
    public void CallbackFailureSuspendsUntilForcedReload()
    {
        loader.Reload(Fixture(1));
        loader.Update();
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", "1");
        loader.Update();
        Assert.Contains(messages, message => message.Contains("suspended after callback failure"));
        int count = messages.Count;
        loader.Update();
        loader.OnGUI();
        Assert.Equal(count, messages.Count);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
        loader.Reload(Fixture(1), true);
        loader.Update();
        loader.OnGUI();
        Assert.Contains("tick:2", messages);
        Assert.Contains("gui:2", messages);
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
        var services = new ModuleServices { InspectorOpen = true };
        using var configured = new ReloadController(messages.Add, module => ((IFeatureModule)module).Configure(services));
        configured.Reload(Fixture(1));
        Assert.Contains("configured:True", messages);
        services.InspectorOpen = false;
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
    }
}
