using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NivalisModdingToolkit;

// BepInEx entry point: installs the one permanent component that hotloads the toolkit runtime.
[BepInPlugin("garrettluskey.nivalis-modding-toolkit", "Nivalis Modding Toolkit", PluginVersion.Value)]
public sealed class Plugin : BasePlugin
{
    internal static ManualLogSource Logger = null!;

    // Publishes the BepInEx logger for the host and attaches the permanent ToolkitHost component.
    public override void Load()
    {
        Logger = Log;
        AddComponent<ToolkitHost>();
        Log.LogInfo($"Nivalis Modding Toolkit host ready; modules load from {ToolkitPaths.Modules}. F7 forces a reload.");
    }
}

// Forwards Unity callbacks to the hotloaded runtime and swaps it when its file changes.
public sealed class ToolkitHost : MonoBehaviour
{
    private readonly ReloadController loader = new(message => Plugin.Logger.LogInfo(message));
    private static readonly string ModulePath = Path.Combine(ToolkitPaths.Modules, "NivalisModdingToolkit.Runtime.module");
    private float nextCheck;
    private string? lastReadError;

    // IL2CPP interop constructor: lets the native component wrap this managed instance.
    public ToolkitHost(IntPtr pointer) : base(pointer) { }

    // Unity per-frame hook: polls the runtime file, then forwards Update to the loaded runtime.
    public void Update()
    {
        PollRuntimeFile();
        loader.Update();
    }

    // Rereads the runtime file once per second (immediately on F7) and lets the loader swap it if it changed.
    private void PollRuntimeFile()
    {
        bool force = Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame;
        if (!force && Time.realtimeSinceStartup < nextCheck) return;
        nextCheck = Time.realtimeSinceStartup + 1;
        try
        {
            loader.Reload(File.ReadAllBytes(ModulePath), force);
            lastReadError = null;
        }
        catch (Exception error)
        {
            if (lastReadError != error.Message)
                Plugin.Logger.LogError($"Cannot read the toolkit runtime; retaining current module: {error.Message}");
            lastReadError = error.Message;
        }
    }

    // Unity IMGUI hook: forwards drawing to the loaded runtime.
    public void OnGUI() => loader.OnGUI();

    // Unity teardown hook: disposes and unloads the loaded runtime.
    public void OnDestroy() => loader.Dispose();
}
