using System.Text.Json;

namespace NivalisModdingToolkit.Tests;

// The documented /health document: its keys, and how each module's switch, build and reload problem are reported.
public sealed class HealthReportTests
{
    // Every documented key is present, modules are keyed by id, and only modules with a problem appear in ModuleProblems.
    [Fact]
    public void ReportsTheDocumentedKeysAndModuleProblems()
    {
        var modules = new[]
        {
            new ModuleHealth("inspector", true, "abcd1234", null),
            new ModuleHealth("team.tool", false, null, "Changed module refused; retaining current module: declares id 'x'"),
        };
        using var document = JsonDocument.Parse(HealthReport.Json("1.2.3", "build", "Town", true, modules, new[] { "plain.module: no declaration" }));
        var root = document.RootElement;
        Assert.Equal(
            new[] { "Status", "ApiVersion", "Version", "BuildId", "ActiveScene", "InspectorOpen", "Modules", "ModuleBuilds", "SkippedModules", "ModuleProblems", "ContractVersion" },
            root.EnumerateObject().Select(property => property.Name));
        Assert.Equal("ok", root.GetProperty("Status").GetString());
        Assert.Equal(HealthReport.ApiVersion, root.GetProperty("ApiVersion").GetInt32());
        Assert.Equal(ToolkitContract.Version, root.GetProperty("ContractVersion").GetInt32());
        Assert.Equal("1.2.3", root.GetProperty("Version").GetString());
        Assert.True(root.GetProperty("InspectorOpen").GetBoolean());
        Assert.False(root.GetProperty("Modules").GetProperty("team.tool").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("ModuleBuilds").GetProperty("team.tool").ValueKind);
        var problem = Assert.Single(root.GetProperty("ModuleProblems").EnumerateObject());
        Assert.Equal("team.tool", problem.Name);
        Assert.Contains("declares id 'x'", problem.Value.GetString());
        Assert.Equal("plain.module: no declaration", Assert.Single(root.GetProperty("SkippedModules").EnumerateArray()).GetString());
    }
}
