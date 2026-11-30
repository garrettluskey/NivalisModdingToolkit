using NivalisModdingToolkit;
using System.Collections.Specialized;

// Session-only quest playback state machine: per-step conversations, precedence, finishing, reset and lifecycle.
public sealed class QuestSessionTests
{
    private const string Id = "lost-umbrella";
    private static readonly QuestRoleMatch Giver = new(Id, "giver"), Witness = new(Id, "witness");

    // The validated test spec from QuestSpecTests: giver (1 line) -> witness (1 line) -> giver (1 line).
    internal static QuestSpec Spec() => QuestSpec.Parse(QuestSpecTests.Valid().ToJsonString(), out _, out var doc)!.Also(doc);

    // A session in gameplay with the test spec loaded.
    internal static QuestSession Started(QuestSpec? spec = null)
    {
        var session = new QuestSession();
        session.SetSpecs(new[] { spec ?? Spec() });
        session.SetEpoch("gameplay:1");
        return session;
    }

    // Opens and immediately finishes the conversation one role offers.
    private static string Play(QuestSession session, QuestRoleMatch role) => session.Finish(session.Begin(new[] { role }));

    [Fact]
    public void PlaysTheFullQuestInOrder()
    {
        var session = Started();
        var start = session.Begin(new[] { Giver });
        Assert.Equal(("step", "ask"), (start.Kind, start.StepId));
        Assert.Equal(new[] { "Have you seen a red umbrella?" }, start.Lines);
        Assert.Equal(new[] { QuestSession.DefaultReply }, start.Replies);
        Assert.Null(session.State(Id).StepId); // offering a conversation is not progress
        Assert.Equal("step-done", session.Finish(start));
        Assert.Equal("witness", session.NextRole(Id));
        Assert.Equal("step-done", Play(session, Witness));
        Assert.Equal("return", session.State(Id).StepId);
        Assert.Equal("completed", Play(session, Giver));
        Assert.True(session.State(Id).Completed);
        Assert.Null(session.NextRole(Id));
        Assert.Equal("nothing-to-say", session.Begin(new[] { Giver }).Kind);
    }

    [Fact]
    public void PlaysTheShippedTwoEndsSpecStepByStep()
    {
        string path = Path.Combine(QuestSpecFileTests.RepoRoot(), "Quests", "two-ends-of-the-stacks", "A4-spec.json");
        var spec = QuestSpec.Parse(File.ReadAllText(path), out _, out var doc)!.Also(doc);
        var session = Started(spec);
        var giver = new QuestRoleMatch(spec.Id!, "giver");
        var brother = new QuestRoleMatch(spec.Id!, "brother");
        Assert.Equal("not-a-quest-npc", session.Begin(Array.Empty<QuestRoleMatch>()).Kind);
        Assert.Equal("nothing-to-say", session.Begin(new[] { brother }).Kind); // out of order: nothing, no progress
        Assert.Null(session.State(spec.Id!).StepId);
        var shown = new List<string>();
        foreach (var role in new[] { giver, brother, giver })
        {
            var offer = session.Begin(new[] { role });
            Assert.NotEmpty(offer.Replies);
            shown.AddRange(offer.Lines);
            session.Finish(offer);
        }
        Assert.Equal(spec.Steps!.SelectMany(step => step.Lines!), shown);
        Assert.True(session.State(spec.Id!).Completed);
    }

    [Fact]
    public void AuthoredRepliesReplaceTheDefault()
    {
        var json = QuestSpecTests.Valid();
        json["steps"]![0]!["replies"] = new System.Text.Json.Nodes.JsonArray("Sure.", "Not now.");
        var session = Started(QuestSpec.Parse(json.ToJsonString(), out _, out var doc)!.Also(doc));
        Assert.Equal(new[] { "Sure.", "Not now." }, session.Begin(new[] { Giver }).Replies);
    }

    [Fact]
    public void PreviousSpeakerRemindsWithoutProgress()
    {
        var session = Started();
        Play(session, Giver);
        var reminder = session.Begin(new[] { Giver });
        Assert.Equal(("reminder", "Have you seen a red umbrella?", false), (reminder.Kind, reminder.Lines.Single(), reminder.Advances));
        Assert.Equal("reminder", session.Finish(reminder));
        Assert.Equal("witness", session.State(Id).StepId);
    }

    [Fact]
    public void StaleConversationsDoNotAdvance()
    {
        var session = Started();
        var offer = session.Begin(new[] { Giver });
        session.Reset(Id);
        Assert.Equal("stale", session.Finish(offer)); // reset while the menu was open
        offer = session.Begin(new[] { Giver });
        Assert.Equal("step-done", session.Finish(offer));
        Assert.Equal("stale", session.Finish(offer)); // finishing the same conversation twice
        Assert.Equal("witness", session.State(Id).StepId);
        var witness = session.Begin(new[] { Witness });
        session.SetEpoch("gameplay:2");
        Assert.Equal("stale", session.Finish(witness));
        Assert.Null(session.State(Id).StepId);
    }

    [Fact]
    public void ResetClearsOneOrAllQuests()
    {
        var session = Started();
        Play(session, Giver);
        session.Reset("other-quest");
        Assert.Equal("witness", session.State(Id).StepId);
        session.Reset(Id);
        Assert.Null(session.State(Id).StepId);
        Play(session, Giver);
        session.Reset(null);
        Assert.Null(session.State(Id).StepId);
        Assert.Equal("step", session.Begin(new[] { Giver }).Kind);
    }

    [Fact]
    public void NoProgressOutsideGameplayAndNewGameplayLoadClearsProgress()
    {
        var session = new QuestSession();
        session.SetSpecs(new[] { Spec() });
        Assert.Equal("no-gameplay", session.Begin(new[] { Giver }).Kind);
        Assert.False(session.SetEpoch("gameplay:1"));
        Play(session, Giver);
        Assert.False(session.SetEpoch("gameplay:1")); // same load: unchanged
        Assert.Equal("witness", session.State(Id).StepId);
        Assert.True(session.SetEpoch("gameplay:2")); // another save / title round trip
        Assert.Null(session.State(Id).StepId);
    }

    [Fact]
    public void HotreloadStateRoundTripsAndStillRequiresTheSameEpoch()
    {
        var session = Started();
        Play(session, Giver);
        var restored = QuestSession.Restore(session.Serialize());
        restored.SetSpecs(new[] { Spec() });
        Assert.False(restored.SetEpoch("gameplay:1"));
        Assert.Equal("witness", restored.State(Id).StepId);
        Assert.Equal("step-done", Play(restored, Witness));
        var other = QuestSession.Restore(session.Serialize());
        other.SetEpoch("gameplay:9");
        Assert.Null(other.State(Id).StepId);
        Assert.Null(QuestSession.Restore("not json").Epoch);
    }

    [Fact]
    public void RestoresTheFormerPerLineStateAtTheStartOfItsStep()
    {
        // Hotreload state written by the overhead-bubble runtime, paused at a later line of the witness step.
        string old = @"{""Epoch"":""gameplay:1"",""Quests"":{""lost-umbrella"":{""StepId"":""witness"",""NextLine"":2,""Completed"":false}}}";
        var restored = QuestSession.Restore(old);
        restored.SetSpecs(new[] { Spec() });
        Assert.False(restored.SetEpoch("gameplay:1"));
        Assert.Equal(("witness", false), (restored.State(Id).StepId, restored.State(Id).Completed));
        Assert.Equal("witness", restored.Begin(new[] { Witness }).StepId);
    }

    [Fact]
    public void RedeployKeepsProgressOnlyWhereTheStepStillFits()
    {
        var session = Started();
        Play(session, Giver);
        session.SetSpecs(new[] { Spec() });
        Assert.Equal("witness", session.State(Id).StepId);
        var json = QuestSpecTests.Valid();
        json["steps"]![1]!["id"] = "seen";
        json["steps"]![0]!["next"] = "seen";
        var renamed = QuestSpec.Parse(json.ToJsonString(), out _, out var doc)!.Also(doc);
        session.SetSpecs(new[] { renamed });
        Assert.Null(session.State(Id).StepId);
        Play(session, Giver);
        session.SetSpecs(Array.Empty<QuestSpec>());
        Assert.Null(session.State(Id).StepId);
        Assert.Equal("not-a-quest-npc", session.Begin(Array.Empty<QuestRoleMatch>()).Kind);
    }

    [Fact]
    public void ActiveQuestTakesPrecedenceOverStartingAnother()
    {
        var other = QuestSpec.Parse(QuestSpecTests.Valid().ToJsonString().Replace(Id, "a-first-quest"), out _, out var doc)!.Also(doc);
        var session = new QuestSession();
        session.SetSpecs(new[] { Spec(), other });
        session.SetEpoch("gameplay:1");
        // Same character is "giver" in both: alphabetical order starts a-first-quest.
        Assert.Equal("a-first-quest", session.Begin(new[] { Giver, new QuestRoleMatch("a-first-quest", "giver") }).QuestId);
        session.Finish(session.Begin(new[] { Giver }));
        // lost-umbrella is active; a character that is its witness and a-first-quest's giver continues it rather than starting the other.
        Assert.Equal(Id, session.Begin(new[] { Witness, new QuestRoleMatch("a-first-quest", "giver") }).QuestId);
    }
}

// Command parsing and the cross-feature string channel.
public sealed class QuestRuntimeChannelTests
{
    private static NameValueCollection Query(string text) => System.Web.HttpUtility.ParseQueryString(text);

    [Theory]
    [InlineData("action=talk&quest=two-ends&role=giver", null)]
    [InlineData("action=reset", null)]
    [InlineData("action=reset&quest=two-ends", null)]
    [InlineData("action=start&quest=two-ends", "action")]
    [InlineData("action=talk&quest=two-ends", "role")]
    [InlineData("action=talk&quest=Two Ends&role=giver", "quest")]
    [InlineData("action=reset&role=giver", "optional quest")]
    public void ParsesActions(string query, string? error)
    {
        var command = QuestCommand.Parse(Query(query), out string? message);
        if (error == null) { Assert.NotNull(command); Assert.Equal(command, QuestCommand.FromLine(command!.ToLine())); }
        else Assert.Contains(error, message);
    }

    [Fact]
    public void ChannelHoldsOneCommandAndAStatus()
    {
        QuestRuntimeChannel.Take();
        Assert.True(QuestRuntimeChannel.TrySend("a"));
        Assert.False(QuestRuntimeChannel.TrySend("b"));
        Assert.Equal("a", QuestRuntimeChannel.Take());
        Assert.Null(QuestRuntimeChannel.Take());
        QuestRuntimeChannel.Publish("{}");
        Assert.Equal("{}", QuestRuntimeChannel.ReadStatus());
        QuestRuntimeChannel.Publish(null);
        Assert.Null(QuestRuntimeChannel.ReadStatus());
    }

    [Fact]
    public void ActionRouteRequiresPostAndHeader()
    {
        Assert.Equal(ApiRoute.ModQuestAction, ApiRequest.Classify("POST", null, "/mod-quests/action", null, true).Route);
        Assert.Equal(403, ApiRequest.Classify("POST", null, "/mod-quests/action", null, false).StatusCode);
        Assert.Equal(405, ApiRequest.Classify("GET", null, "/mod-quests/action", null, true).StatusCode);
    }
}

internal static class DisposeExtensions
{
    // Disposes the parse document and returns the parsed value.
    public static T Also<T>(this T value, IDisposable? owner) { owner?.Dispose(); return value; }
}
