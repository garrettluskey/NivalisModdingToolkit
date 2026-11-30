using Il2CppInterop.Runtime;
using Nivalis;
using Nivalis.Dialogue;
using Nivalis.GhostSystem.Ai;
using UnityEngine;
using Character = Nivalis.Character;

namespace NivalisModdingToolkit;

// Holds the NPC in a mod conversation with the game's own dialogue AI action (stop, face the player, talk) and releases it.
// In memory only; saving stays prevented until the AI has left that action again (Quests/PHASE0.md G7 for the evidence).
internal sealed class NativeSpeakerHold : ISpeakerHold
{
    // A release whose NPC has not left the dialogue action after this long stops blocking saves (the slot is already clear).
    private const float SettleTimeout = 10f;
    private enum Phase { Idle, Waiting, Holding, Releasing }
    private readonly Action<string> log;
    private readonly PendingDialogueSlot? slot;
    private Phase phase;
    private Character? npc, wanted;
    private AgentGhost? ghost;
    private AgentGhostSimulator? simulator;
    private Il2CppSystem.Object? marker; // il2cpp string identifying this mod's pending dialogue; also the save-lock owner
    private OverrideableBool.OverrideLock? saveLock;
    private string? line, note;
    private float releasedAt, nextReenter;
    private int engagements;

    // log receives hold/release diagnostics; the slot layout is resolved once.
    public NativeSpeakerHold(Action<string> log)
    {
        this.log = log;
        slot = PendingDialogueSlot.Create(log);
    }

    // Accepts a crowd character and engages now, or as soon as its AI is free (a previous dialogue action still settling).
    public bool Hold(object? speaker)
    {
        if (speaker is not Character character) return Refuse("speaker is not a character");
        if (slot == null) return Refuse("dialogue slot layout not recognised");
        if (phase == Phase.Releasing && !Same(character)) Settle();
        wanted = character;
        if (phase != Phase.Releasing) phase = Phase.Waiting;
        Guarded(TryEngage);
        return phase == Phase.Holding || wanted != null;
    }

    // Queues the talk animation for a shown line; it plays once the NPC is in conversation with the player.
    public void Speak(string text)
    {
        if (phase == Phase.Idle || (phase == Phase.Releasing && wanted == null)) return;
        line = text;
        Guarded(TrySpeak);
    }

    // Clears this mod's pending dialogue so the game's AI exits the dialogue action and restores the NPC's previous action.
    public void Release()
    {
        wanted = null;
        line = null;
        if (phase == Phase.Waiting) { Reset(); return; }
        if (phase != Phase.Holding) return;
        phase = Phase.Releasing;
        releasedAt = Time.realtimeSinceStartup;
        Guarded(Unpend);
    }

    // Engages a waiting hold, plays a queued line, notices a takeover, and ends a release once the AI has left the action.
    public void Tick()
    {
        if (phase == Phase.Idle) return;
        Guarded(Step);
    }

    // The per-frame work behind Tick.
    private void Step()
    {
        if (phase == Phase.Waiting) TryEngage();
        if (phase == Phase.Holding) { Watch(); TrySpeak(); }
        if (phase != Phase.Releasing) return;
        bool settled = !InDialogueAction();
        if (!settled && Time.realtimeSinceStartup - releasedAt < SettleTimeout) return;
        if (!settled) log($"Speaker hold: {npc?.name} still in the dialogue action after {SettleTimeout} s; saving no longer blocked.");
        var next = wanted;
        string? queued = line;
        Settle();
        if (next == null) return;
        (wanted, line, phase) = (next, queued, Phase.Waiting);
        TryEngage();
    }

    // Puts the wanted NPC's ghost into the game's dialogue action (the same writes as the native dialogue-start listener).
    private void TryEngage()
    {
        if (wanted == null) { Reset(); return; } // destroyed (Unity null) or released
        var target = wanted.Agent?.MyGhost;
        var sim = Simulator();
        if (target == null) { Refuse("no crowd ghost"); return; }
        if (sim?.dialogueAction == null) { Refuse("no crowd simulator"); return; }
        if (!slot!.Matches(target)) { Refuse("ghost state layout check failed"); return; }
        (npc, ghost, simulator) = (wanted, target, sim);
        if (InDialogueAction()) return; // a dialogue action (ours settling, or the game's) is still running: retry next frame
        if (slot.HasValue(target)) { Refuse("the game has a dialogue pending for this NPC"); return; }
        Engage(target, sim);
    }

    // The native calls: block saving, set the pending dialogue, notify, and switch the ghost to the dialogue action.
    private void Engage(AgentGhost target, AgentGhostSimulator sim)
    {
        marker = new Il2CppSystem.Object(IL2CPP.ManagedStringToIl2Cpp($"nivalis-modding-toolkit:mod-conversation#{++engagements}"));
        if (!LockSaving()) { Refuse("saving could not be blocked"); return; }
        slot!.Write(target, npc!.NameDisplay?.person?.Pointer ?? IntPtr.Zero, marker.Pointer, npc.transform.Pointer);
        target.InvokeStatePropertyChanged();
        sim.SwitchToDialogueAction(target);
        if (!InDialogueAction()) { Unpend(); Refuse("the AI did not switch to the dialogue action"); return; }
        phase = Phase.Holding;
        wanted = null;
        note = null;
        log($"Speaker hold: {npc.name} (#{npc.GetInstanceID()}) is in the dialogue action.");
    }

    // Re-enters the dialogue action if the AI left it while held; a slot replaced by the game's own dialogue is the game's now.
    private void Watch()
    {
        if (slot!.IsOurs(ghost!, marker!.Pointer)) { Reenter(); return; }
        note = "the game's dialogue took over this NPC";
        line = null;
        phase = Phase.Releasing;
        releasedAt = Time.realtimeSinceStartup;
    }

    // The same native switch as at engagement, at most once a second, when something moved the held ghost off the action.
    private void Reenter()
    {
        if (InDialogueAction() || Time.realtimeSinceStartup < nextReenter) return;
        nextReenter = Time.realtimeSinceStartup + 1f;
        note = "the AI left the dialogue action while held; re-entered";
        log($"Speaker hold: {npc?.name} left the dialogue action while held; switching back.");
        simulator!.SwitchToDialogueAction(ghost!);
    }

    // Plays the queued line with the native talk calls StartPlayerTalk makes, once the view is in conversation with the player.
    private void TrySpeak()
    {
        if (phase != Phase.Holding || line == null || npc == null) return;
        var talker = npc.Communication;
        if (talker == null || !talker.IsConversation || !talker.IsPlayerDialogue) return;
        var args = new NewPageShownArgs { isPhoneCall = false, text = line };
        line = null;
        talker.StopTalk(false);
        talker.StartTalk(args, talker.target, false);
    }

    // Clears this mod's pending dialogue (only if the slot is still ours) and notifies, like the native dialogue-end listener.
    private void Unpend()
    {
        if (ghost == null || marker == null || !slot!.IsOurs(ghost, marker.Pointer)) return;
        slot.Clear(ghost);
        ghost.InvokeStatePropertyChanged();
        log($"Speaker hold: released {npc?.name}.");
    }

    // Whether the held ghost currently runs the simulator's dialogue action.
    private bool InDialogueAction()
    {
        var type = ghost?.CurrentAction?.Type;
        return type != null && simulator?.dialogueAction != null && type.Pointer == simulator.dialogueAction.Pointer;
    }

    // The same PreventSaving override DialogueUI takes while it is open.
    private bool LockSaving()
    {
        if (saveLock != null) return true;
        if (!Singleton<PlayerInputManager>.InstanceExist(out var input) || input.PreventSaving == null) return false;
        saveLock = input.PreventSaving.Override(marker!);
        return saveLock != null;
    }

    // Ends a release: unblocks saving and forgets the NPC.
    private void Settle()
    {
        try { saveLock?.Release(); }
        finally { saveLock = null; Forget(); }
    }

    // Back to idle without touching the game (nothing engaged, or engagement refused).
    private void Reset()
    {
        if (saveLock != null) { Settle(); return; }
        Forget();
    }

    // Drops every reference to the NPC and its ghost.
    private void Forget()
    {
        phase = Phase.Idle;
        npc = wanted = null;
        ghost = null;
        marker = null;
        line = null;
    }

    // Records why the speaker is not held and returns to idle (the conversation plays unheld).
    private bool Refuse(string why)
    {
        if (note != why) log($"Speaker hold refused for {wanted?.name ?? "speaker"}: {why}; the NPC keeps its routine.");
        Reset();
        note = why;
        return false;
    }

    // Whether the character is the one already held or settling.
    private bool Same(Character character) => npc != null && npc.GetInstanceID() == character.GetInstanceID();

    // The scene's crowd simulator, found once and re-found after a scene or gameplay reload.
    private AgentGhostSimulator? Simulator()
    {
        if (simulator == null) simulator = UnityEngine.Object.FindObjectOfType<AgentGhostSimulator>(); // Unity null also covers destroyed
        return simulator;
    }

    // Runs one step; any failure releases everything so no hold or save lock outlives an error.
    private void Guarded(Action action)
    {
        try { action(); }
        catch (Exception error)
        {
            log($"Speaker hold failed ({error.GetType().Name}: {error.Message}); released.");
            Dispose();
        }
    }

    // Status for GET /mod-quests Runtime.Hold.Speaker.
    public object? Describe()
    {
        if (phase == Phase.Idle) return note == null ? null : new { Phase = "idle", Note = note };
        try
        {
            var talker = npc?.Communication;
            return new
            {
                Phase = phase.ToString().ToLowerInvariant(), Npc = (npc ?? wanted)?.name, Note = note, InDialogueAction = InDialogueAction(),
                Pending = ghost != null && marker != null && slot!.IsOurs(ghost, marker.Pointer), SaveLocked = saveLock != null,
                Conversation = talker?.IsConversation, PlayerDialogue = talker?.IsPlayerDialogue
            };
        }
        catch (Exception error) { return new { Phase = phase.ToString().ToLowerInvariant(), Error = error.Message }; }
    }

    // Releases at once, including the save lock (hotreload, module disable, failure).
    public void Dispose()
    {
        try { Unpend(); } // clears only a slot this hold wrote and that is still its own
        catch (Exception error) { log($"Speaker hold could not clear the pending dialogue: {error.Message}"); }
        finally { Settle(); }
    }
}
