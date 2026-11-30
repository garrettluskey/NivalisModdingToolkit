using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Nivalis.Dialogue;
using Nivalis.GhostSystem.Ai;

namespace NivalisModdingToolkit;

// In-place access to AgentGhost.state.PendingDialogue, the in-memory flag the game's dialogue AI action waits on (PHASE0 G7).
// Raw field writes because Il2CppInterop boxes Nullable<T> incorrectly; the layout is read from il2cpp metadata and self-checked.
internal sealed class PendingDialogueSlot
{
    // il2cpp reports field offsets inside value types as if the struct were boxed behind an object header.
    private static readonly int Header = IntPtr.Size * 2;
    private readonly int state, pending, priority, schedule, hasValue, character, tree, previous, transform;

    // Offsets: state in the ghost, PendingDialogue and two check fields in the state, has_value/value fields in the slot.
    private PendingDialogueSlot(int state, int pending, int priority, int schedule, int hasValue, int character, int tree, int previous, int transform)
    {
        (this.state, this.pending, this.priority, this.schedule, this.hasValue) = (state, pending, priority, schedule, hasValue);
        (this.character, this.tree, this.previous, this.transform) = (character, tree, previous, transform);
    }

    // Reads the layout from il2cpp field metadata; null (and logged) when it is not the shape this code was written for.
    public static PendingDialogueSlot? Create(Action<string> log)
    {
        try { return Read(); }
        catch (Exception error) { log($"Speaker hold unavailable: dialogue slot layout not recognised ({error.Message})."); return null; }
    }

    // Field offsets of AgentGhost.state -> AgentState.PendingDialogue -> Nullable<DialogueEventArgs>{value, has_value}.
    private static PendingDialogueSlot Read()
    {
        IntPtr ghostClass = Il2CppClassPointerStore<AgentGhost>.NativeClassPtr, stateClass = Il2CppClassPointerStore<AgentState>.NativeClassPtr;
        IntPtr argsClass = Il2CppClassPointerStore<DialogueEventArgs>.NativeClassPtr;
        IntPtr pendingField = Field(stateClass, "PendingDialogue");
        IntPtr nullableClass = IL2CPP.il2cpp_class_from_type(IL2CPP.il2cpp_field_get_type(pendingField));
        int value = Offset(Field(nullableClass, "value")) - Header, hasValue = Offset(Field(nullableClass, "has_value")) - Header;
        uint align = 0;
        int argsSize = IL2CPP.il2cpp_class_value_size(argsClass, ref align);
        // Offset of one DialogueEventArgs field inside the slot.
        int Arg(string name) => value + Offset(Field(argsClass, name)) - Header;
        var slot = new PendingDialogueSlot(Offset(Field(ghostClass, "state")), Offset(pendingField) - Header,
            Offset(Field(stateClass, "CurrentPriorityIndex")) - Header, Offset(Field(stateClass, "personSchedule")) - Header, hasValue,
            Arg("Character"), Arg("DialogueTree"), Arg("prevDialGUID"), Arg("transform"));
        if (value < 0 || argsSize <= 0 || hasValue < value + argsSize) throw new InvalidOperationException($"value {value}, has_value {hasValue}, size {argsSize}");
        return slot;
    }

    // One il2cpp field by name, or an error naming it.
    private static IntPtr Field(IntPtr klass, string name)
    {
        IntPtr field = klass == IntPtr.Zero ? IntPtr.Zero : IL2CPP.GetIl2CppField(klass, name);
        return field != IntPtr.Zero ? field : throw new InvalidOperationException($"field {name} missing");
    }

    // A field's il2cpp offset.
    private static int Offset(IntPtr field) => (int)IL2CPP.il2cpp_field_get_offset(field);

    // Address of the slot inside this ghost.
    private IntPtr Slot(AgentGhost ghost) => ghost.Pointer + state + pending;

    // Cross-checks the computed state address against interop reads of two neighbouring fields before anything is written.
    public bool Matches(AgentGhost ghost)
    {
        var copy = ghost.state;
        IntPtr expected = copy.personSchedule == null ? IntPtr.Zero : copy.personSchedule.Pointer;
        return Marshal.ReadInt32(ghost.Pointer + state + priority) == copy.CurrentPriorityIndex
            && Marshal.ReadIntPtr(ghost.Pointer + state + schedule) == expected;
    }

    // Whether any dialogue (the game's or this mod's) is pending for this ghost.
    public bool HasValue(AgentGhost ghost) => Marshal.ReadByte(Slot(ghost) + hasValue) != 0;

    // Whether the pending dialogue is the one this mod wrote (identified by its marker string object).
    public bool IsOurs(AgentGhost ghost, IntPtr marker) => HasValue(ghost) && Marshal.ReadIntPtr(Slot(ghost) + previous) == marker;

    // Sets the pending dialogue the way the game's dialogue-start listener does: speaker, no tree, marker, NPC transform.
    public void Write(AgentGhost ghost, IntPtr person, IntPtr marker, IntPtr npcTransform)
    {
        Set(ghost, character, person);
        Set(ghost, tree, IntPtr.Zero);
        Set(ghost, previous, marker);
        Set(ghost, transform, npcTransform);
        Marshal.WriteByte(Slot(ghost) + hasValue, 1);
    }

    // Clears the slot the way the game's dialogue-end listener does (all fields and the flag zeroed).
    public void Clear(AgentGhost ghost)
    {
        Marshal.WriteByte(Slot(ghost) + hasValue, 0);
        foreach (int field in new[] { character, tree, previous, transform }) Set(ghost, field, IntPtr.Zero);
    }

    // One reference field written through the GC write barrier, as compiled game code does.
    private void Set(AgentGhost ghost, int field, IntPtr value) => IL2CPP.il2cpp_gc_wbarrier_set_field(ghost.Pointer, Slot(ghost) + field, value);
}
