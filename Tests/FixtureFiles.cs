namespace NivalisModdingToolkit.Tests;

// Locates the compiled fixture modules the test build produces (v1 sets the declaration's named arguments; v2 omits them
// and implements IModuleOverlay; v3 applies a look-alike attribute defined in its own assembly).
internal static class FixtureFiles
{
    // The path of the compiled fixture module of the given version.
    public static string Path(int version) => System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", $"v{version}", "Fixture.dll");

    // The bytes of the compiled fixture module of the given version.
    public static byte[] Bytes(int version) => File.ReadAllBytes(Path(version));
}
