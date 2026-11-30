namespace NivalisModdingToolkit;

// The player-controller operations no-clip needs, so the toggle logic stays free of Unity and IL2CPP.
public interface INoClipBody
{
    // Session-local identity of the current on-foot player controller; IntPtr.Zero when there is none.
    IntPtr Controller { get; }
    // Why flight cannot start right now (dialogue open, driving a boat); null when it can.
    string? Refusal { get; }
    // Whether the current controller is in the game's NoClip state.
    bool Flying { get; }
    // Switches the current controller between the game's NoClip and Normal states.
    void SetFlying(bool on);
    // Blocks game saves while flying; false when the save lock is unavailable.
    bool LockSaving();
    // Releases the save lock taken by LockSaving; safe to call when none is held.
    void UnlockSaving();
}

// Owns the no-clip toggle: starts and stops native flight and keeps saving blocked while this mod holds it.
public sealed class NoClipSession : IDisposable
{
    private readonly INoClipBody body;
    private readonly Action<string> log;
    private IntPtr owned;
    private bool resume;

    // Wires the session to a body; resume re-enters flight once after a hotreload that interrupted it.
    public NoClipSession(INoClipBody body, Action<string> log, bool resume = false)
    {
        this.body = body;
        this.log = log;
        this.resume = resume;
    }

    public bool Active => owned != IntPtr.Zero;
    public string Status { get; private set; } = "off";

    // Flips flight on or off for the current player.
    public void Toggle()
    {
        resume = false;
        if (Active) Stop("off");
        else Start();
    }

    // Ends flight the game ended (new controller, state reset) or a mid-flight dialogue/boat interrupted, then finishes a
    // pending resume; while no player character is loaded it just waits, saving still blocked.
    public void Update()
    {
        if (body.Controller == IntPtr.Zero) return;
        if (Active && (body.Controller != owned || !body.Flying)) { Release(); Status = "off (ended by the game)"; log("No-clip ended by the game."); }
        if (Active && body.Refusal is { } reason) Stop($"off ({reason})");
        if (!resume || Active) return;
        resume = false;
        Start();
    }

    // Returns to normal movement and unblocks saving; used by disable, reload and failure paths.
    public void Dispose() => Stop("off");

    // Enters native flight on the current controller, refusing rather than flying without the save lock.
    private void Start()
    {
        var controller = body.Controller;
        if (controller == IntPtr.Zero) { Refuse("no on-foot player"); return; }
        if (body.Refusal is { } reason) { Refuse(reason); return; }
        if (!body.LockSaving()) { Refuse("save lock unavailable"); return; }
        try { body.SetFlying(true); }
        catch { body.UnlockSaving(); throw; }
        owned = controller;
        Status = "on";
        log("No-clip on; saving is blocked until it is turned off.");
    }

    // Leaves flight only on the controller this session put into it, then releases the save lock.
    private void Stop(string status)
    {
        if (!Active) return;
        try { if (body.Controller == owned && body.Flying) body.SetFlying(false); }
        finally { Release(); Status = status; }
        log("No-clip off.");
    }

    // Forgets ownership and unblocks saving.
    private void Release()
    {
        owned = IntPtr.Zero;
        body.UnlockSaving();
    }

    // Records why flight did not start.
    private void Refuse(string reason)
    {
        Status = $"off ({reason})";
        log($"No-clip refused: {reason}.");
    }
}
