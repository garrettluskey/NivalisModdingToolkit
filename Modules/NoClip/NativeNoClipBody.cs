using Il2CppInterop.Runtime;
using Nivalis;
using Nivalis.Dialogue;

namespace NivalisModdingToolkit;

// Drives the game's own developer NoClip state (CharacterController off, free camera-relative movement, E/Q vertical)
// and the PreventSaving override DialogueUI uses; nothing else on the player is touched.
internal sealed class NativeNoClipBody : INoClipBody
{
    private Il2CppSystem.Object? owner; // il2cpp string naming this mod as the save-lock owner
    private OverrideableBool.OverrideLock? saveLock;

    public IntPtr Controller => Current()?.Pointer ?? IntPtr.Zero;

    public string? Refusal
    {
        get
        {
            var ui = DialogueUI._instance;
            if (ui != null && ui._isOpen) return "dialogue is open";
            return Player()?.DrivenBoat != null ? "driving a boat" : null;
        }
    }

    public bool Flying => Current()?.State == PlayerCharacterController.ControllerState.NoClip;

    // Uses the native State setter, which also toggles the CharacterController and its nav-mesh binding.
    public void SetFlying(bool on)
    {
        var controller = Current() ?? throw new InvalidOperationException("No player controller.");
        controller.StopMovement();
        controller.State = on ? PlayerCharacterController.ControllerState.NoClip : PlayerCharacterController.ControllerState.Normal;
    }

    // Takes the same PreventSaving override DialogueUI takes while it is open.
    public bool LockSaving()
    {
        if (saveLock != null) return true;
        if (!Singleton<PlayerInputManager>.InstanceExist(out var input) || input.PreventSaving == null) return false;
        owner ??= new Il2CppSystem.Object(IL2CPP.ManagedStringToIl2Cpp("nivalis-modding-toolkit:no-clip"));
        saveLock = input.PreventSaving.Override(owner);
        return saveLock != null;
    }

    // Releases the override; the lock object stays valid even if the input manager was replaced.
    public void UnlockSaving()
    {
        try { saveLock?.Release(); }
        finally { saveLock = null; }
    }

    // The local player's character when it is loaded and on foot.
    private static PlayerCharacter? Player()
    {
        if (!Singleton<PlayerManager>.InstanceExist(out var manager)) return null;
        var character = manager.LocalPlayer?.Character;
        return character != null && character.gameObject.activeInHierarchy ? character : null;
    }

    // The local player's movement controller, if any.
    private static PlayerCharacterController? Current()
    {
        var controller = Player()?.Controller;
        return controller != null ? controller : null;
    }
}
