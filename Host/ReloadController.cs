using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;

namespace NpcInspector;

public sealed class ReloadController : IDisposable
{
    private readonly Action<string> log;
    private ModuleContext? context;
    private IReloadableModule? module;
    private string? attemptedHash;
    private bool faulted;
    public WeakReference? RetiredContext { get; private set; }
    public string? BuildId { get; private set; }

    public ReloadController(Action<string> log) => this.log = log;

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
            var type = assembly.GetType("NpcInspector.Inspector", throwOnError: true)!;
            candidate = (IReloadableModule)Activator.CreateInstance(type)!;
            candidate.Initialize(log, module?.CaptureState());
            buildId = assembly.ManifestModule.ModuleVersionId.ToString()[..8];
        }
        catch (Exception error)
        {
            Release(candidate, candidateContext);
            log($"Module rejected; previous module retained: {error}");
            return;
        }

        if (context != null)
        {
            RetiredContext = new WeakReference(context);
            Release(module, context);
        }
        context = candidateContext;
        module = candidate;
        BuildId = buildId;
        faulted = false;
        log($"Hotloaded NPC module {buildId} (SHA256 {hash[..12]}).");
    }

    public void Update() => Invoke(gui: false);
    public void OnGUI() => Invoke(gui: true);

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
            log($"NPC module suspended after callback failure; rebuild or press F7 to retry: {error}");
        }
    }

    private void Release(IReloadableModule? retiring, ModuleContext retiringContext)
    {
        try { retiring?.Dispose(); }
        catch (Exception error) { log($"Module cleanup failed: {error}"); }
        finally { retiringContext.Unload(); }
    }

    public void Dispose()
    {
        if (context != null)
        {
            RetiredContext = new WeakReference(context);
            Release(module, context);
        }
        module = null;
        context = null;
    }

    private sealed class ModuleContext : AssemblyLoadContext
    {
        public ModuleContext() : base(isCollectible: true) { }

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
