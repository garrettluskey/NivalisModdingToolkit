using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NivalisModdingToolkit.Tests;

// How a module file's [assembly: ToolkitModule(...)] is read from its bytes without loading it.
public sealed class ModuleMetadataReaderTests
{
    // Builds a decoded attribute value from constructor argument values, without named arguments.
    private static CustomAttributeValue<object?> AttributeValue(params object?[] arguments) =>
        new(arguments.Select(value => new CustomAttributeTypedArgument<object?>(null, value)).ToImmutableArray(),
            ImmutableArray<CustomAttributeNamedArgument<object?>>.Empty);

    // A compiled module's [assembly: ToolkitModule] is read from its bytes, with or without the named EnabledByDefault and Order.
    [Theory]
    [InlineData(1, true, 7)]
    [InlineData(2, false, 0)]
    public void ReadsTheDeclarationFromACompiledModule(int version, bool enabled, int order)
    {
        var declaration = ModuleMetadataReader.Read(FixtureFiles.Bytes(version));
        Assert.NotNull(declaration);
        Assert.Null(declaration.Malformed);
        Assert.Equal(new ToolkitModuleMetadata("fixture.module", "Fixture Module", ToolkitContract.Version, enabled, order), declaration.Metadata);
    }

    // An assembly without the declaration is not a toolkit module.
    [Fact]
    public void AnAssemblyWithoutTheDeclarationHasNoMetadata()
    {
        Assert.Null(ModuleMetadataReader.Read(File.ReadAllBytes(typeof(ModuleMetadataReaderTests).Assembly.Location)));
    }

    // A ToolkitModuleAttribute look-alike defined in the module's own assembly is not a declaration, so the module is
    // refused as undeclared.
    [Fact]
    public void ALocallyDefinedLookAlikeAttributeIsNotADeclaration()
    {
        Assert.Null(ModuleMetadataReader.Read(FixtureFiles.Bytes(3)));
        var (modules, skipped) = ModuleCatalog.Select(new[] { ModuleMetadataReader.Inspect(FixtureFiles.Path(3)) });
        Assert.Empty(modules);
        Assert.Contains("no [assembly: ToolkitModule", Assert.Single(skipped));
    }

    // Files that are not .NET assemblies are rejected rather than loaded, and reported as unreadable.
    [Fact]
    public void ANonAssemblyFileIsRejected()
    {
        var garbage = new byte[] { 1, 2, 3, 4, 5 };
        Assert.Throws<BadImageFormatException>(() => ModuleMetadataReader.Read(garbage));
        var candidate = ModuleMetadataReader.Inspect("garbage.module", garbage);
        Assert.NotNull(candidate.Error);
        Assert.Null(candidate.Malformed);
    }

    // A declaration with the wrong number of constructor arguments or a non-string id is malformed, not unreadable.
    [Fact]
    public void AMalformedDeclarationIsReportedWithTheProblem()
    {
        var tooFew = ModuleMetadataReader.Decode(AttributeValue("a.b", "Label"));
        Assert.Null(tooFew.Metadata);
        Assert.Equal("expected 3 constructor arguments, found 2", tooFew.Malformed);
        var numericId = ModuleMetadataReader.Decode(AttributeValue(5, "Label", 1));
        Assert.Null(numericId.Metadata);
        Assert.Equal("the id is not a string", numericId.Malformed);
    }
}
