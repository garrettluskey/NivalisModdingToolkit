using Nivalis;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NivalisModdingToolkit;

// Finds the eligible crowd character under the cursor (or screen centre when mouse-look is locked).
internal static class NpcPicker
{
    // Why player interaction is currently suppressed (dialogue, an open module overlay, pause, menus/editor pointer), or null.
    public static string? Suppression(bool overlayOpen)
    {
        if (DialogueOpen()) return "dialogue";
        if (overlayOpen) return "overlay-open";
        if (Time.timeScale == 0) return "paused";
        if (Singleton<UIManager>.InstanceExist(out var ui) && ui.IsPointerRequired) return "menu-or-dialogue";
        return null;
    }

    // The player's native dialogue is open; quest lines must never compete with it.
    public static bool DialogueOpen()
    {
        var ui = Nivalis.Dialogue.DialogueUI._instance;
        return ui != null && ui._isOpen;
    }

    // Nearest unblocked eligible character whose body volume the pointer ray hits within range.
    public static Character? Pick(float range)
    {
        var camera = Camera.main;
        var mouse = Mouse.current;
        if (camera == null || mouse == null) return null;
        Vector2 screen = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width / 2f, Screen.height / 2f)
            : mouse.position.ReadValue();
        var ray = camera.ScreenPointToRay(new Vector3(screen.x, screen.y, 0));
        Character? nearest = null;
        float nearestDistance = range;
        foreach (var npc in Character.instances)
        {
            if (!Clickable(npc)) continue;
            // Crowd LODs need not have a collider. Pick an upright body-sized volume without adding one.
            var feet = npc.transform.position;
            var top = npc.Communication.Head.position + Vector3.up * 0.18f;
            var bounds = new Bounds((feet + top) * 0.5f, new Vector3(0.65f, Mathf.Max(0.65f, top.y - feet.y), 0.65f));
            if (!bounds.IntersectRay(ray, out float distance) || distance >= nearestDistance) continue;
            if (Blocked(ray, distance, npc)) continue;
            nearest = npc;
            nearestDistance = distance;
        }
        return nearest;
    }

    // Loaded, active, and passes the full crowd rule, including "working"; gates the overhead Hello.
    public static bool Eligible(Character? npc) => Rejection(npc, checkWorking: true) == null;

    // Click target rule: like Eligible but allows on-shift characters, who may still be quest roles (dialogue menu).
    public static bool Clickable(Character? npc) => Rejection(npc, checkWorking: false) == null;

    // Why the character is not a valid target, or null; on-shift is only checked when requested.
    private static string? Rejection(Character? npc, bool checkWorking)
    {
        if (npc == null || !npc.gameObject.activeInHierarchy || !npc.gameObject.scene.IsValid() || !npc.gameObject.scene.isLoaded) return "unloaded";
        var display = npc.NameDisplay;
        var head = npc.Communication == null ? null : npc.Communication.Head;
        bool working = checkWorking && display != null && display.IsWorking();
        return CrowdEligibility.Rejection(display != null, display != null && display.hasStory,
            npc.Vendor != null || npc.PooledVendor != null, InConversation(npc), head != null, working);
    }

    // Ambient conversation or player dialogue owns the character's speech.
    public static bool InConversation(Character npc) => npc.Communication != null &&
        (npc.Communication.IsConversation || npc.Communication.IsPlayerDialogue);

    // A solid collider (other than the NPC or the player) lies between the camera and the hit.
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
}
