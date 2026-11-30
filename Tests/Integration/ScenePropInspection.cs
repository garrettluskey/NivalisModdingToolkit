using BepInEx;
using Il2CppInterop.Runtime;
using Nivalis.UI.Concrete;
using System.Text.Json;
using UnityEngine;

namespace NivalisModdingToolkit;

public sealed partial class SceneObjectEditorModule
{
    private bool inspected;
    private void InspectScene()
    {
        if (inspected || Camera.main == null) return;
        inspected = true;
        object Describe(GameObject obj)
        {
            var chain = new List<object>();
            for (var parent = obj.transform; parent != null; parent = parent.parent)
                chain.Add(new { parent.name, Id = parent.GetInstanceID(), Children = parent.childCount,
                    Components = parent.GetComponents<Component>().Select(c => c.GetIl2CppType().FullName).ToArray() });
            var meshes = obj.GetComponentsInChildren<MeshRenderer>(true).Take(100).Select(r => new {
                r.name, Id = r.GetInstanceID(), r.enabled, r.isPartOfStaticBatch, r.subMeshStartIndex,
                Bounds = r.bounds.ToString(), Mesh = r.GetComponent<MeshFilter>()?.sharedMesh?.name,
                Readable = r.GetComponent<MeshFilter>()?.sharedMesh?.isReadable,
                Submeshes = r.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount });
            return new { obj.name, Id = obj.GetInstanceID(), Chain = chain, Meshes = meshes.ToArray() };
        }
        var camera = Camera.main;
        var hits = Physics.RaycastAll(new Ray(camera.transform.position, camera.transform.forward), 30, ~0, QueryTriggerInteraction.Ignore)
            .OrderBy(h => h.distance).Select(h => new { h.distance, Object = Describe(h.collider.gameObject) }).ToArray();
        var nearby = Resources.FindObjectsOfTypeAll(Il2CppType.Of<MeshRenderer>()).Select(o => o.Cast<MeshRenderer>())
            .Where(r => SceneEdits.Loaded(r.gameObject) && r.gameObject.activeInHierarchy && Vector3.Distance(r.bounds.center, camera.transform.position) < 10)
            .OrderBy(r => Vector3.Distance(r.bounds.center, camera.transform.position)).Take(100).Select(r => Describe(r.gameObject)).ToArray();
        var settings = Resources.FindObjectsOfTypeAll(Il2CppType.Of<SettingsPanel>()).Select(o => o.Cast<SettingsPanel>())
            .Select(p => new { p.name, p.IsVisible, p._isVisible, p.gameObject.activeInHierarchy, p.gameObject.activeSelf,
                Alpha = p._canvasGroup?.alpha, Scene = p.gameObject.scene.name }).ToArray();
        File.WriteAllText(Path.Combine(ToolkitPaths.Data, "editor-inspection.json"),
            JsonSerializer.Serialize(new { Camera = camera.transform.position.ToString(), Hits = hits, Nearby = nearby, Settings = settings }, new JsonSerializerOptions { WriteIndented = true }));
        log("Scene prop inspection written (read-only).");
    }
}
