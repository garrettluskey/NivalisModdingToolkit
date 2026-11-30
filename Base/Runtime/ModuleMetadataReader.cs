using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NivalisModdingToolkit;

// What a module assembly declares through [assembly: ToolkitModule(...)].
internal sealed record ToolkitModuleMetadata(string Id, string Label, int ContractVersion, bool EnabledByDefault, int Order = 0);

// A module file found on disk and what it declares (null when unreadable, malformed or not a toolkit module); Error says
// why the file is unreadable and Malformed why its declaration cannot be decoded.
internal sealed record ModuleCandidate(string Path, ToolkitModuleMetadata? Metadata, string? Error = null, string? Malformed = null);

// A decoded ToolkitModule declaration: its metadata, or the reason its arguments do not have the expected shape.
internal sealed record ModuleDeclaration(ToolkitModuleMetadata? Metadata, string? Malformed)
{
    // A declaration whose arguments decoded into metadata.
    public static ModuleDeclaration Valid(ToolkitModuleMetadata metadata) => new(metadata, null);

    // A declaration whose arguments do not match the attribute's shape, with the problem.
    public static ModuleDeclaration Invalid(string problem) => new(null, problem);
}

// Reads a module's [assembly: ToolkitModule] from its file without loading or running any of its code.
internal static class ModuleMetadataReader
{
    private static readonly string AttributeNamespace = typeof(ToolkitModuleAttribute).Namespace!;
    private const string AttributeName = nameof(ToolkitModuleAttribute);

    // Reads one module file's declaration; a file that cannot be read or is not a valid module becomes a candidate with an error.
    public static ModuleCandidate Inspect(string path)
    {
        byte[] bytes;
        try { bytes = File.ReadAllBytes(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new ModuleCandidate(path, null, error.Message);
        }
        return Inspect(path, bytes);
    }

    // Reads the declaration from a module file's bytes; bytes that are not a .NET assembly become a candidate with an error,
    // a declaration with the wrong argument shape one with the malformed reason.
    public static ModuleCandidate Inspect(string path, byte[] bytes)
    {
        ModuleDeclaration? declaration;
        try { declaration = Read(bytes); }
        catch (BadImageFormatException error) { return new ModuleCandidate(path, null, error.Message); }
        return new ModuleCandidate(path, declaration?.Metadata, Malformed: declaration?.Malformed);
    }

    // The decoded declaration, or null when the assembly carries no ToolkitModule attribute from the host.
    // Throws BadImageFormatException for bytes that are not a readable .NET assembly.
    public static ModuleDeclaration? Read(byte[] assembly)
    {
        using var pe = new PEReader(ImmutableArray.Create(assembly));
        if (!pe.HasMetadata) throw new BadImageFormatException("Not a .NET assembly (no metadata).");
        var reader = pe.GetMetadataReader();
        if (!reader.IsAssembly) throw new BadImageFormatException("Not a .NET assembly (module without an assembly manifest).");
        foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (!IsToolkitModule(reader, attribute.Constructor)) continue;
            return Decode(attribute.DecodeValue(new AttributeTypes()));
        }
        return null;
    }

    // Maps the constructor arguments (id, label, contract) and the EnabledByDefault and Order named arguments, or reports
    // which argument has the wrong shape.
    internal static ModuleDeclaration Decode(CustomAttributeValue<object?> value)
    {
        var arguments = value.FixedArguments;
        if (arguments.Length != 3) return ModuleDeclaration.Invalid($"expected 3 constructor arguments, found {arguments.Length}");
        if (arguments[0].Value is not string id) return ModuleDeclaration.Invalid("the id is not a string");
        if (arguments[1].Value is not string label) return ModuleDeclaration.Invalid("the label is not a string");
        if (arguments[2].Value is not int contract) return ModuleDeclaration.Invalid("the contract version is not an int");
        bool enabled = Named(value, nameof(ToolkitModuleAttribute.EnabledByDefault)) is true;
        int order = Named(value, nameof(ToolkitModuleAttribute.Order)) is int declared ? declared : 0;
        return ModuleDeclaration.Valid(new ToolkitModuleMetadata(id, label, contract, enabled, order));
    }

    // The value of a named argument, or null when the declaration does not set it.
    private static object? Named(CustomAttributeValue<object?> value, string name) =>
        value.NamedArguments.FirstOrDefault(named => named.Name == name).Value;

    // True when the attribute constructor is referenced from the host's NivalisModdingToolkit.ToolkitModuleAttribute; a
    // locally defined look-alike attribute does not count.
    private static bool IsToolkitModule(MetadataReader reader, EntityHandle constructor)
    {
        if (constructor.Kind != HandleKind.MemberReference) return false;
        var parent = reader.GetMemberReference((MemberReferenceHandle)constructor).Parent;
        if (parent.Kind != HandleKind.TypeReference) return false;
        var type = reader.GetTypeReference((TypeReferenceHandle)parent);
        return reader.StringComparer.Equals(type.Name, AttributeName) && reader.StringComparer.Equals(type.Namespace, AttributeNamespace);
    }

    // Minimal type provider: the attribute only uses primitive (string, int, bool) arguments.
    private sealed class AttributeTypes : ICustomAttributeTypeProvider<object?>
    {
        // Primitive argument types decode to their type code.
        public object? GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode;
        // System.Type arguments are not used by ToolkitModule.
        public object? GetSystemType() => null;
        // Array arguments are not used by ToolkitModule.
        public object? GetSZArrayType(object? elementType) => null;
        // Type definitions are not used by ToolkitModule.
        public object? GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => null;
        // Type references are not used by ToolkitModule.
        public object? GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => null;
        // Serialized type names are not used by ToolkitModule.
        public object? GetTypeFromSerializedName(string name) => null;
        // Enums are not used by ToolkitModule; refusing them stops decoding of unexpected attribute shapes.
        public PrimitiveTypeCode GetUnderlyingEnumType(object? type) => throw new BadImageFormatException("Unexpected enum argument.");
        // No argument of ToolkitModule is a System.Type.
        public bool IsSystemType(object? type) => false;
    }
}
