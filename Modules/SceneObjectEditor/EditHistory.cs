namespace NivalisModdingToolkit;

// Every mutation retains its inverse until undone or the editing session is reset.
internal sealed class EditHistory
{
    private readonly Stack<Action> undo = new();
    public int Count => undo.Count;
    public const int Capacity = 256;

    public void Apply(Action change, Action restore)
    {
        if (Count >= Capacity) throw new InvalidOperationException("256 edits reached. Undo or reset the session first.");
        undo.Push(restore);
        try { change(); }
        catch { Undo(); throw; }
    }

    public void Undo()
    {
        if (undo.Count == 0) return;
        // Retain a failed inverse so Reset can retry it.
        undo.Peek()();
        undo.Pop();
    }

    public void Reset()
    {
        List<Exception>? failures = null;
        while (undo.TryPop(out var restore))
        {
            try { restore(); }
            catch (Exception error) { (failures ??= new()).Add(error); }
        }
        if (failures != null) throw new AggregateException("Some scene edits could not be restored.", failures);
    }
}
