using NivalisModdingToolkit;
using System.Collections.Specialized;

public sealed class DebugCommandTests
{
    private static NameValueCollection Query(string action) => new()
    {
        ["action"] = action, ["snapshot"] = "0123456789abcdef0123456789abcdef",
        ["x"] = "-1.25", ["y"] = "2", ["z"] = "3", ["characterId"] = "-42", ["choice"] = "0"
    };

    [Theory]
    [InlineData("teleport")]
    [InlineData("start-dialogue")]
    [InlineData("advance-dialogue")]
    [InlineData("choose-dialogue")]
    public void ParsesSupportedActions(string action)
    {
        var command = DebugCommand.Parse(Query(action));
        Assert.Equal(action, command.Action);
        if (action == "teleport") Assert.Equal(-1.25f, command.X);
        if (action == "start-dialogue") Assert.Equal(-42, command.CharacterId);
    }

    [Theory]
    [InlineData("teleport", "x", "NaN")]
    [InlineData("teleport", "y", "Infinity")]
    [InlineData("teleport", "z", "1e99")]
    [InlineData("teleport", "x", null)]
    [InlineData("teleport", "x", "1,5")]
    [InlineData("start-dialogue", "characterId", "bad")]
    [InlineData("choose-dialogue", "choice", "-1")]
    [InlineData("choose-dialogue", "choice", null)]
    [InlineData("advance-dialogue", "snapshot", "bad")]
    [InlineData("run-code", "action", "run-code")]
    public void RejectsMalformedCommands(string action, string field, string? value)
    {
        var query = Query(action);
        query[field] = value;
        Assert.Equal(400, Assert.Throws<ApiFailure>(() => DebugCommand.Parse(query)).StatusCode);
    }

    [Theory]
    [InlineData("GET", null, true, 405)]
    [InlineData("POST", null, false, 403)]
    [InlineData("POST", "https://example.org", true, 403)]
    [InlineData("POST", null, true, 200)]
    public void DebugActionsRequireExplicitLocalPost(string method, string? origin, bool header, int status)
    {
        var result = ApiRequest.Classify(method, origin, "/debug/action", null, header);
        Assert.Equal(status, result.StatusCode);
        if (status == 405) Assert.Equal("POST", result.Allow);
        if (status == 200) Assert.Equal(ApiRoute.DebugAction, result.Route);
    }

    [Fact]
    public void DebugSnapshotIsReadable() => Assert.Equal(ApiRoute.Debug, ApiRequest.Classify("GET", null, "/debug", null).Route);
}
