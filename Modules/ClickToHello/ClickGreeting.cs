using Nivalis;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NivalisModdingToolkit;

// Routes player clicks and API talk requests (quest menu or Hello) and keeps the quest marker on the next step's NPC.
internal sealed class ClickGreeting : IDisposable
{
    private readonly Func<GreetingSettings> settings;
    private readonly Action<string> log;
    private readonly OverheadBubble bubble = new();
    private readonly QuestPlayback quests;
    private readonly QuestConversationRunner conversation;
    private readonly ISpeakerHold hold;
    private readonly QuestGuide guide;
    private object? lastEvent, lastCommand;
    private float nextPublish, nextGuide;
    private int lastScene;
    private bool dirty = true;

    // Presenter, speaker hold and marker are injected so playback stays independent of the native menu, AI and name tags.
    public ClickGreeting(Action<string> log, Func<GreetingSettings> settings, string? state, IDialoguePresenter presenter, ISpeakerHold hold, IQuestMarker marker)
    {
        this.log = log;
        this.settings = settings;
        this.hold = hold;
        quests = new QuestPlayback(log, state);
        conversation = new QuestConversationRunner(presenter, quests.Session.Finish, hold);
        guide = new QuestGuide(marker);
    }

    // Hotreload state: session quest progress only. An open conversation is not progress and is not carried over.
    public string CaptureState() => quests.Session.Serialize();

    // One frame. The host stops calling a module that throws without disposing it, so a failing frame closes the menu first.
    public void Update(bool inspectorOpen)
    {
        try { Tick(inspectorOpen); }
        catch
        {
            try { Abort("module failure"); }
            catch (Exception error) { log($"Quest dialogue could not be closed after a failure: {error.Message}"); }
            try { hold.Dispose(); } // no further frames will finish a release, so unblock saving now
            catch (Exception error) { log($"Speaker hold could not be released after a failure: {error.Message}"); }
            try { guide.Clear(); }
            catch (Exception error) { log($"Quest marker could not be removed after a failure: {error.Message}"); }
            throw;
        }
    }

    // Lifecycle checks, the open conversation, API commands, then player clicks when nothing suppresses them.
    private void Tick(bool inspectorOpen)
    {
        int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        bubble.Update();
        if (scene != lastScene) { bubble.Clear(); Abort("scene change"); guide.Clear(); lastScene = scene; }
        string? epoch = quests.Session.Epoch;
        quests.Refresh();
        if (quests.Session.Epoch != epoch) { Abort("new gameplay load"); guide.Clear(); }
        var active = conversation.Active;
        if (conversation.Update() is { } outcome) Record(outcome, active);
        string? suppressed = conversation.Open ? "quest-dialogue" : NpcPicker.Suppression(inspectorOpen);
        if (QuestRuntimeChannel.Take() is { } line) Execute(QuestCommand.FromLine(line));
        if (suppressed == null && Mouse.current?.leftButton.wasPressedThisFrame == true && NpcPicker.Pick(settings().Range) is { } npc)
            Talk(npc, greetIfNoQuest: true);
        Mark();
        Publish(suppressed);
    }

    // Keeps the speech icon on each playable current step's NPC: re-resolves twice a second (or right after progress), refreshes every frame.
    private void Mark()
    {
        if (Time.unscaledTime < nextGuide) { guide.Refresh(); return; }
        nextGuide = Time.unscaledTime + 0.5f;
        var bindings = quests.InGameplay ? quests.Bindings(QuestCandidates.Read(log, out _)) : Enumerable.Empty<(QuestRoleMatch, NpcResolution)>();
        guide.Update(quests.InGameplay, quests.Session, bindings);
    }

    // Opens the character's quest conversation, or shows Hello for a click with nothing quest-related to say.
    private string Talk(Character npc, bool greetIfNoQuest)
    {
        var offer = quests.Talk(npc);
        if (offer.Lines.Count == 0)
        {
            if (greetIfNoQuest && NpcPicker.Eligible(npc)) Greet(npc);
            return offer.Kind;
        }
        bubble.Clear();
        string? blocked = conversation.Start(offer, npc);
        lastEvent = new { Kind = blocked == null ? "opened" : "blocked", Reason = blocked, Offer = offer.Kind, Quest = offer.QuestId, Step = offer.StepId, Npc = npc.name, At = DateTimeOffset.Now };
        dirty = true;
        if (blocked != null) log($"Quest {offer.QuestId}/{offer.StepId}: dialogue menu not opened ({blocked}); no progress.");
        return blocked == null ? offer.Kind : $"suppressed: {blocked}";
    }

    // The generic crowd greeting in the overhead bubble.
    private void Greet(Character npc)
    {
        bubble.Show(npc, "Hello", settings().Duration);
        log($"Hello above {npc.name} (#{npc.GetInstanceID()}, {npc.Type}).");
    }

    // Records a conversation outcome (next line, finished step, interruption) for the next status read.
    private void Record(string outcome, QuestConversation? about)
    {
        lastEvent = new { Kind = outcome, Quest = about?.QuestId, Step = about?.StepId, Line = conversation.Open ? conversation.Line + 1 : (int?)null, At = DateTimeOffset.Now };
        dirty = true;
        nextGuide = 0; // a finished step moves the marker at once
        if (outcome != "line") log($"Quest {about?.QuestId}/{about?.StepId} dialogue: {outcome}{(outcome is "interrupted" or "unrendered" or "stale" ? "; no progress" : "")}.");
    }

    // Closes an open conversation without progress.
    private void Abort(string why)
    {
        if (conversation.Active is not { } active) return;
        conversation.Abort();
        log($"Quest dialogue closed by {why}.");
        Record("interrupted", active);
    }

    // Applies one POST /mod-quests/action request and records its outcome for the next status read.
    private void Execute(QuestCommand? command)
    {
        dirty = true;
        if (command == null) { lastCommand = new { Result = "malformed" }; return; }
        lastCommand = new { command.Nonce, command.Action, command.Quest, command.Role, Result = Run(command), At = DateTimeOffset.Now };
    }

    // Test hook: reset, or talk as if the player clicked the role's character (same menu rules as a click).
    private string Run(QuestCommand command)
    {
        if (command.Action == "reset")
        {
            Abort("reset");
            quests.Session.Reset(command.Quest);
            bubble.Clear();
            nextGuide = 0;
            log($"Quest session progress reset ({command.Quest ?? "all quests"}) by API request.");
            return "reset";
        }
        if (conversation.Open) return "suppressed: quest-dialogue";
        if (quests.Find(command.Quest!, command.Role!) is not { } npc) return "role-not-resolved";
        return Talk(npc, greetIfNoQuest: false);
    }

    // Publishes status for GET /mod-quests at most once per second, or right after a change.
    private void Publish(string? suppressed)
    {
        if (!dirty && Time.unscaledTime < nextPublish) return;
        dirty = false;
        nextPublish = Time.unscaledTime + 1;
        QuestRuntimeChannel.Publish(QuestStatusReport.Build(quests, suppressed, lastEvent, lastCommand, bubble.Describe(), conversation.Describe(), guide.Describe(), conversation.DescribeHold(), log));
    }

    // Closes the menu, speaker hold, bubble and markers this instance owns and withdraws its status and pending command.
    public void Dispose()
    {
        try { conversation.Abort(); }
        finally { hold.Dispose(); }
        bubble.Dispose();
        guide.Clear();
        QuestRuntimeChannel.Publish(null);
        QuestRuntimeChannel.Take(); // A request this instance never ran must not run later against another.
    }
}
