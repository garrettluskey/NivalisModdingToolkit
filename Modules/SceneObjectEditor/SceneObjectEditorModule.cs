using Nivalis;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using NivalisModdingToolkit;

// Order = -1: updates before Click-to-Hello reads the mouse (its pointer/pause request must already be in place).
// The id is the saved-settings key in modules.json; do not rename it.
[assembly: ToolkitModule("sceneeditor", "Scene Object Editor (F6)", ToolkitContract.Version, Order = -1)]

namespace NivalisModdingToolkit;

public sealed partial class SceneObjectEditorModule : IFeatureModule
{
    private ModuleServices services = null!;
    private Action<string> log = null!;
    private readonly EditorInput input = new();
    private readonly SceneEdits edits = new();
    private int scene;
    private string status = "Click an existing prop. Parent/Child adjusts the selected group.";
    private readonly List<GameObject> selectionChain = new();
    private Action? pending;
    private float step = 0.25f;
    private GUIStyle? label;
    private GUIStyle? buttonStyle;
    private readonly Rect panelRect = new(18, 18, 460, 448);

    public void Configure(ModuleServices services) => this.services = services;
    public void Initialize(Action<string> log, string? state)
    {
        this.log = log;
        scene = SceneManager.GetActiveScene().handle;
        log("Scene Object Editor ready. F6 opens the editor; session edits reset on disable/reload/scene change.");
    }
    public string? CaptureState() => null;

    public void Update()
    {
        try
        {
            int currentScene = SceneManager.GetActiveScene().handle;
            if (scene != currentScene)
            {
                pending = null;
                input.Dispose();
                edits.Reset();
                scene = currentScene;
            }
#if VERIFY_EDITOR
            InspectScene();
            CheckWhenReady();
#endif
            edits.Draw();
            if (input.Active && (services.OverlayOpen || input.Obscured())) { pending = null; input.Dispose(); }
            var keys = Keyboard.current;
            if (keys?.f6Key.wasPressedThisFrame == true)
            {
                pending = null;
                if (input.Active) input.Dispose();
                else if (!services.OverlayOpen) input.Open();
                return;
            }
            if (!input.Active) return;
            if (pending != null) { var action = pending; pending = null; action(); }
            if (!input.Active) return;
            if (edits.Selected != null && !SceneEdits.Loaded(edits.Selected)) edits.Selected = null;
            if (keys?.escapeKey.wasPressedThisFrame == true) { input.Dispose(); return; }
            if (keys != null)
            {
                bool control = keys.leftCtrlKey.isPressed || keys.rightCtrlKey.isPressed;
                if (keys.rightBracketKey.wasPressedThisFrame) CycleSelection(1);
                if (keys.leftBracketKey.wasPressedThisFrame) CycleSelection(-1);
                if (control && keys.zKey.wasPressedThisFrame) { edits.History.Undo(); status = "Undid the last edit."; }
                else if (control && keys.dKey.wasPressedThisFrame) { edits.Copy(); status = "Copied mesh; move or place it."; }
                else if (keys.deleteKey.wasPressedThisFrame) { edits.Delete(); status = "Hidden for this session. Ctrl+Z restores it."; }
                else if (keys.pKey.wasPressedThisFrame) PlaceAtPointer();
                else if (edits.Selected != null)
                {
                    var delta = Vector3.zero;
                    if (keys.leftArrowKey.wasPressedThisFrame) delta.x -= step;
                    if (keys.rightArrowKey.wasPressedThisFrame) delta.x += step;
                    if (keys.upArrowKey.wasPressedThisFrame) delta.z += step;
                    if (keys.downArrowKey.wasPressedThisFrame) delta.z -= step;
                    if (keys.pageUpKey.wasPressedThisFrame) delta.y += step;
                    if (keys.pageDownKey.wasPressedThisFrame) delta.y -= step;
                    if (delta.sqrMagnitude > 0) edits.Move(edits.Selected.transform.position + delta);
                }
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !OverPanel(mouse.position.ReadValue())) SelectAtPointer();
        }
        catch (Exception error)
        {
            status = error.Message;
            log("Scene editor: " + error);
            // Invalid edit requests stay visible; failures never strand gameplay input.
            try { input.Dispose(); }
            catch (Exception cleanup) { log("Scene editor input cleanup: " + cleanup); }
        }
    }

    private bool OverPanel(Vector2 screen) => panelRect.Contains(new Vector2(screen.x, Screen.height - screen.y));
    private Ray PointerRay()
    {
        var mouse = Mouse.current;
        var screen = mouse == null ? new Vector2(Screen.width / 2f, Screen.height / 2f) : mouse.position.ReadValue();
        return Camera.main.ScreenPointToRay(new Vector3(screen.x, screen.y, 0));
    }
    private void SelectAtPointer()
    {
        edits.Selected = null;
        selectionChain.Clear();
        var ray = PointerRay();
        var hit = Physics.RaycastAll(ray, 30, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.GetComponentInParent<PlayerCharacter>() == null).OrderBy(h => h.distance).FirstOrDefault();
        if (hit.collider != null)
        {
            var owned = edits.OwnedRoot(hit.collider.gameObject);
            if (owned != null) { edits.Selected = owned; status = "Selected " + owned.name; return; }
            AddSelectionChain(hit.collider.gameObject);
        }
        // Decorative meshes often have no collider, or share a parent collider with neighbouring props.
        if (selectionChain.Count == 0)
        {
            float distance = hit.collider == null ? 30 : hit.distance + 0.5f;
            MeshRenderer? nearest = null;
            foreach (var obj in Resources.FindObjectsOfTypeAll(Il2CppType.Of<MeshRenderer>()))
            {
                var renderer = obj.Cast<MeshRenderer>();
                if (!SceneEdits.Loaded(renderer.gameObject) || !renderer.gameObject.activeInHierarchy
                    || !renderer.enabled || renderer.forceRenderingOff) continue;
                if (renderer.bounds.IntersectRay(ray, out var d) && d >= 0 && d < distance)
                { distance = d; nearest = renderer; }
            }
            if (nearest != null) AddSelectionChain(nearest.gameObject);
        }
        if (selectionChain.Count == 0) { status = "No editable prop at pointer. Aim at a decorative mesh within 30 m."; return; }
        // LODGroup is the game's explicit grouping of a complete visual prop.
        edits.Selected = selectionChain.FirstOrDefault(o => o.GetComponent<LODGroup>() != null) ?? selectionChain[0];
        status = "Selected " + edits.Selected.name + ". [ / ] selects Child / Parent.";
    }
    private void AddSelectionChain(GameObject target)
    {
        for (var t = target.transform; t != null; t = t.parent)
        {
            if (t.gameObject.name.StartsWith("_", StringComparison.Ordinal)) break;
            if (edits.Rejection(t.gameObject) == null) selectionChain.Add(t.gameObject);
        }
    }
    private void CycleSelection(int direction)
    {
        int index = selectionChain.FindIndex(o => o == edits.Selected);
        if (index < 0) { status = "Click a scene prop to choose its parent or child."; return; }
        int next = index + direction;
        if (next < 0 || next >= selectionChain.Count) { status = "No further editable group in that direction."; return; }
        var target = selectionChain[next];
        var reason = edits.Rejection(target);
        if (reason != null) { status = reason; return; }
        edits.Selected = target;
        status = "Selected group: " + target.name;
    }
    private Vector3 PlacementPoint(bool pointer)
    {
        var camera = Camera.main;
        var ray = pointer ? PointerRay() : new Ray(camera.transform.position, camera.transform.forward);
        foreach (var hit in Physics.RaycastAll(ray, 30, ~0, QueryTriggerInteraction.Ignore).OrderBy(hit => hit.distance))
        {
            if ((edits.Selected != null && hit.transform.IsChildOf(edits.Selected.transform)) || hit.collider.GetComponentInParent<PlayerCharacter>() != null) continue;
            var extents = edits.Selected == null ? Vector3.one * 0.5f : edits.SelectionBounds.extents;
            float support = Mathf.Abs(hit.normal.x) * extents.x + Mathf.Abs(hit.normal.y) * extents.y + Mathf.Abs(hit.normal.z) * extents.z;
            var offset = edits.Selected == null ? Vector3.zero : edits.SelectionBounds.center - edits.Selected.transform.position;
            return hit.point + hit.normal * (support + 0.01f) - offset;
        }
        return ray.GetPoint(3);
    }
    private void PlaceAtPointer()
    {
        if (Mouse.current != null && OverPanel(Mouse.current.position.ReadValue())) { status = "Point outside the editor panel, then press P."; return; }
        edits.Move(PlacementPoint(true));
        status = "Placed at pointed surface (3 m ahead if no surface).";
    }

    public void OnGUI()
    {
        if (!input.Active) return;
        label ??= new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
        buttonStyle ??= new GUIStyle(GUI.skin.button) { fontSize = 15 };
        var previousColor = GUI.color;
        GUI.color = new Color(0.07f, 0.08f, 0.1f, 1);
        GUI.DrawTexture(panelRect, Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.Box(panelRect, "");
        GUI.Label(new Rect(30, 28, 430, 30), "Scene Object Editor — F6 / Esc to close", label);
        GUI.Label(new Rect(30, 60, 430, 45), "Session only. Reload, disable, scene change or Reset restores all edits.", label);
        GUI.Label(new Rect(30, 110, 430, 28), edits.Selected == null ? "No selection" : "Selected: " + edits.Selected.name, label);
        Button(30, 147, 135, "Place cube", () => { edits.Selected = null; edits.Create(PrimitiveType.Cube, PlacementPoint(false)); });
        Button(173, 147, 135, "Place sphere", () => { edits.Selected = null; edits.Create(PrimitiveType.Sphere, PlacementPoint(false)); });
        Button(316, 147, 145, "Undo (Ctrl+Z)", () => edits.History.Undo());
        bool enabled = GUI.enabled;
        GUI.enabled = edits.Selected != null;
        Button(30, 188, 135, "Copy (Ctrl+D)", () => edits.Copy());
        Button(173, 188, 135, "Delete", () => edits.Delete());
        Button(316, 188, 145, "Rotate 15°", () => edits.Rotate(15));
        GUI.enabled = enabled;
        Button(30, 229, 135, $"Step: {step:0.##} m", () => step = step == 0.25f ? 1 : step == 1 ? 0.05f : 0.25f);
        Button(173, 229, 135, "Reset session", () => { edits.Reset(); status = "All session edits restored."; });
        Button(316, 229, 145, "Close editor", () => input.Dispose());
        Button(30, 270, 135, "Child [", () => CycleSelection(-1));
        Button(173, 270, 135, "Parent ]", () => CycleSelection(1));
        GUI.Label(new Rect(30, 310, 430, 56), "Click: select prop   P: place at pointer\nArrows: world X/Z   Page Up/Down: height", label);
        GUI.Label(new Rect(30, 370, 430, 72), $"{edits.History.Count}/256 edits • {status}", label);
        DrawSelection();
    }
    private void Button(float x, float y, float width, string text, Action action)
    {
        if (GUI.Button(new Rect(x, y, width, 32), text, buttonStyle)) pending = action;
    }
    private void DrawSelection()
    {
        if (!SceneEdits.Loaded(edits.Selected) || !edits.Selected!.activeInHierarchy || Camera.main == null) return;
        var point = Camera.main.WorldToScreenPoint(edits.SelectionBounds.center);
        if (point.z <= 0) return;
        var previous = GUI.color;
        GUI.color = Color.yellow;
        GUI.Box(new Rect(point.x - 12, Screen.height - point.y - 12, 24, 24), "+");
        var bounds = edits.SelectionBounds;
        float left = Screen.width, top = Screen.height, right = 0, bottom = 0;
        bool inFront = true;
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            var corner = Camera.main.WorldToScreenPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
            if (corner.z <= 0) { inFront = false; continue; }
            left = Mathf.Min(left, corner.x); right = Mathf.Max(right, corner.x);
            top = Mathf.Min(top, Screen.height - corner.y); bottom = Mathf.Max(bottom, Screen.height - corner.y);
        }
        if (inFront)
        {
            GUI.DrawTexture(new Rect(left, top, right - left, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(left, bottom, right - left, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(left, top, 2, bottom - top), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(right, top, 2, bottom - top), Texture2D.whiteTexture);
        }
        GUI.color = previous;
    }
    public void Dispose()
    {
        pending = null;
        try { input.Dispose(); }
        finally { edits.Reset(); label = null; buttonStyle = null; }
    }
}
