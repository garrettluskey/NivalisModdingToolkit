using UnityEngine;
using UnityEngine.Rendering;

namespace NivalisModdingToolkit;

// Static batches may be CPU-unreadable. Draw their existing GPU submeshes independently.
internal sealed class PropVisual
{
    internal sealed record Part(Mesh Mesh, Material Material, int Submesh, Matrix4x4 LocalMatrix,
        MaterialPropertyBlock Properties, ShadowCastingMode Shadows, bool ReceiveShadows, int Layer);
    public GameObject Root { get; }
    public readonly List<Part> Parts = new();
    public Bounds LocalBounds { get; }

    public PropVisual(GameObject root, GameObject source)
    {
        Root = root;
        LocalBounds = TransformBounds(root.transform.worldToLocalMatrix, SceneEdits.BoundsOf(source));
        var excluded = new HashSet<int>();
        foreach (var group in source.GetComponentsInChildren<LODGroup>(true))
        {
            var lods = group.GetLODs();
            if (lods.Length == 0) continue;
            var best = lods[0].renderers.Where(r => r != null).Select(r => r.GetInstanceID()).ToHashSet();
            foreach (var lod in lods.Skip(1))
                foreach (var renderer in lod.renderers)
                    if (renderer != null && !best.Contains(renderer.GetInstanceID())) excluded.Add(renderer.GetInstanceID());
        }
        foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>())
        {
            if (renderer.forceRenderingOff || excluded.Contains(renderer.GetInstanceID())) continue;
            var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            var materials = renderer.sharedMaterials;
            int start = renderer.isPartOfStaticBatch ? renderer.subMeshStartIndex : 0;
            var matrix = root.transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int i = 0; i < materials.Length && start + i < mesh.subMeshCount; i++)
            {
                if (materials[i] == null) continue;
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties, i);
                Parts.Add(new Part(mesh, materials[i], start + i, matrix, properties,
                    renderer.shadowCastingMode, renderer.receiveShadows, renderer.gameObject.layer));
            }
        }
        if (Parts.Count == 0) throw new InvalidOperationException("This group has no available mesh/material geometry.");
    }
    public PropVisual(GameObject root, PropVisual source)
    {
        Root = root;
        LocalBounds = source.LocalBounds;
        Parts.AddRange(source.Parts);
    }
    public Bounds Bounds => TransformBounds(Root.transform.localToWorldMatrix, LocalBounds);
    public void Draw()
    {
        if (Root == null || !Root.activeInHierarchy) return;
        foreach (var part in Parts)
            if (part.Mesh != null && part.Material != null)
                Graphics.DrawMesh(part.Mesh, Root.transform.localToWorldMatrix * part.LocalMatrix, part.Material,
                    part.Layer, null, part.Submesh, part.Properties, part.Shadows, part.ReceiveShadows);
    }
    public static Bounds TransformBounds(Matrix4x4 matrix, Bounds bounds)
    {
        var result = new Bounds(matrix.MultiplyPoint3x4(bounds.center), Vector3.zero);
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
            result.Encapsulate(matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z))));
        return result;
    }
}
