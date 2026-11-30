using Nivalis;
using Nivalis.Dialogue;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Character = Nivalis.Character;

namespace NivalisModdingToolkit;

internal sealed class DebugAutomation
{
    private string? snapshot;
    private int scene;
    private PlayerCharacter? observedPlayer;
    private IntPtr observedStep;
    private bool observedOpen;
    private readonly Dictionary<int, StartDialogueInteraction> targets = new();

    public object Capture()
    {
        snapshot = Guid.NewGuid().ToString("N");
        scene = SceneManager.GetActiveScene().handle;
        var player = Player();
        observedPlayer = player?.Character;
        var ui = DialogueUI._instance;
        observedOpen = ui != null && ui._isOpen;
        observedStep = observedOpen ? ui!._currentStepData?.Pointer ?? IntPtr.Zero : IntPtr.Zero;
        targets.Clear();
        var npcs = new List<object>();
        if (Character.instances != null)
            foreach (var npc in Character.instances)
            {
                if (npc == null || !Loaded(npc)) continue;
                var interaction = npc.DialogueInteraction;
                if (!CanStart(interaction)) continue;
                int id = npc.GetInstanceID();
                targets[id] = interaction!;
                npcs.Add(new { CharacterId = id, Name = npc.name, Position = Position(npc.transform.position) });
            }
        return new { SnapshotId = snapshot, Scene = SceneManager.GetActiveScene().name,
            PlayerAvailable = observedPlayer != null && Loaded(observedPlayer),
            PlayerPosition = observedPlayer == null ? null : Position(observedPlayer.transform.position),
            DialogueOpen = observedOpen, DialogueTargets = npcs };
    }

    public object Execute(DebugCommand command)
    {
        if (snapshot != command.Snapshot || scene != SceneManager.GetActiveScene().handle)
            throw new ApiFailure(409, "Debug snapshot is stale. Read GET /debug again.");
        snapshot = null; // One attempt per observation, including rejected attempts.
        var player = Player();
        var character = player?.Character;
        if (character == null || character != observedPlayer || !Loaded(character))
            throw new ApiFailure(409, "The observed player is no longer available.");
        var ui = DialogueUI._instance;
        bool open = ui != null && ui._isOpen;
        var step = open ? ui!._currentStepData?.Pointer ?? IntPtr.Zero : IntPtr.Zero;
        if (open != observedOpen || step != observedStep)
            throw new ApiFailure(409, "Dialogue changed. Read GET /debug and /dialogue/current again.");
        if (command.Action == "teleport")
        {
            if (open || character.DrivenBoat != null || character.Controller == null)
                throw new ApiFailure(409, "Teleport requires an on-foot player outside dialogue.");
            character.Controller.StopMovement();
            character.Controller.TeleportPlayer(new Vector3(command.X, command.Y, command.Z), character.transform.rotation, false);
            return new { Status = "ok", command.Action, Position = Position(character.transform.position) };
        }
        if (command.Action == "start-dialogue")
        {
            if (open) throw new ApiFailure(409, "A dialogue is already open.");
            if (!targets.TryGetValue(command.CharacterId, out var target) || !CanStart(target))
                throw new ApiFailure(409, "NPC no longer has an available dialogue interaction. Read GET /debug again.");
            target.StartDialogue(player!);
            return new { Status = "requested", command.Action, command.CharacterId };
        }
        if (!open || !ui!._isVisible || !Loaded(ui)) throw new ApiFailure(409, "No visible dialogue is open.");
        Button? button = null;
        if (command.Action == "choose-dialogue")
        {
            var choices = ui._currentStepData?.Choices;
            if (choices == null || command.Choice >= choices.Count || choices[command.Choice] == null || !choices[command.Choice].Enabled)
                throw new ApiFailure(409, "Choice is unavailable or disabled.");
            if (ui._choiceInstances != null)
                foreach (var choice in ui._choiceInstances)
                    if (choice != null && choice._choiceIndex == command.Choice && Loaded(choice)) { button = choice.button; break; }
        }
        else button = ui.fullScreenButton;
        if (button == null || !Loaded(button) || !button.isActiveAndEnabled || !button.IsInteractable()
            || MenuAutomation.PointerPoint(button) == null)
            throw new ApiFailure(409, "Dialogue control is not ready. Read the dialogue state again.");
        button.onClick.Invoke();
        return new { Status = "requested", command.Action };
    }

    private static PlayerManager.Player? Player() => Singleton<PlayerManager>.InstanceExist(out var manager) ? manager.LocalPlayer : null;
    private static bool CanStart(StartDialogueInteraction? target) => target != null && Loaded(target)
        && target.isActiveAndEnabled && !target.dialogueInProgress
        && target.currentDialogueTree?.Value != null && target.CanInteract();
    private static bool Loaded(Component component) => component.gameObject.scene.IsValid() && component.gameObject.scene.isLoaded && component.gameObject.activeInHierarchy;
    private static object Position(Vector3 point) => new { X = point.x, Y = point.y, Z = point.z };
}
