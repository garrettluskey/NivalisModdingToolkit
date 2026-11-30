namespace NivalisModdingToolkit;

// Finds *.module files in the toolkit's own modules folder and anywhere under the plugins folder (other mods' packages).
internal static class ModuleDiscovery
{
    // Every module file path except the runtime itself: the toolkit's own first (so they win a duplicate id), then the
    // others, each group sorted by path.
    public static IReadOnlyList<string> Scan(string ownFolder, string pluginsFolder, string runtimeFileName)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var ownFiles = Files(ownFolder, recurse: false).OrderBy(path => path, comparer).ToArray();
        // The own folder sits under plugins, so the recursive listing finds its files a second time.
        var otherFiles = Files(pluginsFolder, recurse: true).Except(ownFiles, comparer).OrderBy(path => path, comparer);
        return ownFiles.Concat(otherFiles)
            .Where(path => !Path.GetFileName(path).Equals(runtimeFileName, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    // Full paths of the *.module files in a folder, skipping subfolders that cannot be read (another mod's, say).
    // "*.module" does not match leftovers like *.module.previous.
    private static string[] Files(string folder, bool recurse)
    {
        if (!Directory.Exists(folder)) return Array.Empty<string>();
        // AttributesToSkip = 0: the default skips hidden and system files, but a module marked so must still be found.
        var options = new EnumerationOptions { RecurseSubdirectories = recurse, IgnoreInaccessible = true, AttributesToSkip = 0 };
        return Directory.GetFiles(folder, "*.module", options).Select(Path.GetFullPath).ToArray();
    }
}
