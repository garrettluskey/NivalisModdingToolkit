namespace NivalisModdingToolkit;

// Shared disposal helper for modules that own several independent resources.
internal static class ModuleCleanup
{
    // Disposes every resource even if earlier ones throw, then reports all failures together.
    // A failed native UI cleanup must not leave the retired module's HTTP port occupied.
    public static void Dispose(params IDisposable?[] resources)
    {
        List<Exception>? failures = null;
        foreach (var resource in resources)
        {
            try { resource?.Dispose(); }
            catch (Exception error) { (failures ??= new()).Add(error); }
        }
        if (failures != null) throw new AggregateException("Module cleanup failed.", failures);
    }
}
