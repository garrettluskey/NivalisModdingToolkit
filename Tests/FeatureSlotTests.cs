using NivalisModdingToolkit;
using NivalisModdingToolkit.Tests;

// How a feature slot polls its module file, reports overlays and problems, and suspends a module whose overlay throws.
[Collection("Reload")]
public sealed class FeatureSlotTests : IDisposable
{
    private readonly List<string> messages = new();
    private readonly string? previousOverlay = Environment.GetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY");
    private readonly ModuleServices services = new(() => "{}", () => false);
    private float now;
    private bool reloadRequested;
    private string? refusal;
    private int offers;

    // Starts each case with a working overlay and no refusal.
    public FeatureSlotTests() => Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", null);

    // A slot for the compiled fixture of the given version, on this test's clock, F7 flag and refusal.
    private FeatureSlot Slot(int version) => new(FixtureFiles.Path(version), services,
        _ => { offers++; return refusal; }, messages.Add, () => now, () => reloadRequested);

    // A module without IModuleOverlay never reports an open overlay.
    [Fact]
    public void OverlayIsClosedForAModuleWithoutIModuleOverlay()
    {
        using var slot = Slot(1);
        slot.Tick(true);
        Assert.NotNull(slot.BuildId);
        Assert.False(slot.OverlayOpen);
    }

    // An OverlayOpen that throws suspends the module: its callbacks and capabilities stop and the fault is reported.
    [Fact]
    public void ThrowingOverlaySuspendsTheModule()
    {
        using var slot = Slot(2);
        slot.Tick(true);
        Assert.True(slot.OverlayOpen);
        Assert.Null(slot.Problem);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", "1");
        Assert.False(slot.OverlayOpen);
        Assert.Contains("Module suspended after a failure; rebuild or press F7 to retry", slot.Problem);
        Assert.Contains(messages, message => message.Contains("test overlay failure"));
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", null);
        Assert.False(slot.OverlayOpen);
        int count = messages.Count;
        slot.Tick(true);
        Assert.Equal(count, messages.Count);
    }

    // The file is offered at most once per second while enabled, unless a reload is requested.
    [Fact]
    public void PollingIsThrottledToOncePerSecondUnlessReloadRequested()
    {
        using var slot = Slot(1);
        slot.Tick(false);
        Assert.Equal(0, offers);
        slot.Tick(true);
        now = 0.5f;
        slot.Tick(true);
        Assert.Equal(1, offers);
        reloadRequested = true;
        slot.Tick(true);
        Assert.Equal(2, offers);
        reloadRequested = false;
        now = 1.4f;
        slot.Tick(true);
        Assert.Equal(2, offers);
        now = 1.5f;
        slot.Tick(true);
        Assert.Equal(3, offers);
    }

    // Switching a module off forgets both a refused file and a suspension.
    [Fact]
    public void DisableClearsProblem()
    {
        using var slot = Slot(2);
        refusal = "test refusal";
        slot.Tick(true);
        Assert.Contains("test refusal", slot.Problem);
        slot.Disable();
        Assert.Null(slot.Problem);
        refusal = null;
        slot.Tick(true);
        Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", "1");
        _ = slot.OverlayOpen;
        Assert.NotNull(slot.Problem);
        slot.Disable();
        Assert.Null(slot.Problem);
    }

    // Restores the overlay failure switch for other tests.
    public void Dispose() => Environment.SetEnvironmentVariable("NPC_TEST_FAIL_OVERLAY", previousOverlay);
}
