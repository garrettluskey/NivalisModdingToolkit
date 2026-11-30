using NivalisModdingToolkit;

public sealed class SceneEditorTests
{
    [Fact]
    public void SessionResetReversesPlacementMovementAndDeletionInOrder()
    {
        var history = new EditHistory();
        var scene = new Dictionary<int, (int X, bool Visible)>();
        history.Apply(() => scene.Add(1, (0, true)), () => scene.Remove(1));
        var beforeMove = scene[1];
        history.Apply(() => scene[1] = (5, true), () => scene[1] = beforeMove);
        var beforeDelete = scene[1];
        history.Apply(() => scene[1] = (5, false), () => scene[1] = beforeDelete);
        history.Undo();
        Assert.Equal((5, true), scene[1]);
        history.Reset();
        Assert.Empty(scene);
        Assert.Equal(0, history.Count);
    }

    [Fact]
    public void FailedEditRollsBackItsPartialMutationWithoutLosingEarlierHistory()
    {
        var history = new EditHistory();
        int position = 0;
        history.Apply(() => position = 1, () => position = 0);
        Assert.Throws<InvalidOperationException>(() => history.Apply(() => { position = 2; throw new InvalidOperationException(); }, () => position = 1));
        Assert.Equal(1, position);
        Assert.Equal(1, history.Count);
        history.Reset();
        Assert.Equal(0, position);
    }

    [Fact]
    public void CleanupContinuesAfterAStaleObjectFails()
    {
        var history = new EditHistory();
        bool restored = false;
        history.Apply(() => { }, () => restored = true);
        history.Apply(() => { }, () => throw new InvalidOperationException("destroyed native object"));
        Assert.Throws<AggregateException>(() => history.Reset());
        Assert.True(restored);
        Assert.Equal(0, history.Count);
    }

    [Fact]
    public void CapacityRejectsMutationBeforeItRunsAndRetainsAllUndo()
    {
        var history = new EditHistory();
        int count = 0;
        for (int i = 0; i < EditHistory.Capacity; i++) history.Apply(() => count++, () => count--);
        Assert.Throws<InvalidOperationException>(() => history.Apply(() => count++, () => count--));
        Assert.Equal(EditHistory.Capacity, count);
        history.Reset();
        Assert.Equal(0, count);
    }
}
