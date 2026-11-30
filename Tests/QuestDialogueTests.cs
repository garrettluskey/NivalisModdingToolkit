using NivalisModdingToolkit;

// Menu playback state machine over a fake presenter: lines in order, replies on the last page, progress only on a rendered final pick.
public sealed class QuestDialogueTests
{
    private const string Id = "two-ends";

    // A three-line step with two replies, as a session would offer it.
    private static QuestSpec Spec() => QuestSpec.Parse(@"{
      ""schema"": 1, ""id"": ""two-ends"", ""title"": ""Two Ends"", ""phase"": 1, ""capabilities"": [""dialogue-menu"", ""session-progress""],
      ""npcs"": { ""giver"": { ""role"": ""Local"", ""identity"": { ""kind"": ""person"", ""personGuid"": ""72ff6c1609764a1cae136249abab2c98"" } } },
      ""steps"": [ { ""id"": ""start"", ""npc"": ""giver"", ""lines"": [""One."", ""Two."", ""Three.""], ""replies"": [""Yes."", ""No.""], ""completes"": true } ]
    }", out _, out var doc)!.Also(doc);

    // Session, presenter and runner wired the way Click-to-Hello wires them.
    private static (QuestSession Session, FakePresenter Menu, QuestConversationRunner Runner) Setup()
    {
        var session = QuestSessionTests.Started(Spec());
        var menu = new FakePresenter();
        return (session, menu, new QuestConversationRunner(menu, session.Finish));
    }

    // The giver's current conversation.
    private static QuestConversation Offer(QuestSession session) => session.Begin(new[] { new QuestRoleMatch(Id, "giver") });

    [Fact]
    public void ShowsEachLineThenRepliesAndAdvancesOnlyOnTheFinalPick()
    {
        var (session, menu, runner) = Setup();
        Assert.Null(runner.Start(Offer(session), "npc"));
        Assert.Equal(new[] { ("One.", 0), ("Two.", 0), ("Three.", 2) }, Pages(menu, runner));
        Assert.Equal("npc", menu.Speaker);
        Assert.Equal(new[] { "Yes.", "No." }, menu.Pages[^1].Choices);
        Assert.False(session.State(Id).Completed); // last page shown, nothing picked yet
        Assert.Null(runner.Update()); // no input: nothing happens
        menu.Pick(1);
        Assert.Equal("completed", runner.Update());
        Assert.True(session.State(Id).Completed);
        Assert.False(runner.Open);
        Assert.Equal(1, menu.Closes);
    }

    [Fact]
    public void ClosingTheMenuEarlyChangesNothing()
    {
        var (session, menu, runner) = Setup();
        runner.Start(Offer(session), null);
        menu.Pick(-1);
        Assert.Equal("line", runner.Update());
        menu.Signal = new(DialogueSignal.Closed); // Escape, native dialogue taking over, the window closing
        Assert.Equal("interrupted", runner.Update());
        Assert.False(runner.Open);
        Assert.Null(session.State(Id).StepId);
        Assert.Equal(0, menu.Closes); // the window was already gone; the runner does not close someone else's
    }

    [Fact]
    public void UnrenderedMenuNeverAdvances()
    {
        var (session, menu, runner) = Setup();
        runner.Start(Offer(session), null);
        menu.Pick(-1); runner.Update();
        menu.Pick(-1); runner.Update();
        menu.Rendered = false; // the last page was requested but never verified on screen
        menu.Pick(0);
        Assert.Equal("unrendered", runner.Update());
        Assert.Null(session.State(Id).StepId);
        Assert.Equal(1, menu.Closes);
    }

    [Fact]
    public void DoesNotOpenOverAnotherMenuOrWithoutContent()
    {
        var (session, menu, runner) = Setup();
        menu.Blocked = "dialogue-open";
        Assert.Equal("dialogue-open", runner.Start(Offer(session), null));
        Assert.Empty(menu.Pages);
        menu.Blocked = null;
        Assert.Equal("nothing-to-say", runner.Start(QuestConversation.None("nothing-to-say"), null));
        menu.Fail = true;
        Assert.Equal("menu-not-shown", runner.Start(Offer(session), null));
        Assert.False(runner.Open);
        Assert.Equal(1, menu.Closes); // whatever the failed Show left open is closed
        Assert.Null(session.State(Id).StepId);
    }

    [Fact]
    public void AbortAndResetDuringTheMenuMakeNoProgress()
    {
        var (session, menu, runner) = Setup();
        runner.Start(Offer(session), null);
        runner.Abort();
        Assert.False(runner.Open);
        Assert.Equal(1, menu.Closes);
        var offer = Offer(session);
        runner.Start(offer, null);
        session.Reset(Id); // explicit reset while the last pick is pending
        menu.Pick(-1); runner.Update();
        menu.Pick(-1); runner.Update();
        menu.Pick(0);
        Assert.Equal("stale", runner.Update());
        Assert.Null(session.State(Id).StepId);
    }

    [Fact]
    public void SecondStartWhileOpenIsRefused()
    {
        var (session, menu, runner) = Setup();
        runner.Start(Offer(session), null);
        Assert.Equal("conversation-open", runner.Start(Offer(session), null));
        Assert.Single(menu.Pages);
    }

    [Fact]
    public void DescribesTheOpenPage()
    {
        var (session, menu, runner) = Setup();
        Assert.Null(runner.Describe());
        runner.Start(Offer(session), null);
        string json = System.Text.Json.JsonSerializer.Serialize(runner.Describe());
        Assert.Contains("\"MenuOpen\":true", json);
        Assert.Contains("\"CurrentLine\":1", json);
        Assert.Contains("\"Rendered\":true", json);
    }

    // Session, presenter, runner and a recording speaker hold that logs into the presenter's event log.
    private static (QuestSession Session, FakePresenter Menu, FakeHold Hold, QuestConversationRunner Runner) SetupHeld()
    {
        var session = QuestSessionTests.Started(Spec());
        var menu = new FakePresenter();
        var hold = new FakeHold { Trace = menu.Log.Add };
        return (session, menu, hold, new QuestConversationRunner(menu, session.Finish, hold));
    }

    [Fact]
    public void HoldsTheSpeakerTalksPerRenderedLineAndReleasesBeforeClosing()
    {
        var (session, menu, hold, runner) = SetupHeld();
        Assert.Null(runner.Start(Offer(session), "npc"));
        Assert.Equal(new object?[] { "npc" }, hold.Held);
        Assert.Empty(hold.Spoken); // nothing is animated before the page is polled as rendered
        runner.Update();
        runner.Update(); // a second frame on the same line does not restart the animation
        Assert.Equal(new[] { "One." }, hold.Spoken);
        menu.Pick(-1);
        Assert.Equal("line", runner.Update());
        menu.Rendered = false; // line two requested but not yet visible
        runner.Update();
        Assert.Equal(new[] { "One." }, hold.Spoken);
        menu.Rendered = true;
        runner.Update();
        Assert.Equal(new[] { "One.", "Two." }, hold.Spoken);
        menu.Pick(-1); runner.Update(); runner.Update();
        menu.Pick(0);
        Assert.Equal("completed", runner.Update());
        Assert.Equal(new[] { "One.", "Two.", "Three." }, hold.Spoken);
        Assert.Equal(new[] { "release", "close" }, menu.Log); // released while the window still blocks saving
        Assert.Equal(1, hold.Releases);
        Assert.Null(runner.Update());
        Assert.Equal(9, hold.Ticks); // ticked every frame, also after the window closed, so a release can settle
    }

    [Fact]
    public void EveryAbortPathReleasesTheSpeaker()
    {
        var (session, menu, hold, runner) = SetupHeld();
        runner.Start(Offer(session), "npc");
        menu.Signal = new(DialogueSignal.Closed); // Escape, native takeover, window closed elsewhere
        Assert.Equal("interrupted", runner.Update());
        Assert.Equal(1, hold.Releases);
        runner.Start(Offer(session), "npc");
        runner.Abort(); // reset, scene change, new gameplay load, hotreload, module disable, module failure
        Assert.Equal(2, hold.Releases);
        runner.Start(Offer(session), "npc");
        menu.Rendered = false;
        menu.Pick(-1);
        Assert.Equal("unrendered", runner.Update());
        Assert.Equal(3, hold.Releases);
        menu.Rendered = true;
        runner.Start(Offer(session), "npc");
        menu.FailNext = true;
        menu.Pick(-1);
        Assert.Equal("interrupted", runner.Update()); // the next page could not be shown
        Assert.Equal(4, hold.Releases);
        Assert.Equal(4, hold.Held.Count);
        Assert.Null(session.State(Id).StepId);
    }

    [Fact]
    public void AFailingReleaseStillClosesTheMenu()
    {
        var (session, menu, hold, runner) = SetupHeld();
        runner.Start(Offer(session), "npc");
        hold.ThrowOnRelease = true;
        Assert.Throws<InvalidOperationException>(() => runner.Abort());
        Assert.False(runner.Open);
        Assert.Equal(1, menu.Closes);
    }

    [Fact]
    public void NoHoldWhenTheMenuIsNotShown()
    {
        var (session, menu, hold, runner) = SetupHeld();
        menu.Blocked = "dialogue-open";
        runner.Start(Offer(session), "npc");
        menu.Blocked = null;
        menu.Fail = true;
        runner.Start(Offer(session), "npc");
        Assert.Empty(hold.Held);
        Assert.Equal(0, hold.Releases);
    }

    [Fact]
    public void DescribesTheHold()
    {
        var (_, _, hold, runner) = SetupHeld();
        Assert.Null(runner.DescribeHold());
        hold.State = new { Phase = "holding" };
        Assert.Contains("holding", System.Text.Json.JsonSerializer.Serialize(runner.DescribeHold()));
    }

    [Fact]
    public void NoHoldByDefault()
    {
        Assert.False(NoSpeakerHold.Instance.Hold("npc"));
        Assert.Null(NoSpeakerHold.Instance.Describe());
    }

    // Records hold calls in order.
    private sealed class FakeHold : ISpeakerHold
    {
        public List<object?> Held { get; } = new();
        public List<string> Spoken { get; } = new();
        public int Releases { get; private set; }
        public int Ticks { get; private set; }
        public bool ThrowOnRelease { get; set; }
        public object? State { get; set; }
        public Action<string>? Trace { get; set; }

        // Records the speaker.
        public bool Hold(object? speaker) { Held.Add(speaker); return true; }

        // Records the line.
        public void Speak(string line) => Spoken.Add(line);

        // Counts releases (and can fail on demand).
        public void Release()
        {
            Releases++;
            Trace?.Invoke("release");
            if (ThrowOnRelease) throw new InvalidOperationException("release failed");
        }

        // Counts frames.
        public void Tick() => Ticks++;

        // Scripted status.
        public object? Describe() => State;

        // Nothing to free.
        public void Dispose() { }
    }

    // Advances through every line with click-to-continue and returns (text, reply count) of each page shown.
    private static IEnumerable<(string, int)> Pages(FakePresenter menu, QuestConversationRunner runner)
    {
        while (runner.Line + 1 < runner.Active!.Lines.Count) { menu.Pick(-1); Assert.Equal("line", runner.Update()); }
        return menu.Pages.Select(page => (page.Text, page.Choices.Count)).ToArray();
    }

    // Records pages and replays scripted player input.
    private sealed class FakePresenter : IDialoguePresenter
    {
        public List<DialoguePage> Pages { get; } = new();
        public object? Speaker { get; private set; }
        public DialogueInput Signal { get; set; }
        public string? Blocked { get; set; }
        public bool Fail { get; set; }
        public bool Rendered { get; set; } = true;
        public bool FailNext { get; set; }
        public int Closes { get; private set; }
        public List<string> Log { get; } = new();

        // Queues one pick for the next poll.
        public void Pick(int choice) => Signal = new(DialogueSignal.Picked, choice);

        // Scripted refusal reason.
        public string? Unavailable() => Blocked;

        // Records the page unless scripted to fail.
        public bool Show(object? speaker, DialoguePage page)
        {
            if (Fail) return false;
            if (FailNext && Pages.Count > 0) { FailNext = false; return false; }
            Speaker = speaker;
            Pages.Add(page);
            return true;
        }

        // Returns and consumes the scripted input.
        public DialogueInput Poll()
        {
            var signal = Signal;
            Signal = default;
            return signal;
        }

        // Counts closes.
        public void Close() { Closes++; Log.Add("close"); }
    }
}
