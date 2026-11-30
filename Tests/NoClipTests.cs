namespace NivalisModdingToolkit.Tests;

// Toggle, save-lock and ownership rules of the no-clip session, over a fake player controller.
public sealed class NoClipTests
{
    // Records what the session asked of the player controller.
    private sealed class FakeBody : INoClipBody
    {
        public IntPtr Controller { get; set; } = (IntPtr)1;
        public string? Refusal { get; set; }
        public bool Flying { get; set; }
        public bool SaveLocked { get; private set; }
        public bool LockAvailable { get; set; } = true;
        public int Switches { get; private set; }
        // Records the requested flight state and counts the switch.
        public void SetFlying(bool on) { Flying = on; Switches++; }
        // Takes the save lock only while it is available, reporting whether it was taken.
        public bool LockSaving() { if (LockAvailable) SaveLocked = true; return LockAvailable; }
        // Releases the save lock.
        public void UnlockSaving() => SaveLocked = false;
    }

    private readonly List<string> log = new();

    // Toggling on flies with saving locked; toggling again lands and releases the lock.
    [Fact]
    public void ToggleFliesWithSavingBlockedThenLands()
    {
        var body = new FakeBody();
        var session = new NoClipSession(body, log.Add);
        session.Toggle();
        Assert.True(session.Active && body.Flying && body.SaveLocked);
        session.Toggle();
        Assert.False(session.Active || body.Flying || body.SaveLocked);
    }

    // A start refused by game state, an unavailable save lock or a missing player changes nothing and reports why.
    [Theory]
    [InlineData("dialogue is open", true, false)]
    [InlineData(null, false, false)]
    [InlineData(null, true, true)]
    public void RefusedStartsTouchNothing(string? refusal, bool lockAvailable, bool noPlayer)
    {
        var body = new FakeBody { Refusal = refusal, LockAvailable = lockAvailable, Controller = noPlayer ? IntPtr.Zero : (IntPtr)1 };
        var session = new NoClipSession(body, log.Add);
        session.Toggle();
        Assert.False(session.Active || body.SaveLocked);
        Assert.Equal(0, body.Switches);
        Assert.StartsWith("off (", session.Status);
    }

    // When the game itself ends flight, the next Update deactivates the session and releases the save lock.
    [Fact]
    public void GameEndingFlightReleasesTheSaveLock()
    {
        var body = new FakeBody();
        var session = new NoClipSession(body, log.Add);
        session.Toggle();
        body.Flying = false;
        session.Update();
        Assert.False(session.Active || body.SaveLocked);
    }

    // Boarding a boat or opening a dialogue while flying lands the player and unblocks saving.
    [Fact]
    public void InteractingMidFlightLands()
    {
        var body = new FakeBody();
        var session = new NoClipSession(body, log.Add);
        session.Toggle();
        body.Refusal = "driving a boat";
        session.Update();
        Assert.False(session.Active || body.Flying || body.SaveLocked);
        Assert.Equal("off (driving a boat)", session.Status);
    }

    // A moment without a player character neither ends flight nor unblocks saving; flight continues afterwards.
    [Fact]
    public void APlayerlessGapKeepsFlightAndTheSaveLock()
    {
        var body = new FakeBody();
        var session = new NoClipSession(body, log.Add);
        session.Toggle();
        body.Controller = IntPtr.Zero;
        body.Flying = false;
        session.Update();
        Assert.True(session.Active && body.SaveLocked);
        body.Controller = (IntPtr)1;
        body.Flying = true;
        session.Update();
        Assert.True(session.Active && body.SaveLocked);
    }

    // Disposing after a gameplay reload releases the lock without switching the new, never-flown controller.
    [Fact]
    public void ANewControllerIsNeverSwitchedOnDispose()
    {
        var body = new FakeBody();
        var session = new NoClipSession(body, log.Add);
        session.Toggle();
        body.Controller = (IntPtr)2; // new gameplay load: the flying controller is gone
        session.Dispose();
        Assert.Equal(1, body.Switches);
        Assert.False(body.SaveLocked);
    }

    // Disposing lands the player; a resumed session flies again once and stays off after the user toggles it off.
    [Fact]
    public void DisposeLandsAndResumeRestartsOnce()
    {
        var body = new FakeBody();
        var first = new NoClipSession(body, log.Add);
        first.Toggle();
        first.Dispose();
        Assert.False(body.Flying || body.SaveLocked);
        var second = new NoClipSession(body, log.Add, resume: true);
        second.Update();
        Assert.True(second.Active && body.Flying && body.SaveLocked);
        second.Toggle();
        second.Update();
        Assert.False(second.Active);
    }

    // A resume refused on its first Update is dropped rather than retried once the refusal clears.
    [Fact]
    public void ARefusedResumeIsNotRetried()
    {
        var body = new FakeBody { Refusal = "dialogue is open" };
        var session = new NoClipSession(body, log.Add, resume: true);
        session.Update();
        body.Refusal = null;
        session.Update();
        Assert.False(session.Active);
    }
}
