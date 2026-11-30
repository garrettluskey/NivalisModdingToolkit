using NivalisModdingToolkit;
using System.Collections.Specialized;

public sealed class AutomationTests
{
    private const string Snapshot = "0123456789abcdef0123456789abcdef";
    private static byte[] Png => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aN+QAAAAASUVORK5CYII=");

    [Theory]
    [InlineData("/ui")]
    [InlineData("/screenshot")]
    public void ReadEndpointsAreAvailable(string path) =>
        Assert.Equal(200, ApiRequest.Classify("GET", null, path, null).StatusCode);

    [Theory]
    [InlineData("GET", null, true, 405)]
    [InlineData("POST", null, false, 403)]
    [InlineData("POST", "https://example.org", true, 403)]
    [InlineData("POST", null, true, 200)]
    public void UiActionsRequireExplicitLocalPost(string method, string? origin, bool header, int status)
    {
        var result = ApiRequest.Classify(method, origin, "/ui/action", null, header);
        Assert.Equal(status, result.StatusCode);
        if (status == 405) Assert.Equal("POST", result.Allow);
        Assert.Equal(status == 200 ? ApiRoute.UiAction : ApiRoute.Rejected, result.Route);
    }

    [Theory]
    [InlineData("open-settings")]
    [InlineData("close-settings")]
    [InlineData("click")]
    [InlineData("select")]
    [InlineData("move")]
    [InlineData("submit")]
    [InlineData("cancel")]
    public void ValidCommandParses(string action)
    {
        var parsed = UiCommand.Parse(new() { ["action"] = action, ["snapshot"] = Snapshot, ["id"] = "-42", ["direction"] = "down" });
        Assert.Equal(action, parsed.Action);
        Assert.Equal(Snapshot, parsed.Snapshot);
        if (action is "click" or "select") Assert.Equal(-42, parsed.Id);
        if (action == "move") Assert.Equal("down", parsed.Direction);
    }

    public static IEnumerable<object[]> InvalidCommands()
    {
        string snapshot = Snapshot;
        var cases = new[]
        {
            new NameValueCollection { ["action"] = "arbitrary-method", ["snapshot"] = snapshot },
            new NameValueCollection { ["action"] = "open-settings" },
            new NameValueCollection { ["action"] = "submit", ["snapshot"] = "bad" },
            new NameValueCollection { ["action"] = "click", ["snapshot"] = snapshot, ["id"] = "bad" },
            new NameValueCollection { ["action"] = "select", ["snapshot"] = snapshot },
            new NameValueCollection { ["action"] = "move", ["snapshot"] = snapshot, ["direction"] = "diagonal" }
        };
        return cases.Select(query => new object[] { query });
    }

    [Theory]
    [MemberData(nameof(InvalidCommands))]
    public void InvalidCommandIsRejectedBeforeGameAccess(NameValueCollection query) =>
        Assert.Equal(400, Assert.Throws<ApiFailure>(() => UiCommand.Parse(query)).StatusCode);

    [Fact]
    public void CompletedPngIsRecognized() => Assert.True(ScreenshotFile.IsCompletePng(Png));

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    [InlineData(68)]
    public void PartialPngIsRejected(int removed) => Assert.False(ScreenshotFile.IsCompletePng(Png[..^removed]));

    [Fact]
    public void BadPngHeaderIsRejected()
    {
        var bytes = Png;
        bytes[0] = 0;
        Assert.False(ScreenshotFile.IsCompletePng(bytes));
    }

    [Fact]
    public async Task ScreenshotReaderReturnsCompleteFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"npc-screenshot-test-{Guid.NewGuid():N}.png");
        try
        {
            await File.WriteAllBytesAsync(path, Png);
            Assert.Equal(Png, await ScreenshotFile.ReadWhenReady(path, CancellationToken.None));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task CancellationStopsPendingScreenshotWait()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        string path = Path.Combine(Path.GetTempPath(), $"npc-screenshot-test-{Guid.NewGuid():N}.missing");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ScreenshotFile.ReadWhenReady(path, cancellation.Token));
    }
}
