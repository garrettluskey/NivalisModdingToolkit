using Nivalis;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace NivalisModdingToolkit;

public sealed partial class SceneObjectEditorModule
{
    private int checkPhase;
    private float checkTimeScale;
    private float checkDeadline;
    private int checkPausePanels;
    private bool checkPointer;
    private bool checkInput;
    private readonly List<InputAction> checkActions = new();
    private GameObject? checkNative;
    private GameObject? checkBatchedCopy;
    private MeshRenderer? checkBatchedSource;
    private bool checkBatchedHidden;

    // Opt in with build.sh --verify-editor. Only temporary test objects are changed, never scene props or saves.
    private void CheckWhenReady()
    {
        if (checkPhase == 4 || services.InspectorOpen) return;
        try
        {
            if (checkPhase == 0)
            {
                // Model checks use temporary offscreen objects even during dialogue. Input checks
                // only run when unobscured; never dismiss a user's conversation to test the editor.
                checkInput = !input.Obscured();
                checkTimeScale = Time.timeScale;
                Singleton<UIManager>.InstanceExist(out var initialUi);
                checkPausePanels = initialUi._pauseTimePanels.Count;
                checkPointer = initialUi.IsPointerRequired;
                if (checkInput)
                {
                    foreach (var action in InputSystem.ListEnabledActions()) checkActions.Add(action);
                    input.Open();
                    RequireEditor(input.Active, "Input lease acquired");
                }
                checkPhase = 1;
                checkDeadline = Time.realtimeSinceStartup + 3;
                return;
            }
            if (checkPhase == 1)
            {
                if (Time.realtimeSinceStartup < checkDeadline) return;
                if (checkInput)
                {
                    RequireEditor(Singleton<UIManager>.InstanceExist(out var ui) && ui.IsPointerRequired, "Native cursor request active");
                    RequireEditor(input.PauseRegistered, "Native pause request registered and lock acquired");
                    RequireEditor(checkActions.All(action => !action.enabled), "Previously enabled game actions blocked");
                }
                var origin = Camera.main.transform.position + Vector3.up * 100;
                var cube = edits.Create(PrimitiveType.Cube, origin);
                RequireEditor(cube.activeInHierarchy, "Primitive placed");
                edits.Move(origin + Vector3.right);
                RequireEditor(Vector3.Distance(cube.transform.position, origin + Vector3.right) < 0.001f, "Object moved");
                edits.History.Undo();
                RequireEditor(Vector3.Distance(cube.transform.position, origin) < 0.001f, "Movement undone");
                var copy = edits.Copy();
                RequireEditor(copy != cube && edits.VisualFor(copy)!.Parts[0].Mesh == cube.GetComponent<MeshFilter>().sharedMesh, "Mesh copied independently");
                edits.Delete();
                RequireEditor(!copy.activeSelf, "Delete hides object reversibly");
                edits.History.Undo();
                RequireEditor(copy.activeSelf, "Delete undone");
                edits.Reset();
                RequireEditor(cube == null && copy == null, "Reset removes editor objects");
                // A primitive outside the owned set exercises native-object eligibility and rollback.
                checkNative = GameObject.CreatePrimitive(PrimitiveType.Cube);
                checkNative.transform.position = origin;
                var child = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                child.transform.SetParent(checkNative.transform, false);
                child.transform.localPosition = Vector3.right;
                var lod = checkNative.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.01f, new Renderer[] { checkNative.GetComponent<MeshRenderer>(), child.GetComponent<MeshRenderer>() }) });
                RequireEditor(edits.Rejection(checkNative) == null, "Unscripted native leaf eligible");
                edits.Selected = checkNative;
                edits.Move(origin + Vector3.forward);
                var replacement = edits.Selected!;
                RequireEditor(replacement != checkNative && edits.VisualFor(replacement)!.Parts.Count == 2, "Multi-mesh LOD prop replaced as a group");
                RequireEditor(checkNative.activeSelf && checkNative.GetComponent<MeshRenderer>().forceRenderingOff, "Original lifecycle preserved while hidden");
                edits.Delete();
                edits.Reset();
                RequireEditor(checkNative.activeSelf && !checkNative.GetComponent<MeshRenderer>().forceRenderingOff
                    && checkNative.GetComponent<Collider>().enabled && Vector3.Distance(checkNative.transform.position, origin) < 0.001f, "Native-like mesh fully restored");
                checkNative.AddComponent<Rigidbody>();
                RequireEditor(edits.Rejection(checkNative) != null, "Physical object protected");
                Object.DestroyImmediate(checkNative);
                // Copy a real batched decorative prop without modifying its source. Preview is collider-free.
                checkBatchedSource = Resources.FindObjectsOfTypeAll(Il2CppType.Of<MeshRenderer>()).Select(o => o.Cast<MeshRenderer>())
                    .Where(r => r.isPartOfStaticBatch && r.name.Contains("Crate", StringComparison.OrdinalIgnoreCase)
                        && edits.Rejection(r.gameObject) == null && r.bounds.size.magnitude < 4)
                    .OrderBy(r => Vector3.Distance(r.bounds.center, Camera.main.transform.position)).FirstOrDefault();
                if (checkBatchedSource == null) throw new InvalidOperationException("No loaded static-batched crate available for preview check.");
                checkBatchedHidden = checkBatchedSource.forceRenderingOff;
                edits.Selected = checkBatchedSource.gameObject;
                checkBatchedCopy = edits.Copy();
                var visual = edits.VisualFor(checkBatchedCopy)!;
                RequireEditor(visual.Parts[0].Submesh == checkBatchedSource.subMeshStartIndex, "Static batch submesh isolated");
                edits.Move((checkInput ? Camera.main.transform.position + Camera.main.transform.forward * 4 : origin)
                    - (edits.SelectionBounds.center - checkBatchedCopy.transform.position));
                foreach (var collider in checkBatchedCopy.GetComponentsInChildren<Collider>()) collider.enabled = false;
                CapturePropPreview(visual);
                log($"Scene editor batched preview: {checkBatchedSource.name}, submesh {visual.Parts[0].Submesh}, readable={visual.Parts[0].Mesh.isReadable}.");
                checkPhase = 2;
                checkDeadline = Time.realtimeSinceStartup + 5;
                return;
            }
            if (Time.realtimeSinceStartup < checkDeadline) return;
            if (checkPhase == 2)
            {
                RequireEditor(checkBatchedSource != null && checkBatchedSource.forceRenderingOff == checkBatchedHidden, "Real static source untouched");
                edits.Reset();
                RequireEditor(checkBatchedCopy == null, "Batched copy removed");
                input.Dispose();
                checkPhase = 3;
                checkDeadline = Time.realtimeSinceStartup + 1;
                return;
            }
            RequireEditor(checkActions.All(action => action.enabled), "Game actions restored");
            RequireEditor(Mathf.Abs(Time.timeScale - checkTimeScale) < 0.001f, "Native pause released");
            Singleton<UIManager>.InstanceExist(out var restoredUi);
            if (checkInput) RequireEditor(restoredUi._pauseTimePanels.Count == checkPausePanels && restoredUi.IsPointerRequired == checkPointer, "Native cursor/pause requests restored");
            RequireEditor(!input.Active && edits.History.Count == 0, "Session released cleanly");
            checkPhase = 4;
            log($"PASS Scene Object Editor live checks: grouped LOD props, unreadable static-batch copy, placement, move, delete, undo, source preservation, reset. Input lifecycle: {(checkInput ? "passed" : "skipped: gameplay obscured; source dialogue untouched")}.");
        }
        catch (Exception error)
        {
            checkPhase = 4;
            log("FAIL Scene Object Editor live checks: " + error);
            try { input.Dispose(); }
            finally { edits.Reset(); if (checkNative != null) Object.DestroyImmediate(checkNative); }
        }
    }
    private static void RequireEditor(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static void CapturePropPreview(PropVisual visual)
    {
        var cameraObject = new GameObject("Editor verification camera");
        RenderTexture? target = null;
        Texture2D? pixels = null;
        var previous = RenderTexture.active;
        try
        {
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.18f, 0.22f);
            camera.cullingMask = 1 << 31;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20;
            camera.transform.position = visual.Bounds.center + new Vector3(2, 1.5f, -3) * Mathf.Max(1, visual.Bounds.extents.magnitude);
            camera.transform.LookAt(visual.Bounds.center);
            target = new RenderTexture(512, 512, 24);
            camera.targetTexture = target;
            foreach (var part in visual.Parts)
                Graphics.DrawMesh(part.Mesh, visual.Root.transform.localToWorldMatrix * part.LocalMatrix,
                    part.Material, 31, camera, part.Submesh, part.Properties, part.Shadows, part.ReceiveShadows);
            camera.Render();
            RenderTexture.active = target;
            pixels = new Texture2D(512, 512, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(ToolkitPaths.Data, "editor-prop-preview.png"), ImageConversion.EncodeToPNG(pixels));
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(cameraObject);
            if (pixels != null) Object.DestroyImmediate(pixels);
            if (target != null) { target.Release(); Object.DestroyImmediate(target); }
        }
    }
}
