using Nivalis;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NpcInspector;

// Uses the game's overhead dialogue display; owns no native components or callbacks.
internal sealed class ClickGreeting : IDisposable
{
    private const float Range = 8f;
    private readonly Action<string> log;
    private Character? speaker;
    private CharacterNameDisplay? display;
    private float expires;

    public ClickGreeting(Action<string> log) => this.log = log;

    public void Update(bool inspectorOpen)
    {
        if (display != null && (Time.unscaledTime >= expires || speaker == null ||
            !speaker.gameObject.activeInHierarchy || InConversation(speaker))) Clear();

        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
        if (inspectorOpen || Time.timeScale == 0) return;
        if (Singleton<UIManager>.InstanceExist(out var ui) && ui.IsPointerRequired)
            return;
        var camera = Camera.main;
        if (camera == null) return;
        Vector2 screen = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width / 2f, Screen.height / 2f)
            : mouse.position.ReadValue();
        var ray = camera.ScreenPointToRay(new Vector3(screen.x, screen.y, 0));
        Character? nearest = null;
        float nearestDistance = Range;
        foreach (var npc in Character.instances)
        {
            if (npc == null || !npc.gameObject.activeInHierarchy ||
                !npc.gameObject.scene.IsValid() || !npc.gameObject.scene.isLoaded) continue;
            if (npc.Vendor != null || npc.PooledVendor != null) continue;
            var nameDisplay = npc.NameDisplay;
            if (nameDisplay == null) continue;
            if (nameDisplay.hasStory) continue;
            if (InConversation(npc)) continue;
            var head = npc.Communication == null ? null : npc.Communication.Head;
            if (head == null) continue;
            // Crowd LODs need not have a collider. Pick an upright body-sized volume without adding one.
            var feet = npc.transform.position;
            var top = head.position + Vector3.up * 0.18f;
            var bounds = new Bounds((feet + top) * 0.5f,
                new Vector3(0.65f, Mathf.Max(0.65f, top.y - feet.y), 0.65f));
            if (!bounds.IntersectRay(ray, out float distance) || distance >= nearestDistance) continue;
            if (Blocked(ray, distance, npc)) continue;
            nearest = npc;
            nearestDistance = distance;
        }
        if (nearest == null) return;
        Clear();
        speaker = nearest;
        display = nearest.NameDisplay;
        display.UpdateDialogueDisplay(true, "Hello");
        expires = Time.unscaledTime + 3f;
        log($"Hello above {nearest.name} (#{nearest.GetInstanceID()}, {nearest.Type}).");
    }

    private static bool InConversation(Character npc) => npc.Communication != null &&
        (npc.Communication.IsConversation || npc.Communication.IsPlayerDialogue);

    private static bool Blocked(Ray ray, float distance, Character npc)
    {
        foreach (var hit in Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            var transform = hit.transform;
            if (transform == null || transform.IsChildOf(npc.transform) ||
                transform.GetComponentInParent<PlayerCharacter>() != null) continue;
            return true;
        }
        return false;
    }

    private void Clear()
    {
        // If ambient dialogue took over, its text and lifetime belong to the game.
        if (display != null && (speaker == null || !InConversation(speaker)))
        {
            var bubble = display._uiDialogueInstance;
            if (bubble != null && bubble.nameText != null && bubble.nameText.text == "Hello")
                display.UpdateDialogueDisplay(false, "");
        }
        display = null;
        speaker = null;
    }

    public void Dispose() => Clear();
}
