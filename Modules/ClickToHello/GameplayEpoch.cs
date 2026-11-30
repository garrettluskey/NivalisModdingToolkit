using Nivalis;

namespace NivalisModdingToolkit;

// Identifies the current gameplay load without reading save data: the game's gameplay-manager instances.
internal static class GameplayEpoch
{
    // "gameplay:<instance id>" while gameplay is initialized; null on the title screen or while gameplay unloads.
    public static string? Read()
    {
        if (!Singleton<GameSceneManager>.InstanceExist(out var scenes) || !scenes.IsGameplayInitialized || GameSceneManager.IsUnloadingGameplay)
            return null;
        var managers = scenes.gameplay?.ManagerInstances;
        if (managers == null) return null;
        for (int i = 0; i < managers.Count; i++)
            if (managers[i] != null) return $"gameplay:{managers[i].GetInstanceID()}";
        return null;
    }
}
