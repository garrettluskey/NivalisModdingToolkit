using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NpcInspector;

[BepInPlugin("local.nivalis.npc-inspector", "NPC Inspector Host", "0.2.0")]
public sealed class Plugin : BasePlugin
{
    internal static ManualLogSource Logger = null!;

    public override void Load()
    {
        Logger = Log;
        AddComponent<InspectorHost>();
        Log.LogInfo("NPC Inspector host ready. Module changes reload automatically; F7 forces reload; F8 opens the list.");
    }
}

public sealed class InspectorHost : MonoBehaviour
{
    private readonly ReloadController loader = new(message => Plugin.Logger.LogInfo(message));
    private static readonly string ModulePath = Path.Combine(Paths.BepInExRootPath, "NpcInspector", "modules", "NpcInspector.Module.dll");
    private float nextCheck;
    private string? lastReadError;

    public InspectorHost(IntPtr pointer) : base(pointer) { }

    public void Update()
    {
        bool force = Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame;
        if (force || Time.realtimeSinceStartup >= nextCheck)
        {
            nextCheck = Time.realtimeSinceStartup + 1;
            try
            {
                loader.Reload(File.ReadAllBytes(ModulePath), force);
                lastReadError = null;
            }
            catch (Exception error)
            {
                if (lastReadError != error.Message)
                    Plugin.Logger.LogError($"Cannot read NPC module; retaining current module: {error.Message}");
                lastReadError = error.Message;
            }
        }
        loader.Update();
    }

    public void OnGUI() => loader.OnGUI();
    public void OnDestroy() => loader.Dispose();
}
