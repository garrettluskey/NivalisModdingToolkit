using Il2CppInterop.Runtime;
using Nivalis;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NivalisModdingToolkit;

internal static class NpcReader
{
    public static NpcSnapshot Capture(bool includeInactive, Action<string> log)
    {
        var result = new List<NpcRow>();
        var camera = Camera.main;
        int skipped = 0;
        foreach (var obj in Resources.FindObjectsOfTypeAll(Il2CppType.Of<Character>()))
        {
            var npc = obj.Cast<Character>();
            if (npc == null) continue;
            var go = npc.gameObject;
            var scene = go.scene;
            // Resources also returns prefab assets; only instantiated, loaded scene objects belong here.
            if (!scene.IsValid() || !scene.isLoaded) continue;
            if (!includeInactive && !go.activeInHierarchy) continue;
            try
            {
                var position = npc.transform.position;
                var communication = npc.Communication;
                var head = communication == null ? null : communication.Head;
                result.Add(new NpcRow(
                    npc.GetInstanceID(), go.name, scene.name, scene.handle,
                    HierarchyPath(npc.transform), npc.Type.ToString(),
                    go.activeInHierarchy, npc.enabled,
                    new Point(position.x, position.y, position.z),
                    camera == null ? null : Vector3.Distance(camera.transform.position, position),
                    npc.DialogueInteraction != null,
                    head == null ? null : HierarchyPath(head)));
            }
            catch (Exception error)
            {
                skipped++;
                log($"Could not inspect NPC {go.name}: {error.Message}");
            }
        }
        var capturedRows = result.OrderBy(row => row.DistanceFromCamera ?? float.MaxValue)
            .ThenBy(row => row.Scene).ThenBy(row => row.InstanceId).ToArray();
        var capturedAt = DateTimeOffset.Now;
        return new NpcSnapshot(capturedAt, SceneManager.GetActiveScene().name,
            "Nivalis.Character objects in all loaded scenes, including persistent objects; prefab assets excluded",
            includeInactive, skipped, capturedRows.Length, capturedRows);
    }

    private static string HierarchyPath(Transform transform)
    {
        var parts = new List<string>();
        for (var current = transform; current != null; current = current.parent)
            parts.Add($"{current.name}[{current.GetSiblingIndex()}]");
        parts.Reverse();
        return string.Join("/", parts);
    }

}

public sealed record Point(float X, float Y, float Z);
public sealed record NpcRow(int InstanceId, string ObjectName, string Scene, int SceneHandle,
    string HierarchyPath, string CharacterType, bool Active, bool ComponentEnabled, Point Position,
    float? DistanceFromCamera, bool HasDialogueInteraction, string? HeadTransformPath);

public sealed record NpcSnapshot(DateTimeOffset CapturedAt, string ActiveScene, string Scope,
    bool IncludeInactive, int Skipped, int Count, NpcRow[] Npcs);
