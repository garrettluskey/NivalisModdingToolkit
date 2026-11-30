using NivalisModdingToolkit;
using System.Text.Json.Nodes;

// Phase 1 spec rules, exercised on a known-good spec with one mutation per case.
public sealed class QuestSpecTests
{
    // A minimal valid spec: giver (person) -> witness (selector) -> giver.
    internal static JsonObject Valid() => JsonNode.Parse(@"
    {
      ""schema"": 1, ""id"": ""lost-umbrella"", ""title"": ""The Lost Umbrella"", ""phase"": 1,
      ""capabilities"": [""dialogue-menu"", ""session-progress""],
      ""npcs"": {
        ""giver"": { ""role"": ""Office worker on the Lowtown square"",
          ""identity"": { ""kind"": ""person"", ""personGuid"": ""6e8473ab-a788-4b15-bede-9f3251c1fb44"" } },
        ""witness"": { ""role"": ""Street cook near the noodle stand"",
          ""identity"": { ""kind"": ""selector"", ""prefab"": ""Male009"", ""scene"": ""1_Lowtown"", ""near"": { ""x"": 7.9, ""y"": -3.7, ""z"": 13.2 }, ""radius"": 6 } }
      },
      ""steps"": [
        { ""id"": ""ask"", ""npc"": ""giver"", ""lines"": [""Have you seen a red umbrella?""], ""next"": ""witness"" },
        { ""id"": ""witness"", ""npc"": ""witness"", ""lines"": [""The office lady? She left it by the stall.""], ""next"": ""return"" },
        { ""id"": ""return"", ""npc"": ""giver"", ""lines"": [""By the stall! Thank you.""], ""completes"": true }
      ]
    }
    ")!.AsObject();

    // net6 JsonNode has no DeepClone.
    private static JsonNode Copy(JsonNode node) => JsonNode.Parse(node.ToJsonString())!;

    private static IReadOnlyList<string> Errors(JsonObject spec) => QuestSpecValidator.Validate(spec.ToJsonString());

    [Fact]
    public void AcceptsValidSpec() => Assert.Empty(Errors(Valid()));

    [Fact]
    public void AcceptsOptionalReplies()
    {
        var spec = Valid();
        spec["steps"]![0]!["replies"] = new JsonArray("Sure.", "Where did you lose it?", new string('a', 60));
        Assert.Empty(Errors(spec));
        Assert.Equal(3, QuestSpec.Parse(spec.ToJsonString(), out _, out var doc)!.Also(doc).Steps![0].Replies!.Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnknownNestedFieldsAreRejectedInEitherCasing(bool pascalCase)
    {
        var spec = Valid();
        spec["npcs"]!["giver"]!["evidence"] = new JsonObject { ["source"] = "ignored.json" };
        spec["npcs"]!["witness"]!["identity"]!["near"]!["notes"] = "not executable";
        string json = spec.ToJsonString();
        if (pascalCase)
            json = json.Replace("\"npcs\"", "\"Npcs\"").Replace("\"identity\"", "\"Identity\"").Replace("\"near\"", "\"Near\"");
        var errors = QuestSpecValidator.Validate(json);
        Assert.Contains(errors, e => e.Contains("evidence"));
        Assert.Contains(errors, e => e.Contains("notes"));
    }

    public static IEnumerable<object[]> Mutations()
    {
        yield return Case("schema", s => s["schema"] = 2);
        yield return Case("kebab-case", s => s["id"] = "Lost Umbrella");
        yield return Case("phase must be 1", s => s["phase"] = 2);
        yield return Case("writes native", s => s["capabilities"]!.AsArray().Add("native-quest-log"));
        yield return Case("writes native", s => s["capabilities"]!.AsArray().Add("native-save-write"));
        yield return Case("unknown", s => s["capabilities"]!.AsArray().Add("teleport-player"));
        yield return Case("retired; use 'dialogue-menu'", s => s["capabilities"] = new JsonArray("overhead-line", "session-progress"));
        yield return Case("must include 'dialogue-menu'", s => s["capabilities"] = new JsonArray("session-progress"));
        yield return Case("1-3 replies", s => s["steps"]![0]!["replies"] = new JsonArray());
        yield return Case("1-3 replies", s => s["steps"]![0]!["replies"] = new JsonArray("a", "b", "c", "d"));
        yield return Case("at most 60", s => s["steps"]![0]!["replies"] = new JsonArray(new string('a', 61)));
        yield return Case("at most 60", s => s["steps"]![0]!["replies"] = new JsonArray(" "));
        yield return Case("must not repeat", s => s["steps"]![0]!["replies"] = new JsonArray("Sure.", "sure."));
        yield return Case("session-local", s => s["npcs"]!["giver"]!["identity"]!["instanceId"] = -46182);
        yield return Case("session-local", s => s["npcs"]!["witness"]!["characterId"] = 12);
        yield return Case("unresolved", s => s["npcs"]!["giver"]!["identity"] = JsonNode.Parse(@"{""kind"":""unresolved""}"));
        yield return Case("personGuid", s => s["npcs"]!["giver"]!["identity"]!["personGuid"] = "Elna");
        yield return Case("(Clone)", s => s["npcs"]!["witness"]!["identity"]!["prefab"] = "Male009 (Clone)");
        yield return Case("radius", s => s["npcs"]!["witness"]!["identity"]!["radius"] = 500);
        yield return Case("scene", s => s["npcs"]!["witness"]!["identity"]!.AsObject().Remove("scene"));
        yield return Case("observed live", s => s["npcs"]!["giver"]!["evidence"] = JsonNode.Parse(@"{""hasStory"":false}"));
        yield return Case("unknown field", s => s["notes"] = "handoff metadata");
        yield return Case("unknown field", s => s["steps"]![0]!["choices"] = new JsonArray());
        yield return Case("unknown field", s => s["npcs"]!["witness"]!["identity"]!["position"] = 1);
        yield return Case("role", s => s["npcs"]!["giver"]!["role"] = " ");
        yield return Case("duplicates another role", s => s["npcs"]!["witness"]!["identity"] = Copy(s["npcs"]!["giver"]!["identity"]!));
        yield return Case("not used", s => s["npcs"]!.AsObject().Add("extra", Copy(s["npcs"]!["witness"]!)));
        yield return Case("must name a role", s => s["steps"]![1]!["npc"] = "ghost");
        yield return Case("does not exist", s => s["steps"]![1]!["next"] = "nowhere");
        yield return Case("loops", s => { s["steps"]![2]!["next"] = "ask"; s["steps"]![2]!["completes"] = false; });
        yield return Case("unreachable", s => s["steps"]![0]!["next"] = "return");
        yield return Case("final step", s => s["steps"]![1]!["completes"] = true);
        yield return Case("at most 140", s => s["steps"]![0]!["lines"]![0] = new string('a', 141));
        yield return Case("1-4 lines", s => s["steps"]![0]!["lines"] = new JsonArray());
        yield return Case("duplicate id", s => s["steps"]![1]!["id"] = "ask");
    }

    private static object[] Case(string expected, Action<JsonObject> mutate) => new object[] { expected, mutate };

    [Theory]
    [MemberData(nameof(Mutations))]
    public void RejectsOutOfScopeSpecs(string expected, Action<JsonObject> mutate)
    {
        var spec = Valid();
        mutate(spec);
        var errors = Errors(spec);
        Assert.Contains(errors, error => error.Contains(expected, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    public void RejectsNonObjects(string json) => Assert.NotEmpty(QuestSpecValidator.Validate(json));

    [Fact]
    public void ChecksFolderName()
    {
        string folder = Path.Combine(Path.GetTempPath(), "quest-spec-" + Guid.NewGuid().ToString("N"), "lost-umbrella");
        Directory.CreateDirectory(folder);
        try
        {
            Assert.Empty(QuestSpecValidator.Validate(Valid().ToJsonString(), folder));
            string renamed = Path.Combine(Path.GetDirectoryName(folder)!, "other-name");
            Directory.Move(folder, renamed);
            Assert.Contains(QuestSpecValidator.Validate(Valid().ToJsonString(), renamed), error => error.Contains("folder name"));
        }
        finally { Directory.Delete(Path.GetDirectoryName(folder)!, true); }
    }

    [Fact]
    public void LoadsDeployedFolderAndRequiresFileNameToMatchId()
    {
        string folder = Path.Combine(Path.GetTempPath(), "quest-deploy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Assert.Equal("", DeployedQuest.Signature(Path.Combine(folder, "missing")));
            File.WriteAllText(Path.Combine(folder, "lost-umbrella.json"), Valid().ToJsonString());
            File.WriteAllText(Path.Combine(folder, "renamed.json"), Valid().ToJsonString());
            File.WriteAllText(Path.Combine(folder, "lost-umbrella.json.previous"), "ignored");
            string before = DeployedQuest.Signature(folder);
            var quests = DeployedQuest.LoadAll(folder, _ => { });
            Assert.Equal(new[] { "lost-umbrella.json", "renamed.json" }, quests.Select(q => q.File));
            Assert.True(quests[0].Valid);
            Assert.Contains(quests[1].Errors, e => e.Contains("file name"));
            File.WriteAllText(Path.Combine(folder, "renamed.json"), "{}");
            Assert.NotEqual(before, DeployedQuest.Signature(folder));
        }
        finally { Directory.Delete(folder, true); }
    }
}

// Every authored Quests/<slug>/A4-spec.json must pass validation before build.sh --quest deploys it.
public sealed class QuestSpecFileTests
{
    // Repo root, found from the test output folder.
    internal static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "NivalisModdingToolkit.sln"))) return dir.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }

    public static IEnumerable<object[]> Specs()
    {
        var specs = Directory.GetDirectories(Path.Combine(RepoRoot(), "Quests"))
            .Where(dir => !Path.GetFileName(dir).StartsWith('_') && File.Exists(Path.Combine(dir, "A4-spec.json")))
            .Select(dir => new object[] { Path.GetFileName(dir) }).ToList();
        if (specs.Count == 0) specs.Add(new object[] { "" }); // Keeps the theory visible when no quest has reached A4.
        return specs;
    }

    [Theory]
    [MemberData(nameof(Specs))]
    public void AuthoredSpecIsValid(string slug)
    {
        if (slug == "") return;
        string folder = Path.Combine(RepoRoot(), "Quests", slug);
        var errors = QuestSpecValidator.Validate(File.ReadAllText(Path.Combine(folder, "A4-spec.json")), folder);
        Assert.True(errors.Count == 0, $"Quests/{slug}/A4-spec.json:\n" + string.Join("\n", errors));
    }

    [Fact]
    public void PipelineScaffoldIsPresent()
    {
        string quests = Path.Combine(RepoRoot(), "Quests");
        foreach (string file in new[] { "README.md", "PHASE0.md", "_roles/designer.md", "_roles/design-reviewer.md",
            "_roles/implementer.md", "_roles/implementation-reviewer.md", "_roles/orchestrator.md",
            "_templates/A0-request.md", "_templates/A1-dossier.md", "_templates/A2-brief.md", "_templates/A3-review.md",
            "_templates/A4-spec.json", "_templates/A4-testplan.md", "_templates/A5-verification.md", "_templates/A6-review.md" })
            Assert.True(File.Exists(Path.Combine(quests, file)), $"Missing Quests/{file}");
    }

    [Fact]
    public void FilledTemplateUsesOnlySupportedExecutableFields()
    {
        string template = File.ReadAllText(Path.Combine(RepoRoot(), "Quests", "_templates", "A4-spec.json"));
        string filled = template.Replace("<slug>", "offline-template")
            .Replace("<guid>", "6e8473aba7884b15bede9f3251c1fb44");
        // Remaining descriptive placeholders already fit their string limits.
        Assert.Empty(QuestSpecValidator.Validate(filled));
    }

    [Fact]
    public void SpecTemplateFailsUntilFilledIn()
    {
        string template = File.ReadAllText(Path.Combine(RepoRoot(), "Quests", "_templates", "A4-spec.json"));
        Assert.NotEmpty(QuestSpecValidator.Validate(template));
    }
}
