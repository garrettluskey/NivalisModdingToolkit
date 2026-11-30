namespace NivalisModdingToolkit.Tests;

// How the reload gate keeps the current module on unreadable or refused files and reports each problem once.
[Collection("Reload")]
public sealed class ModuleReloadGateTests : IDisposable
{
    private readonly List<string> messages = new();
    private readonly ReloadController loader;
    private string? refusal;
    private readonly ModuleReloadGate gate;

    // Wires the gate to a real loader whose refusal check answers with the test's current refusal.
    public ModuleReloadGateTests()
    {
        loader = new ReloadController(messages.Add);
        gate = new ModuleReloadGate(loader.Reload, _ => refusal, messages.Add);
    }

    // The compiled fixture module bytes of the given version.
    private static byte[] Fixture(int version) => FixtureFiles.Bytes(version);

    // A refused file keeps the loaded module, is logged once however often it is offered, and is exposed as the problem.
    [Fact]
    public void RefusalKeepsTheCurrentModuleAndLogsOnce()
    {
        gate.Offer(() => Fixture(1), false);
        string? build = loader.BuildId;
        Assert.NotNull(build);
        Assert.Null(gate.Problem);
        refusal = "declares id 'x' instead of 'fixture.module'";
        gate.Offer(() => Fixture(2), false);
        gate.Offer(() => Fixture(2), false);
        Assert.Equal(build, loader.BuildId);
        Assert.Contains(refusal, gate.Problem);
        Assert.Single(messages, message => message.Contains("Changed module refused"));
        Assert.DoesNotContain("behavior:v2", messages);
    }

    // An unreadable file keeps the loaded module and is logged once; only IO and permission failures are caught.
    [Fact]
    public void ReadErrorKeepsTheCurrentModuleAndLogsOnce()
    {
        gate.Offer(() => Fixture(1), false);
        string? build = loader.BuildId;
        gate.Offer(() => throw new IOException("locked"), false);
        gate.Offer(() => throw new UnauthorizedAccessException("denied"), false);
        gate.Offer(() => throw new UnauthorizedAccessException("denied"), false);
        Assert.Equal(build, loader.BuildId);
        Assert.Equal(2, messages.Count(message => message.Contains("Cannot read module")));
        Assert.Contains("denied", gate.Problem);
        Assert.Throws<InvalidOperationException>(() => gate.Offer(() => throw new InvalidOperationException(), false));
    }

    // An acceptable file reloads and clears the reported problem, so the same problem is logged again if it returns.
    [Fact]
    public void SuccessReloadsAndClearsTheProblem()
    {
        gate.Offer(() => Fixture(1), false);
        refusal = "refused";
        gate.Offer(() => Fixture(2), false);
        Assert.NotNull(gate.Problem);
        refusal = null;
        gate.Offer(() => Fixture(2), false);
        Assert.Contains("behavior:v2", messages);
        Assert.Null(gate.Problem);
        refusal = "refused";
        gate.Offer(() => Fixture(1), false);
        Assert.Equal(2, messages.Count(message => message.Contains("Changed module refused")));
    }

    // Forcing passes through the gate: the same bytes offered again reload only when forced.
    [Fact]
    public void ForceReloadsUnchangedBytes()
    {
        gate.Offer(() => Fixture(1), false);
        gate.Offer(() => Fixture(1), false);
        Assert.Single(messages, message => message == "behavior:v1");
        gate.Offer(() => Fixture(1), true);
        Assert.Equal(2, messages.Count(message => message == "behavior:v1"));
        Assert.Contains("disposed", messages);
    }

    // Unloads the fixture module.
    public void Dispose() => loader.Dispose();
}
