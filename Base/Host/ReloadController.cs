using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;

namespace NivalisModdingToolkit;

// Owns one hotloadable module: loads each new build into a collectible context and retires the previous one.
internal sealed class ReloadController : IDisposable
{
    private readonly Action<string> log;
    private readonly Action<IReloadableModule>? configure;
    private ModuleContext? context;
    private IReloadableModule? module;
    private string? attemptedHash;
    private bool faulted;
    public WeakReference? RetiredContext { get; private set; }
    public string? BuildId { get; private set; }

    // Why the latest build was rejected or the loaded module is suspended, or null after a successful load or Dispose.
    public string? Fault { get; private set; }

    // Exposes the loaded module as an optional contract interface; null when it does not implement it, nothing is loaded,
    // or the module is suspended after a failure (a suspended module must not keep influencing the others).
    public T? Capability<T>() where T : class => faulted ? null : module as T;

    // Reads one value through an optional contract interface, or returns fallback when the module lacks it; a read that
    // throws suspends the module (like a failing callback) and also returns fallback.
    public R Query<T, R>(Func<T, R> read, R fallback) where T : class
    {
        var capability = Capability<T>();
        if (capability == null) return fallback;
        try { return read(capability); }
        catch (Exception error)
        {
            Suspend(error);
            return fallback;
        }
    }

    // Stores the log sink and an optional hook that configures each candidate before it initializes.
    public ReloadController(Action<string> log, Action<IReloadableModule>? configure = null)
    {
        this.log = log;
        this.configure = configure;
    }

    // Loads and initializes a new build (handed the current module's state unless it is suspended) before retiring the
    // current one; a rejected build keeps the current module. Called only from Unity Update, never a file watcher thread.
    public void Reload(byte[] bytes, bool force = false)
    {
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!force && hash == attemptedHash) return;
        attemptedHash = hash;
        var candidateContext = new ModuleContext();
        IReloadableModule? candidate = null;
        string buildId;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var assembly = candidateContext.LoadFromStream(stream);
            var type = assembly.GetTypes().Single(type => !type.IsAbstract && typeof(IReloadableModule).IsAssignableFrom(type));
            candidate = (IReloadableModule)Activator.CreateInstance(type)!;
            configure?.Invoke(candidate);
            string? state = faulted ? null : module?.CaptureState();
            candidate.Initialize(log, state);
            buildId = assembly.ManifestModule.ModuleVersionId.ToString()[..8];
        }
        catch (Exception error)
        {
            Release(candidate, candidateContext);
            Fault = $"Module rejected; previous module retained: {error.Message}" + (faulted ? "; retained module is suspended" : "");
            log($"Module rejected; previous module retained: {error}");
            return;
        }

        RetireCurrent();
        context = candidateContext;
        module = candidate;
        BuildId = buildId;
        faulted = false;
        Fault = null;
        log($"Hotloaded module {buildId} (SHA256 {hash[..12]}).");
    }

    // Forwards the Unity Update callback to the loaded module.
    public void Update() => Invoke(gui: false);

    // Forwards the Unity IMGUI callback to the loaded module.
    public void OnGUI() => Invoke(gui: true);

    // Runs one module callback, suspending the module after its first failure until the next successful load.
    private void Invoke(bool gui)
    {
        if (module == null || faulted) return;
        try
        {
            if (gui) module.OnGUI();
            else module.Update();
        }
        catch (Exception error) { Suspend(error); }
    }

    // Suspends the loaded module after a failure (in its callbacks or a Query) until the next successful load; its
    // callbacks stop and Capability returns null.
    private void Suspend(Exception error)
    {
        if (module == null || faulted) return;
        faulted = true;
        Fault = $"Module suspended after a failure; rebuild or press F7 to retry: {error.Message}";
        log($"Module suspended after a failure; rebuild or press F7 to retry: {error}");
    }

    // Disposes the current module (if any) and unloads its context, remembering the context to observe collection.
    private void RetireCurrent()
    {
        if (context == null) return;
        RetiredContext = new WeakReference(context);
        Release(module, context);
    }

    // Disposes a module and always unloads its context, logging rather than throwing on cleanup failure.
    private void Release(IReloadableModule? retiring, ModuleContext retiringContext)
    {
        try { retiring?.Dispose(); }
        catch (Exception error) { log($"Module cleanup failed: {error}"); }
        finally { retiringContext.Unload(); }
    }

    // Retires the current module and clears all state, so the next Reload loads any file afresh.
    public void Dispose()
    {
        RetireCurrent();
        module = null;
        context = null;
        attemptedHash = null;
        BuildId = null;
        Fault = null;
        faulted = false;
    }

    // Collectible load context for one module build that resolves shared dependencies to their existing assemblies.
    private sealed class ModuleContext : AssemblyLoadContext
    {
        // Creates the context as collectible so retiring a build can unload it.
        public ModuleContext() : base(isCollectible: true) { }

        // Resolves module references to the host contract or the Default context instead of loading private copies.
        protected override Assembly? Load(AssemblyName name)
        {
            // Share the exact host contract, even if BepInEx loaded it outside Default.
            var contract = typeof(IReloadableModule).Assembly;
            if (AssemblyName.ReferenceMatchesDefinition(name, contract.GetName())) return contract;
            // Unity, game bindings, BepInEx and framework dependencies retain their original identity.
            return Default.LoadFromAssemblyName(name);
        }
    }
}
