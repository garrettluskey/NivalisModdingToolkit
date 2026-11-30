using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace NivalisModdingToolkit;

// Decides which discovered module files become features: declared metadata, a supported contract, a unique valid id,
// in a stable Update order. Everything refused is reported with a reason instead of being silently ignored.
internal static class ModuleCatalog
{
    // The oldest module contract version this runtime still loads; ToolkitContract.Version is the newest.
    internal const int MinimumSupportedContract = 1;
    private const string NoDeclaration = "no [assembly: ToolkitModule(...)] declaration";
    private static readonly Regex ValidId = new("^[a-z0-9][a-z0-9._-]{0,63}$", RegexOptions.CultureInvariant);

    // Accepts candidates in the given order (earlier wins on a duplicate id) and returns the modules, ordered by their
    // declared Order then id, plus the refusals.
    public static (ModuleInfo[] Modules, string[] Skipped) Select(IEnumerable<ModuleCandidate> candidates)
    {
        var modules = new List<ModuleInfo>();
        var skipped = new List<string>();
        foreach (var candidate in candidates)
        {
            if (!TryValidate(candidate, out var metadata, out string? refusal))
            {
                skipped.Add(Skip(candidate, refusal));
                continue;
            }

            string? duplicate = DuplicateRefusal(metadata.Id, modules);
            if (duplicate != null)
            {
                skipped.Add(Skip(candidate, duplicate));
                continue;
            }

            modules.Add(new ModuleInfo(candidate.Path, metadata));
        }
        var ordered = modules.OrderBy(module => module.Order).ThenBy(module => module.Id, StringComparer.Ordinal);
        return (ordered.ToArray(), skipped.ToArray());
    }

    // Why a rebuilt file must not hot-reload over the accepted module (null when it may): it must pass the same checks as
    // discovery and still declare the accepted id.
    internal static string? ReloadRefusal(ModuleInfo accepted, ModuleCandidate rebuilt)
    {
        if (!TryValidate(rebuilt, out var metadata, out string? refusal)) return refusal;
        if (metadata.Id != accepted.Id) return $"declares id '{metadata.Id}' instead of '{accepted.Id}'";
        return null;
    }

    // The skipped-module entry for a refused candidate: its file name and the reason.
    private static string Skip(ModuleCandidate candidate, string reason) => $"{Path.GetFileName(candidate.Path)}: {reason}";

    // Hands back the candidate's declaration when it is readable, well-formed, present and valid, or false with the reason
    // it is not.
    private static bool TryValidate(ModuleCandidate candidate,
        [NotNullWhen(true)] out ToolkitModuleMetadata? metadata, [NotNullWhen(false)] out string? refusal)
    {
        metadata = candidate.Metadata;
        if (candidate.Error != null) { refusal = $"unreadable ({candidate.Error})"; return false; }
        if (candidate.Malformed != null) { refusal = $"malformed declaration ({candidate.Malformed})"; return false; }
        if (metadata == null) { refusal = NoDeclaration; return false; }
        refusal = DeclarationRefusal(metadata);
        return refusal == null;
    }

    // Why a declaration itself is unacceptable (invalid id, empty label, unsupported contract), or null when it is valid.
    private static string? DeclarationRefusal(ToolkitModuleMetadata metadata)
    {
        if (!ValidId.IsMatch(metadata.Id)) return $"invalid id '{metadata.Id}' (use lowercase letters, digits, '.', '_' or '-')";
        if (string.IsNullOrWhiteSpace(metadata.Label)) return "empty label";
        if (!IsSupportedContract(metadata.ContractVersion))
            return $"built for contract {metadata.ContractVersion}; this toolkit supports {MinimumSupportedContract}-{ToolkitContract.Version}";
        return null;
    }

    // Why an id cannot be used because an earlier module already took it, or null when it is free.
    private static string? DuplicateRefusal(string id, List<ModuleInfo> accepted)
    {
        var duplicate = accepted.FirstOrDefault(module => module.Id == id);
        if (duplicate == null) return null;
        return $"duplicate id '{id}' (already loaded from {duplicate.Path})";
    }

    // True when this toolkit offers the module contract version a module was built for.
    private static bool IsSupportedContract(int version) =>
        version >= MinimumSupportedContract && version <= ToolkitContract.Version;
}
