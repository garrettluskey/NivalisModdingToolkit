using NivalisModdingToolkit;

// Which character carries the quest speech icon: the resolved NPC of the current step only, moved and removed with progress.
public sealed class QuestGuideTests
{
    private const string Id = "lost-umbrella";
    private static readonly QuestRoleMatch Giver = new(Id, "giver"), Witness = new(Id, "witness");

    // Both roles resolved to loaded characters 10 (giver) and 20 (witness).
    private static (QuestRoleMatch, NpcResolution)[] Resolved() => new[]
    {
        (Giver, new NpcResolution("resolved", 10, 1, 0, true, null)),
        (Witness, new NpcResolution("resolved", 20, 1, 0, true, null))
    };

    // Opens and finishes the conversation the role offers.
    private static void Play(QuestSession session, QuestRoleMatch role) => session.Finish(session.Begin(new[] { role }));

    [Fact]
    public void MarksOnlyTheCurrentStepsNpcAndFollowsProgress()
    {
        var marker = new FakeMarker();
        var guide = new QuestGuide(marker);
        var session = QuestSessionTests.Started();
        guide.Update(true, session, Resolved());
        Assert.Equal(new[] { 10 }, marker.Marked);
        Assert.Equal(("ask", "giver"), (marker.Shown[^1][0].StepId, marker.Shown[^1][0].Role));
        Play(session, Giver);
        guide.Update(true, session, Resolved());
        Assert.Equal(new[] { 20 }, marker.Marked);
        Play(session, Witness);
        guide.Update(true, session, Resolved());
        Assert.Equal(new[] { 10 }, marker.Marked);
        Play(session, Giver);
        guide.Update(true, session, Resolved());
        Assert.Empty(marker.Marked); // completed: nobody is marked
        session.Reset(Id);
        guide.Update(true, session, Resolved());
        Assert.Equal(new[] { 10 }, marker.Marked);
    }

    [Fact]
    public void MarksNobodyWhenTheStepIsNotPlayable()
    {
        var marker = new FakeMarker();
        var guide = new QuestGuide(marker);
        var session = QuestSessionTests.Started();
        guide.Update(false, session, Resolved());
        Assert.Empty(marker.Marked); // no gameplay
        guide.Update(true, new QuestSession(), Resolved());
        Assert.Empty(marker.Marked); // no epoch, no specs
        var absent = new[] { (Giver, new NpcResolution("absent", null, 0, 0, false, null)), Resolved()[1] };
        guide.Update(true, session, absent);
        Assert.Empty(marker.Marked); // the current step's NPC is not loaded; the later role is never marked early
        var ineligible = new[] { (Giver, new NpcResolution("ineligible", null, 0, 1, false, null)) };
        guide.Update(true, session, ineligible);
        Assert.Empty(marker.Marked);
    }

    [Fact]
    public void RefreshKeepsTheLastTargetsAndClearRemovesThem()
    {
        var marker = new FakeMarker();
        var guide = new QuestGuide(marker);
        guide.Update(true, QuestSessionTests.Started(), Resolved());
        guide.Refresh();
        Assert.Equal(new[] { 10 }, marker.Marked);
        Assert.Equal(2, marker.Shown.Count);
        guide.Clear();
        Assert.Empty(marker.Marked);
        Assert.Equal(1, marker.Clears);
        guide.Refresh();
        Assert.Empty(marker.Marked); // a cleared guide stays clear until recomputed
    }

    // Records what playback asked the marker to show.
    private sealed class FakeMarker : IQuestMarker
    {
        public List<IReadOnlyList<QuestTarget>> Shown { get; } = new();
        public int Clears { get; private set; }
        public int[] Marked => Shown.Count == 0 ? Array.Empty<int>() : Shown[^1].Select(t => t.InstanceId).ToArray();

        // Records one frame's targets.
        public void Show(IReadOnlyList<QuestTarget> targets) => Shown.Add(targets);

        // Records a clear as an empty frame.
        public void Clear() { Clears++; Shown.Add(Array.Empty<QuestTarget>()); }

        // No diagnostics.
        public object? Describe() => null;
    }
}
