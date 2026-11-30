using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NivalisModdingToolkit;

internal sealed class SceneEdits
{
    public readonly EditHistory History = new();
    private readonly HashSet<int> owned = new();
    private readonly Dictionary<int, PropVisual> visuals = new();
    private readonly List<GameObject> hiddenRoots = new();
    public GameObject? Selected { get; set; }
    internal PropVisual? VisualFor(GameObject obj) => visuals.GetValueOrDefault(obj.GetInstanceID());
    public static bool Loaded(GameObject? obj) => obj != null && obj.scene.IsValid() && obj.scene.isLoaded;
    public GameObject? OwnedRoot(GameObject obj)
    {
        for (var t = obj.transform; t != null; t = t.parent)
            if (owned.Contains(t.gameObject.GetInstanceID())) return t.gameObject;
        return null;
    }
    public string? Rejection(GameObject? obj)
    {
        if (!Loaded(obj) || !obj!.activeInHierarchy) return "Object is no longer active in a loaded scene.";
        if (owned.Contains(obj.GetInstanceID())) return null;
        foreach (var hidden in hiddenRoots)
            if (hidden != null && (hidden.transform.IsChildOf(obj.transform) || obj.transform.IsChildOf(hidden.transform)))
                return "This group overlaps an earlier edit. Undo it before selecting its parent.";
        if (obj.GetComponentInParent<Nivalis.Character>() != null || obj.GetComponentInParent<Nivalis.PlayerCharacter>() != null
            || obj.GetComponentInParent<Rigidbody>() != null || obj.GetComponentInParent<Animator>() != null)
            return "Characters and player hierarchies are protected.";
        var nodes = obj.GetComponentsInChildren<Transform>(true);
        if (nodes.Length > 256) return "Select a smaller prop group (256 transforms maximum).";
        var renderers = obj.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0 || renderers.Length > 128) return "Select a prop containing 1–128 mesh renderers.";
        if (BoundsOf(obj).size.magnitude > 30) return "Select a smaller prop group (30 m bounds maximum).";
        // Scene/streaming ancestors do not make every child prop interactive. LOD groups are visual.
        foreach (var node in nodes)
        foreach (var component in node.GetComponents<Component>())
        {
            if (component.TryCast<MonoBehaviour>() != null || component.TryCast<Rigidbody>() != null
                || component.TryCast<Animator>() != null || component.TryCast<SkinnedMeshRenderer>() != null
                || component.TryCast<Camera>() != null)
                return $"Gameplay/dynamic component: {component.GetIl2CppType().Name}. Select a mesh child instead.";
        }
        return null;
    }
    public static Bounds BoundsOf(GameObject obj)
    {
        var renderers = obj.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) return new Bounds(obj.transform.position, Vector3.zero);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
    public Bounds SelectionBounds => Selected != null && visuals.TryGetValue(Selected.GetInstanceID(), out var visual)
        ? visual.Bounds : Selected == null ? new Bounds() : BoundsOf(Selected);
    public void Draw() { foreach (var visual in visuals.Values) visual.Draw(); }

    public GameObject Create(PrimitiveType type, Vector3 position)
    {
        GameObject? created = null;
        History.Apply(() =>
        {
            created = GameObject.CreatePrimitive(type);
            created.name = "Editor " + type;
            created.transform.position = position;
            owned.Add(created.GetInstanceID());
            Selected = created;
            Physics.SyncTransforms();
        }, () => Remove(created));
        return created!;
    }
    private GameObject MakeCopy(GameObject source)
    {
        var copy = new GameObject(source.name + " (editor copy)");
        copy.SetActive(false);
        try
        {
            SceneManager.MoveGameObjectToScene(copy, source.scene);
            copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            copy.transform.localScale = source.transform.lossyScale;
            var visual = visuals.TryGetValue(source.GetInstanceID(), out var existing)
                ? new PropVisual(copy, existing) : new PropVisual(copy, source);
            CopyColliders(source.transform, copy.transform);
            if (copy.GetComponentsInChildren<Collider>(true).Length == 0)
            {
                var box = copy.AddComponent<BoxCollider>();
                box.center = visual.LocalBounds.center;
                box.size = visual.LocalBounds.size;
            }
            visuals.Add(copy.GetInstanceID(), visual);
            owned.Add(copy.GetInstanceID());
            copy.SetActive(true);
            Physics.SyncTransforms();
            return copy;
        }
        catch { Object.DestroyImmediate(copy); throw; }
    }
    private static void CopyColliders(Transform source, Transform target)
    {
        target.gameObject.layer = source.gameObject.layer;
        foreach (var collider in source.GetComponents<Collider>())
        {
            if (!collider.enabled || collider.isTrigger) continue;
            Collider? created = null;
            if (collider.TryCast<BoxCollider>() is { } box)
            { var c = target.gameObject.AddComponent<BoxCollider>(); c.center = box.center; c.size = box.size; created = c; }
            else if (collider.TryCast<SphereCollider>() is { } sphere)
            { var c = target.gameObject.AddComponent<SphereCollider>(); c.center = sphere.center; c.radius = sphere.radius; created = c; }
            else if (collider.TryCast<CapsuleCollider>() is { } capsule)
            { var c = target.gameObject.AddComponent<CapsuleCollider>(); c.center = capsule.center; c.radius = capsule.radius; c.height = capsule.height; c.direction = capsule.direction; created = c; }
            else if (collider.TryCast<MeshCollider>() is { } mesh)
            { var c = target.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mesh.sharedMesh; c.convex = mesh.convex; created = c; }
            if (created != null) created.sharedMaterial = collider.sharedMaterial;
        }
        for (int i = 0; i < source.childCount; i++)
        {
            var from = source.GetChild(i);
            if (!from.gameObject.activeSelf) continue;
            var child = new GameObject(from.name);
            child.transform.SetParent(target, false);
            child.transform.localPosition = from.localPosition;
            child.transform.localRotation = from.localRotation;
            child.transform.localScale = from.localScale;
            CopyColliders(from, child.transform);
        }
    }
    public GameObject Copy()
    {
        var source = RequireSelection();
        GameObject? copy = null;
        History.Apply(() => { copy = MakeCopy(source); copy.transform.position += Vector3.right * 0.5f; Selected = copy; Physics.SyncTransforms(); }, () => Remove(copy));
        return copy!;
    }
    private (Action Hide, Action Restore) Visibility(GameObject source)
    {
        var renderers = source.GetComponentsInChildren<Renderer>(true).Select(r => (Renderer: r, Hidden: r.forceRenderingOff)).ToArray();
        var colliders = source.GetComponentsInChildren<Collider>(true).Select(c => (Collider: c, Enabled: c.enabled)).ToArray();
        return (() =>
        {
            hiddenRoots.Add(source);
            foreach (var (r, _) in renderers) if (r != null) r.forceRenderingOff = true;
            foreach (var (c, _) in colliders) if (c != null) c.enabled = false;
            Physics.SyncTransforms();
        }, () =>
        {
            hiddenRoots.Remove(source);
            foreach (var (r, hidden) in renderers) if (r != null) r.forceRenderingOff = hidden;
            foreach (var (c, enabled) in colliders) if (c != null) c.enabled = enabled;
            Physics.SyncTransforms();
        });
    }
    private void TransformSelection(Action<GameObject> change)
    {
        var target = RequireSelection();
        if (owned.Contains(target.GetInstanceID()))
        {
            var position = target.transform.localPosition;
            var rotation = target.transform.localRotation;
            History.Apply(() => { change(target); Physics.SyncTransforms(); }, () =>
            {
                if (Loaded(target)) { target.transform.localPosition = position; target.transform.localRotation = rotation; Physics.SyncTransforms(); }
            });
            return;
        }
        GameObject? replacement = null;
        var visibility = Visibility(target);
        History.Apply(() =>
        {
            replacement = MakeCopy(target);
            visibility.Hide();
            change(replacement);
            Selected = replacement;
            Physics.SyncTransforms();
        }, () =>
        {
            visibility.Restore();
            Remove(replacement);
            Selected = Loaded(target) ? target : null;
        });
    }
    public void Move(Vector3 position) => TransformSelection(target => target.transform.position = position);
    public void Rotate(float degrees) => TransformSelection(target => target.transform.Rotate(Vector3.up, degrees, Space.World));
    public void Delete()
    {
        var target = RequireSelection();
        if (owned.Contains(target.GetInstanceID()))
            History.Apply(() => target.SetActive(false), () => { if (Loaded(target)) target.SetActive(true); });
        else
        {
            var visibility = Visibility(target);
            History.Apply(visibility.Hide, visibility.Restore);
        }
        Selected = null;
    }
    public void Reset()
    {
        try { History.Reset(); }
        finally { Selected = null; owned.Clear(); visuals.Clear(); hiddenRoots.Clear(); }
    }
    private GameObject RequireSelection()
    {
        var reason = Rejection(Selected);
        if (reason != null) throw new InvalidOperationException(reason);
        return Selected!;
    }
    private void Remove(GameObject? obj)
    {
        if (obj == null) return;
        owned.Remove(obj.GetInstanceID());
        visuals.Remove(obj.GetInstanceID());
        if (Selected == obj) Selected = null;
        Object.DestroyImmediate(obj);
    }
}
