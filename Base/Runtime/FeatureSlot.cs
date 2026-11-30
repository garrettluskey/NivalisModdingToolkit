using UnityEngine;
using UnityEngine.InputSystem;
namespace NivalisModdingToolkit;

// Loads one feature module file and hotloads it again whenever its content changes (or on F7).
internal sealed class FeatureSlot : IDisposable
{
    private readonly ReloadController loader;
    private readonly string path;
    private readonly Action<string> log;
    private float nextCheck;
    private string? lastReadError;
    public string FileName { get; }
    public string? BuildId => loader.BuildId;
    public IModuleSettings? Settings => loader.Settings;

    // Prepares the loader; nothing is read until the first enabled Tick.
    public FeatureSlot(string fileName, ModuleServices services, Action<string> log)
    {
        FileName = fileName;
        path = Path.Combine(ToolkitPaths.Modules, fileName);
        this.log = message => log($"[{fileName}] {message}");
        loader = new ReloadController(this.log, module => ((IFeatureModule)module).Configure(services));
    }

    // Checks the file once per second while enabled, then forwards Update to the loaded module.
    public void Tick(bool enabled)
    {
        if (!enabled) return;
        PollFile();
        loader.Update();
    }

    // Rereads the module file once per second (immediately on F7) and lets the loader swap it if it changed.
    private void PollFile()
    {
        bool force = Keyboard.current?.f7Key.wasPressedThisFrame == true;
        if (!force && Time.realtimeSinceStartup < nextCheck) return;
        nextCheck = Time.realtimeSinceStartup + 1;
        try { loader.Reload(File.ReadAllBytes(path), force); lastReadError = null; }
        catch (Exception error)
        {
            if (lastReadError != error.Message) log($"Cannot read feature; retaining current module: {error.Message}");
            lastReadError = error.Message;
        }
    }

    // Forwards IMGUI drawing to the loaded module.
    public void OnGUI() => loader.OnGUI();

    // Unloads the module; enabling it again reloads the latest file.
    public void Disable() { loader.Dispose(); nextCheck = 0; }

    // Same as Disable; lets the coordinator release slots with the other disposables.
    public void Dispose() => Disable();
}
