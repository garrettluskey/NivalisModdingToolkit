using Il2CppInterop.Runtime;
using Nivalis;
using Nivalis.UI.Concrete;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NivalisModdingToolkit;

internal sealed class MenuAutomation
{
    private readonly Dictionary<int, Selectable> observed = new();
    private string? snapshotId;
    private int sceneHandle;
    private GameObject? selectedAtCapture;

    public object Capture()
    {
        observed.Clear();
        snapshotId = Guid.NewGuid().ToString("N");
        sceneHandle = SceneManager.GetActiveScene().handle;
        var controls = new List<object>();
        var selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
        selectedAtCapture = selected;
        foreach (var control in Selectable.allSelectablesArray)
        {
            if (!IsVisible(control)) continue;
            int id = control.GetInstanceID();
            observed.Add(id, control);
            var bounds = Bounds(control.transform.Cast<RectTransform>());
            var point = PointerPoint(control);
            controls.Add(new
            {
                Id = id, Name = control.name, Type = control.GetIl2CppType().Name,
                Label = string.Join(" | ", control.GetComponentsInChildren<TMP_Text>()
                    .Select(text => text.text).Where(text => !string.IsNullOrWhiteSpace(text)).Distinct()),
                Selected = control.gameObject == selected, Interactable = control.IsInteractable(),
                IsOn = control.TryCast<Toggle>() is Toggle toggle ? (bool?)toggle.isOn : null,
                Bounds = bounds, CanSelect = point.HasValue,
                CanClick = point.HasValue && ExecuteEvents.GetEventHandler<IPointerClickHandler>(control.gameObject) == control.gameObject,
                ClickPoint = point.HasValue ? new { X = point.Value.x, Y = Screen.height - point.Value.y } : null
            });
        }
        var panels = Resources.FindObjectsOfTypeAll(Il2CppType.Of<UIPanel>())
            .Select(obj => obj.Cast<UIPanel>())
            .Where(panel => panel.gameObject.scene.IsValid() && panel.gameObject.scene.isLoaded
                && panel.gameObject.activeInHierarchy && panel.IsVisible && GroupsAllow(panel.transform, pointer: false))
            .Select(panel => new { Name = panel.name, Type = panel.GetIl2CppType().Name }).ToArray();
        return new { SnapshotId = snapshotId, ScreenWidth = Screen.width, ScreenHeight = Screen.height,
            CoordinateOrigin = "top-left", Panels = panels, Controls = controls };
    }

    public object Execute(UiCommand command)
    {
        if (snapshotId != command.Snapshot || sceneHandle != SceneManager.GetActiveScene().handle)
            throw new ApiFailure(409, "UI snapshot is stale. Read GET /ui again before acting.");
        // Each observation authorizes one attempt. A lost HTTP reply must not duplicate a click.
        snapshotId = null;
        try
        {
            if (command.Action is "open-settings" or "close-settings")
            {
                var settings = Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingsPanel>())
                    .Select(obj => obj.Cast<SettingsPanel>())
                    .Where(panel => panel.gameObject.scene.IsValid() && panel.gameObject.scene.isLoaded).ToArray();
                if (settings.Length != 1) throw new ApiFailure(409, "A unique Settings panel is not available in this scene.");
                if (command.Action == "open-settings") { if (!settings[0].IsVisible) settings[0].Show(); }
                else if (settings[0].IsVisible) settings[0].OnClose();
                return new { Status = "ok", command.Action };
            }

            var events = EventSystem.current;
            if (events == null) throw new ApiFailure(409, "No UI event system is available.");
            if (command.Action is "click" or "select")
            {
                if (!observed.TryGetValue(command.Id!.Value, out var control) || !IsVisible(control) || !control.IsInteractable())
                    throw new ApiFailure(409, "Control is no longer visible and interactable. Read GET /ui again.");
                var point = PointerPoint(control);
                if (point == null) throw new ApiFailure(409, "Control is blocked or not ready for pointer input.");
                if (command.Action == "click" && ExecuteEvents.GetEventHandler<IPointerClickHandler>(control.gameObject) != control.gameObject)
                    throw new ApiFailure(409, "Control does not handle pointer clicks. Use select and directional navigation.");
                events.SetSelectedGameObject(control.gameObject);
                if (command.Action == "click")
                {
                    var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left, position = point.Value };
                    ExecuteEvents.Execute<IPointerClickHandler>(control.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                }
            }
            else
            {
                var selected = events.currentSelectedGameObject;
                if (selected != selectedAtCapture) throw new ApiFailure(409, "Selection changed after the snapshot. Read GET /ui again.");
                var control = selected == null ? null : selected.GetComponent<Selectable>();
                if (control == null || !IsVisible(control) || !control.IsInteractable() || PointerPoint(control) == null)
                    throw new ApiFailure(409, "Select a visible, unblocked control first.");
                bool handled;
                if (command.Action == "move")
                {
                    var (direction, vector) = command.Direction switch
                    {
                        "up" => (MoveDirection.Up, Vector2.up), "down" => (MoveDirection.Down, Vector2.down),
                        "left" => (MoveDirection.Left, Vector2.left), _ => (MoveDirection.Right, Vector2.right)
                    };
                    var move = new AxisEventData(events) { moveDir = direction, moveVector = vector };
                    handled = ExecuteEvents.Execute<IMoveHandler>(selected, move, ExecuteEvents.moveHandler);
                    var destination = events.currentSelectedGameObject;
                    var next = destination == null ? null : destination.GetComponent<Selectable>();
                    if (next == null || !IsVisible(next) || PointerPoint(next) == null)
                    {
                        events.SetSelectedGameObject(selected);
                        throw new ApiFailure(409, "Native navigation targeted a blocked control. Focus was restored; use select with a visible control id.");
                    }
                }
                else if (command.Action == "submit")
                    handled = ExecuteEvents.Execute<ISubmitHandler>(selected, new BaseEventData(events), ExecuteEvents.submitHandler);
                else
                    handled = ExecuteEvents.ExecuteHierarchy<ICancelHandler>(selected, new BaseEventData(events), ExecuteEvents.cancelHandler) != null;
                if (!handled) throw new ApiFailure(409, "The selected control does not handle this navigation event.");
            }
            return new { Status = "ok", command.Action };
        }
        finally { observed.Clear(); selectedAtCapture = null; }
    }

    private static bool IsVisible(Selectable control)
    {
        if (control == null || !control.IsActive() || !control.gameObject.scene.IsValid()) return false;
        if (control.targetGraphic != null && control.targetGraphic.canvasRenderer.cull) return false;
        if (!GroupsAllow(control.transform, pointer: false)) return false;
        var canvas = control.GetComponentInParent<Canvas>();
        if (canvas == null || !canvas.isActiveAndEnabled) return false;
        var bounds = Bounds(control.transform.Cast<RectTransform>());
        return bounds.Width > 0 && bounds.Height > 0 && bounds.X < Screen.width && bounds.Y < Screen.height
            && bounds.X + bounds.Width > 0 && bounds.Y + bounds.Height > 0;
    }

    private static bool GroupsAllow(Transform transform, bool pointer)
    {
        for (var current = transform; current != null; current = current.parent)
        {
            bool ignoreParents = false;
            foreach (var group in current.GetComponents<CanvasGroup>())
            {
                if (!group.enabled) continue;
                if (group.alpha < (pointer ? 0.99f : 0.01f) || (pointer && (!group.interactable || !group.blocksRaycasts))) return false;
                ignoreParents |= group.ignoreParentGroups;
            }
            if (ignoreParents) break;
        }
        return true;
    }

    internal static Vector2? PointerPoint(Selectable control)
    {
        if (EventSystem.current == null || !control.IsInteractable() || !GroupsAllow(control.transform, pointer: true)) return null;
        var graphic = control.TryCast<Toggle>()?.graphic ?? control.targetGraphic;
        var rect = graphic == null ? control.transform.Cast<RectTransform>() : graphic.rectTransform;
        var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        var point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
        var pointer = new PointerEventData(EventSystem.current) { position = point };
        var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        if (hits.Count == 0 || hits[0].gameObject.GetComponentInParent<Selectable>() != control) return null;
        return point;
    }

    private static UiBounds Bounds(RectTransform rect)
    {
        var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
        rect.GetWorldCorners(corners);
        var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        var points = corners.Select(point => RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, point)).ToArray();
        float left = points.Min(point => point.x), right = points.Max(point => point.x);
        float bottom = points.Min(point => point.y), top = points.Max(point => point.y);
        return new(left, Screen.height - top, right - left, top - bottom);
    }

    private sealed record UiBounds(float X, float Y, float Width, float Height);
}
