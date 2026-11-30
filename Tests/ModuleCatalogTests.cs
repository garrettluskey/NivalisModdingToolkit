using System.Text.RegularExpressions;

namespace NivalisModdingToolkit.Tests;

// How discovered module files are accepted or refused and ordered, and when a rebuilt file may hot-reload.
public sealed class ModuleCatalogTests
{
    private static readonly string FixtureV1 = FixtureFiles.Path(1);

    // Builds a candidate as discovery would report it.
    private static ModuleCandidate Candidate(string id, int contract = ToolkitContract.Version, bool enabled = false, string? label = null, int order = 0) =>
        new($"G:/plugins/{id}.module", new ToolkitModuleMetadata(id, label ?? id.ToUpperInvariant(), contract, enabled, order));

    // Builds an accepted module with the given id and default switch.
    private static ModuleInfo Module(string id, bool enabled) =>
        new($"{id}.module", new ToolkitModuleMetadata(id, id.ToUpperInvariant(), ToolkitContract.Version, enabled));

    // Modules run in their declared Order (lower first), ties ordered by id.
    [Fact]
    public void ModulesAreOrderedByDeclaredOrderThenId()
    {
        var (modules, skipped) = ModuleCatalog.Select(new[]
        {
            Candidate("zeta.tool"), Candidate("greeting"), Candidate("alpha.tool", order: 5), Candidate("noclip"),
            Candidate("sceneeditor", order: -1), Candidate("inspector"),
        });
        Assert.Empty(skipped);
        Assert.Equal(new[] { "sceneeditor", "greeting", "inspector", "noclip", "zeta.tool", "alpha.tool" }, modules.Select(module => module.Id));
    }

    // Undeclared, unreadable, malformed, unsupported-contract, invalid-id, empty-label and duplicate modules are refused
    // with a reason; the earlier candidate wins a duplicate id.
    [Fact]
    public void RefusedModulesAreReportedWithAReason()
    {
        var (modules, skipped) = ModuleCatalog.Select(new[]
        {
            Candidate("ok.one"),
            new ModuleCandidate("G:/plugins/plain.module", null),
            new ModuleCandidate("G:/plugins/broken.module", null, "access denied"),
            new ModuleCandidate("G:/plugins/odd.module", null, Malformed: "the id is not a string"),
            Candidate("future.mod", ToolkitContract.Version + 1),
            Candidate("past.mod", ModuleCatalog.MinimumSupportedContract - 1),
            Candidate("Bad Id"),
            Candidate("blank.label", label: " "),
            Candidate("ok.one") with { Path = "G:/plugins/other/ok.one.module" },
        });
        var accepted = Assert.Single(modules);
        Assert.Equal("ok.one", accepted.Id);
        Assert.Equal("G:/plugins/ok.one.module", accepted.Path);
        Assert.Collection(skipped,
            reason => Assert.Contains("no [assembly: ToolkitModule", reason),
            reason => Assert.Contains("unreadable (access denied)", reason),
            reason => Assert.Equal("odd.module: malformed declaration (the id is not a string)", reason),
            reason => Assert.Contains($"built for contract {ToolkitContract.Version + 1}", reason),
            reason => Assert.Contains($"built for contract {ModuleCatalog.MinimumSupportedContract - 1}", reason),
            reason => Assert.Contains("invalid id 'Bad Id'", reason),
            reason => Assert.Contains("empty label", reason),
            reason => Assert.Contains("duplicate id 'ok.one'", reason));
    }

    // Ids are at most 64 characters and start with a lowercase letter or digit.
    [Fact]
    public void IdsAreLimitedTo64CharactersStartingWithALetterOrDigit()
    {
        string longest = new('a', 64);
        var (modules, skipped) = ModuleCatalog.Select(new[] { Candidate(longest), Candidate(longest + "a"), Candidate(".leading") });
        Assert.Equal(longest, Assert.Single(modules).Id);
        Assert.Equal(2, skipped.Length);
        Assert.All(skipped, reason => Assert.Contains("invalid id", reason));
    }

    // A rebuilt file may hot-reload only while it still declares the accepted module's id with a supported contract.
    [Fact]
    public void ReloadIsRefusedWhenTheDeclarationNoLongerMatches()
    {
        var fixture = Rebuilt(File.ReadAllBytes(FixtureV1));
        Assert.Null(ModuleCatalog.ReloadRefusal(Module("fixture.module", true), fixture));
        Assert.Contains("declares id 'fixture.module' instead of 'other.module'", ModuleCatalog.ReloadRefusal(Module("other.module", true), fixture));
        var undeclared = Rebuilt(File.ReadAllBytes(typeof(ModuleCatalogTests).Assembly.Location));
        Assert.Contains("no [assembly: ToolkitModule", ModuleCatalog.ReloadRefusal(Module("fixture.module", true), undeclared));
        Assert.StartsWith("unreadable (", ModuleCatalog.ReloadRefusal(Module("fixture.module", true), Rebuilt(new byte[] { 1, 2, 3 })));
        var lookAlike = Rebuilt(FixtureFiles.Bytes(3));
        Assert.Contains("no [assembly: ToolkitModule", ModuleCatalog.ReloadRefusal(Module("fixture.module", true), lookAlike));
        var malformed = new ModuleCandidate("rebuilt.module", null, Malformed: "the id is not a string");
        Assert.StartsWith("malformed declaration (", ModuleCatalog.ReloadRefusal(Module("fixture.module", true), malformed));
        var unsupported = Candidate("fixture.module", ToolkitContract.Version + 1);
        Assert.Contains("built for contract", ModuleCatalog.ReloadRefusal(Module("fixture.module", true), unsupported));
    }

    // Inspects rebuilt module bytes as the coordinator does before offering them for a hot reload.
    private static ModuleCandidate Rebuilt(byte[] bytes) => ModuleMetadataReader.Inspect("rebuilt.module", bytes);

    // The built-in modules' [assembly: ToolkitModule(...)] declarations as written in Modules/*/*.cs.
    private static readonly Regex BuiltInDeclaration = new(@"
        \[assembly:\s*ToolkitModule\(\s*            # the attribute's opening: [assembly: ToolkitModule(
        ""(?<id>[^""]+)""\s*,\s*                    # the id as a string literal
        ""(?<label>[^""]+)""\s*,\s*                 # the label as a string literal
        ToolkitContract\.Version                    # the contract, always the constant
        (?<named>(?:\s*,\s*\w+\s*=\s*[^,)\]]+)*)    # zero or more named arguments: , Name = value
        \s*\)\]                                     # the closing: )]
        ", RegexOptions.IgnorePatternWhitespace);
    private static readonly Regex NamedArgument = new(@"(?<name>\w+)\s*=\s*(?<value>[^,]+)");

    // Parses every built-in module source's declaration into the candidate discovery would report for its compiled file.
    private static List<ModuleCandidate> BuiltInCandidates()
    {
        string modules = Path.Combine(QuestSpecFileTests.RepoRoot(), "Modules");
        var candidates = new List<ModuleCandidate>();
        foreach (string file in Directory.GetDirectories(modules).SelectMany(folder => Directory.GetFiles(folder, "*.cs")))
        {
            string source = File.ReadAllText(file);
            var declarations = BuiltInDeclaration.Matches(source);
            bool everyDeclarationParsed = declarations.Count == Regex.Matches(source, @"\[assembly:\s*ToolkitModule\(").Count;
            Assert.True(everyDeclarationParsed,
                $"{Path.GetRelativePath(modules, file)}: declare ToolkitModule(\"id\", \"label\", ToolkitContract.Version, ...) with literal arguments.");
            candidates.AddRange(declarations.Select(declaration => new ModuleCandidate(file, Metadata(declaration))));
        }
        return candidates;
    }

    // Builds the declared metadata from one parsed declaration, reading the optional EnabledByDefault and Order.
    private static ToolkitModuleMetadata Metadata(Match declaration)
    {
        var named = NamedArgument.Matches(declaration.Groups["named"].Value)
            .ToDictionary(argument => argument.Groups["name"].Value, argument => argument.Groups["value"].Value.Trim());
        bool enabled = named.TryGetValue("EnabledByDefault", out string? on) && bool.Parse(on);
        int order = named.TryGetValue("Order", out string? value) ? int.Parse(value) : 0;
        return new ToolkitModuleMetadata(declaration.Groups["id"].Value, declaration.Groups["label"].Value, ToolkitContract.Version, enabled, order);
    }

    // The built-in modules are all accepted, the inspector runs first and the scene editor before Click-to-Hello (both read
    // the inspector's flag; the editor's click handling must precede greetings), and every legacy-key target is a built-in
    // id (new built-ins need no legacy key).
    [Fact]
    public void BuiltInDeclarationsAreAcceptedAndOrdered()
    {
        var (modules, skipped) = ModuleCatalog.Select(BuiltInCandidates());
        Assert.Empty(skipped);
        var ids = modules.Select(module => module.Id).ToList();
        Assert.Equal("inspector", ids[0]);
        Assert.True(ids.IndexOf("sceneeditor") < ids.IndexOf("greeting"), "sceneeditor must run before greeting: " + string.Join(", ", ids));
        Assert.All(ModuleSwitches.LegacyIds.Values, legacyId => Assert.Contains(legacyId, ids));
    }
}
