namespace NivalisModdingToolkit;

// Decides whether a module file's latest bytes may replace the loaded module; unreadable or refused files keep the current
// module and are reported once until they are resolved.
internal sealed class ModuleReloadGate
{
    private readonly Action<byte[], bool> reload;
    private readonly Func<byte[], string?> reloadRefusal;
    private readonly Action<string> log;

    // The unresolved read or refusal problem keeping the current module, or null once the file is accepted again.
    public string? Problem { get; private set; }

    // Takes the loader's reload action, the check that says why bytes must not load (null when they may) and the log sink.
    public ModuleReloadGate(Action<byte[], bool> reload, Func<byte[], string?> reloadRefusal, Action<string> log)
    {
        this.reload = reload;
        this.reloadRefusal = reloadRefusal;
        this.log = log;
    }

    // Forgets the current problem, e.g. when the module is switched off and its file is no longer being offered.
    public void Reset() => Problem = null;

    // Reads the module file and hands it to the loader when it is readable and acceptable; force reloads unchanged bytes.
    public void Offer(Func<byte[]> read, bool force)
    {
        if (!TryRead(read, out var bytes)) return;
        string? refusal = reloadRefusal(bytes);
        if (refusal != null) { Report($"Changed module refused; retaining current module: {refusal}"); return; }
        Problem = null;
        reload(bytes, force);
    }

    // Runs the read, reporting an IO or permission failure instead of throwing.
    private bool TryRead(Func<byte[]> read, out byte[] bytes)
    {
        try { bytes = read(); return true; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Report($"Cannot read module; retaining current module: {error.Message}");
            bytes = Array.Empty<byte>();
            return false;
        }
    }

    // Logs a read or refusal problem once, until it changes or the file loads again.
    private void Report(string problem)
    {
        if (problem != Problem) log(problem);
        Problem = problem;
    }
}
