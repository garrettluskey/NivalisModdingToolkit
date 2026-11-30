namespace NivalisModdingToolkit;

// Loads one feature module file and offers it for hotloading once per second (or when a reload is requested) while the
// module is enabled.
internal sealed class FeatureSlot : IDisposable
{
    private readonly ReloadController loader;
    private readonly ModuleReloadGate gate;
    private readonly string path;
    private readonly Func<float> now;
    private readonly Func<bool> reloadRequested;
    private float nextCheck;
    public string? BuildId => loader.BuildId;
    public IModuleSettings? Settings => loader.Capability<IModuleSettings>();

    // Whether the loaded module shows an overlay panel that is open (false when it has none, nothing is loaded, or it is
    // suspended). An OverlayOpen that throws suspends the module, like a failing callback.
    public bool OverlayOpen => loader.Query<IModuleOverlay, bool>(overlay => overlay.OverlayOpen, false);

    // Why the module file's latest bytes are not running (unreadable, refused, rejected or suspended), or null when fine.
    public string? Problem => gate.Problem ?? loader.Fault;

    // Prepares the loader for a module file path; reloadRefusal says why changed bytes must not load (null when they may),
    // now is the clock in seconds and reloadRequested is the force-reload key (F7). Nothing is read until the first enabled Tick.
    public FeatureSlot(string path, ModuleServices services, Func<byte[], string?> reloadRefusal, Action<string> log,
        Func<float> now, Func<bool> reloadRequested)
    {
        string fileName = Path.GetFileName(path);
        Action<string> prefixed = message => log($"[{fileName}] {message}");
        this.path = path;
        this.now = now;
        this.reloadRequested = reloadRequested;
        loader = new ReloadController(prefixed, module => ((IFeatureModule)module).Configure(services));
        gate = new ModuleReloadGate(loader.Reload, reloadRefusal, prefixed);
    }

    // Checks the file once per second while enabled, then forwards Update to the loaded module.
    public void Tick(bool enabled)
    {
        if (!enabled) return;
        PollFile();
        loader.Update();
    }

    // Offers the module file to the reload gate once per second, or immediately (forcing a reload) when requested.
    private void PollFile()
    {
        bool force = reloadRequested();
        float time = now();
        if (!force && time < nextCheck) return;
        nextCheck = time + 1;
        gate.Offer(() => File.ReadAllBytes(path), force);
    }

    // Forwards IMGUI drawing to the loaded module.
    public void OnGUI() => loader.OnGUI();

    // Unloads the module and forgets its reload problem; enabling it again reloads the latest file.
    public void Disable()
    {
        loader.Dispose();
        gate.Reset();
        nextCheck = 0;
    }

    // Same as Disable; lets the coordinator release slots with the other disposables.
    public void Dispose() => Disable();
}
