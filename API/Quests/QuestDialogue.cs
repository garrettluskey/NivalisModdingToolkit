namespace NivalisModdingToolkit;

// One page of a conversation as the player sees it: the speaker's line and the replies under it (none = click to continue).
public sealed record DialoguePage(string Text, IReadOnlyList<string> Choices);

// What the player did with the shown page since the last poll.
public enum DialogueSignal { None, Picked, Closed }

// A poll result: Picked carries the chosen reply index (-1 for click-to-continue); Closed means the page is gone.
public readonly record struct DialogueInput(DialogueSignal Signal, int Choice = -1);

// Presents conversation pages in a dialogue UI. Playback depends only on this, so the native menu is swappable/testable.
public interface IDialoguePresenter
{
    // Why a conversation cannot open now (another dialogue or menu is open), or null when it can.
    string? Unavailable();

    // Opens the menu on this page, or replaces the page of the menu this presenter opened. False if nothing is shown.
    bool Show(object? speaker, DialoguePage page);

    // The player's input on the current page; Closed when the menu was closed or taken over by anything else.
    DialogueInput Poll();

    // Whether the current page was verified visible on screen (not merely requested).
    bool Rendered { get; }

    // Presenter-specific live state for diagnosing input and display problems; null when there is none.
    object? Diagnostics => null;

    // Closes the menu if this presenter still owns it.
    void Close();
}

// Keeps the NPC being talked to in conversation with the player while a menu is open. Playback depends only on this.
public interface ISpeakerHold : IDisposable
{
    // Asks to hold this speaker for the open conversation; false when it can never be held (the menu still plays).
    bool Hold(object? speaker);

    // Plays the held speaker's talk animation for a line now verified on screen.
    void Speak(string line);

    // Lets the speaker return to its routine; safe to call when nothing is held.
    void Release();

    // Per-frame upkeep (a hold that waits for its NPC, a release that is still settling); called every frame.
    void Tick();

    // Live state for GET /mod-quests; null when idle.
    object? Describe();
}

// The hold used when none is configured: the speaker keeps its routine.
public sealed class NoSpeakerHold : ISpeakerHold
{
    public static readonly NoSpeakerHold Instance = new();

    // Never holds.
    public bool Hold(object? speaker) => false;

    // Nothing to animate.
    public void Speak(string line) { }

    // Nothing to release.
    public void Release() { }

    // Nothing to settle.
    public void Tick() { }

    // Always idle.
    public object? Describe() => null;

    // Nothing to free.
    public void Dispose() { }
}

// Plays one quest conversation through a presenter: each line in order on player input, then the replies.
// The step advances (finish) only when a reply is picked on the rendered last page; anything else changes nothing.
public sealed class QuestConversationRunner
{
    private readonly IDialoguePresenter presenter;
    private readonly Func<QuestConversation, string> finish;
    private readonly ISpeakerHold hold;
    private object? speaker;
    private int spokenLine = -1;

    // The conversation being shown, or null.
    public QuestConversation? Active { get; private set; }

    // Zero-based index of the line on screen.
    public int Line { get; private set; }

    // Whether a conversation is open.
    public bool Open => Active != null;

    // finish applies a completed conversation to session progress; hold keeps the speaker in place (none by default).
    public QuestConversationRunner(IDialoguePresenter presenter, Func<QuestConversation, string> finish, ISpeakerHold? hold = null)
    {
        this.presenter = presenter;
        this.finish = finish;
        this.hold = hold ?? NoSpeakerHold.Instance;
    }

    // Opens the conversation on its first line. Returns null when shown, else why it was not (no progress either way).
    public string? Start(QuestConversation conversation, object? speaker)
    {
        if (Active != null) return "conversation-open";
        if (conversation.Lines.Count == 0) return conversation.Kind;
        if (presenter.Unavailable() is { } reason) return reason;
        if (!presenter.Show(speaker, Page(conversation, 0))) { presenter.Close(); return "menu-not-shown"; } // a half-opened window must not stay
        Active = conversation;
        this.speaker = speaker;
        Line = 0;
        spokenLine = -1;
        hold.Hold(speaker); // a speaker that cannot be held keeps walking; the conversation still plays
        return null;
    }

    // Advances on the player's input. Returns what happened this frame ("line", a finish result, "interrupted", "unrendered") or null.
    public string? Update()
    {
        hold.Tick();
        if (Active is not { } conversation) return null;
        var input = presenter.Poll();
        if (input.Signal == DialogueSignal.Closed) { Stop(close: false); return "interrupted"; }
        SpeakOnceRendered(conversation);
        if (input.Signal == DialogueSignal.None) return null;
        if (!presenter.Rendered) { Stop(close: true); return "unrendered"; }
        if (Line + 1 < conversation.Lines.Count) return NextLine(conversation);
        Stop(close: true);
        return finish(conversation);
    }

    // Shows the following line; a presenter that cannot show it ends the conversation without progress.
    private string NextLine(QuestConversation conversation)
    {
        Line++;
        if (presenter.Show(speaker, Page(conversation, Line))) return "line";
        Stop(close: true);
        return "interrupted";
    }

    // Animates the speaker once per line, when the line is verified on screen (after the window has announced it).
    private void SpeakOnceRendered(QuestConversation conversation)
    {
        if (spokenLine == Line || !presenter.Rendered) return;
        spokenLine = Line;
        hold.Speak(conversation.Lines[Line]);
    }

    // Ends the conversation without progress (reset, scene change, reload).
    public void Abort() { if (Active != null) Stop(close: true); }

    // Forgets the conversation, releases the speaker while the window still blocks saving, then optionally closes the menu.
    private void Stop(bool close)
    {
        try { hold.Release(); }
        finally
        {
            if (close) presenter.Close();
            Active = null;
            speaker = null;
            Line = 0;
            spokenLine = -1;
        }
    }

    // Page for one line: replies only under the last line.
    private static DialoguePage Page(QuestConversation conversation, int line) =>
        new(conversation.Lines[line], line + 1 == conversation.Lines.Count ? conversation.Replies : Array.Empty<string>());

    // Status for GET /mod-quests Runtime.Menu; null while no conversation is open.
    public object? Describe() => Active is not { } conversation ? null : new
    {
        MenuOpen = true, Quest = conversation.QuestId, Step = conversation.StepId, conversation.Role, conversation.Kind,
        CurrentLine = Line + 1, LineCount = conversation.Lines.Count, Text = conversation.Lines[Line],
        Choices = Page(conversation, Line).Choices, presenter.Rendered, presenter.Diagnostics
    };

    // Status for GET /mod-quests Runtime.Hold.Speaker; null while nothing is held or settling.
    public object? DescribeHold() => hold.Describe();
}
