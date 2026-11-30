namespace NivalisModdingToolkit.Tests;

// Which module files discovery finds under the plugins folder, and in which order.
public sealed class ModuleDiscoveryTests
{
    private const string RuntimeFileName = "NivalisModdingToolkit.Runtime.module";

    // Discovery lists the toolkit's own modules first (so they win a duplicate id), then other plugins' by path (hidden files
    // included), and never the runtime file or *.module.previous leftovers; an unreadable file is refused with the reason.
    [Fact]
    public void DiscoveryPrefersTheOwnFolderAndSkipsTheRuntimeAndLeftovers()
    {
        string root = Path.Combine(Path.GetTempPath(), "nmt-tests-" + Guid.NewGuid().ToString("N"));
        string plugins = Path.Combine(root, "plugins");
        string own = Path.Combine(plugins, "NivalisModdingToolkit", "modules");
        try
        {
            string ownCopy = CopyFixture(own, "fixture.module");
            CopyFixture(own, RuntimeFileName);
            CopyFixture(own, "old.module.previous");
            string zeta = CopyFixture(Path.Combine(plugins, "Zeta"), "zeta.module");
            File.SetAttributes(zeta, FileAttributes.Hidden);
            string alpha = CopyFixture(Path.Combine(plugins, "Alpha"), "alpha.module");
            string broken = Path.GetFullPath(Path.Combine(plugins, "Broken", "broken.module"));
            Directory.CreateDirectory(Path.GetDirectoryName(broken)!);
            File.WriteAllBytes(broken, new byte[] { 1, 2, 3 });
            var paths = ModuleDiscovery.Scan(own, plugins, RuntimeFileName);
            Assert.Equal(new[] { ownCopy, alpha, broken, zeta }, paths);
            var (modules, skipped) = ModuleCatalog.Select(paths.Select(ModuleMetadataReader.Inspect));
            Assert.Equal(ownCopy, Assert.Single(modules).Path);
            Assert.Equal(3, skipped.Length);
            Assert.Single(skipped, reason => reason.StartsWith("broken.module: unreadable (", StringComparison.Ordinal));
            Assert.Equal(2, skipped.Count(reason => reason.Contains("duplicate id 'fixture.module'")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    // Copies the compiled v1 fixture module into a folder under the given file name and returns its full path.
    private static string CopyFixture(string folder, string fileName)
    {
        Directory.CreateDirectory(folder);
        string path = Path.GetFullPath(Path.Combine(folder, fileName));
        File.Copy(FixtureFiles.Path(1), path);
        return path;
    }
}
