using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;

namespace NivalisModdingToolkit;

// Owns one hotloadable module: loads each new build into a collectible context and retires the previous one.
public sealed class ReloadController : IDisposable
{
    private readonly Action<string> log;
    private readonly Action<IReloadableModule>? configure;
    private ModuleContext? context;
    private IReloadableModule? module;
    private string? attemptedHash;
    private bool faulted;
    public WeakReference? RetiredContext { get; private set; }
    public string? BuildId { get; private set; }

    // Exposes the loaded module's settings, or null when it has none (or nothing is loaded).
    public IModuleSettings? Settings => module as IModuleSettings;

    // Stores the log sink and an optional hook that configures each candidate before it initializes.
    public ReloadController(Action<string> log, Action<IReloadableModule>? configure = null)
    {
        this.log = log;
        this.configure = configure;
    }

    // Loads and initializes a new build before retiring the current one; a rejected build keeps the current module.
    // Called exclusively from the host's Unity Update, never from a file watcher thread.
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
            candidate.Initialize(log, module?.CaptureState());
            buildId = assembly.ManifestModule.ModuleVersionId.ToString()[..8];
        }
        catch (Exception error)
        {
            Release(candidate, candidateContext);
            log($"Module rejected; previous module retained: {error}");
            return;
        }

        RetireCurrent();
        context = candidateContext;
        module = candidate;
        BuildId = buildId;
        faulted = false;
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
        catch (Exception error)
        {
            faulted = true;
            log($"Module suspended after callback failure; rebuild or press F7 to retry: {error}");
        }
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
