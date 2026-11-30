using NivalisModdingToolkit;

public sealed class ModuleTests
{
    public static IEnumerable<object?[]> RequestCases()
    {
        var cases = new[]
        {
            ("GET", (string?)null, "/health", (string?)null, ApiRoute.Health, 200, false),
            ("GET", InspectorApi.Address.TrimEnd('/'), "/health", "invalid", ApiRoute.Health, 200, false),
            ("GET", (string?)null, "/npcs", (string?)null, ApiRoute.Npcs, 200, false),
            ("GET", (string?)null, "/npcs", "true", ApiRoute.Npcs, 200, true),
            ("GET", (string?)null, "/npcs", "false", ApiRoute.Npcs, 200, false),
            ("GET", (string?)null, "/npcs", "invalid", ApiRoute.Rejected, 400, false),
            ("GET", (string?)null, "/npcs", "", ApiRoute.Rejected, 400, false),
            ("GET", (string?)null, "/missing", "invalid", ApiRoute.Rejected, 404, false),
            ("POST", (string?)null, "/missing", (string?)null, ApiRoute.Rejected, 405, false),
            ("GET", "https://example.org", "/npcs", (string?)null, ApiRoute.Rejected, 403, false),
            ("POST", "null", "/health", (string?)null, ApiRoute.Rejected, 403, false)
        };
        return cases.Select(c => new object?[] { c.Item1, c.Item2, c.Item3, c.Item4, (int)c.Item5, c.Item6, c.Item7 });
    }

    [Theory]
    [MemberData(nameof(RequestCases))]
    public void ClassifiesRequests(string method, string? origin, string path, string? query, int endpoint, int status, bool inactive)
    {
        var result = ApiRequest.Classify(method, origin, path, query);
        Assert.Equal((ApiRoute)endpoint, result.Route);
        Assert.Equal(status, result.StatusCode);
        Assert.Equal(inactive, result.IncludeInactive);
        Assert.Equal(result.Route == ApiRoute.Rejected, result.Error != null);
    }

    [Theory]
    [InlineData("/quests", "Quests")]
    [InlineData("/dialogue", "Dialogue")]
    [InlineData("/dialogue/current", "DialogueCurrent")]
    [InlineData("/items", "Items")]
    [InlineData("/recipes", "Recipes")]
    public void DataEndpointsAreReadOnlyAndRejectOtherOrigins(string path, string expectedRoute)
    {
        var request = ApiRequest.Classify("GET", null, path, null);
        Assert.Equal(expectedRoute, request.Route.ToString());
        Assert.Equal(200, request.StatusCode);
        var mutation = ApiRequest.Classify("POST", null, path, null, true);
        Assert.Equal(405, mutation.StatusCode);
        Assert.Equal("GET", mutation.Allow);
        Assert.Equal(403, ApiRequest.Classify("GET", "https://example.org", path, null).StatusCode);
    }

    [Fact]
    public void CleanupAttemptsEveryResourceAndReportsOriginalFailures()
    {
        var calls = new List<string>();
        var menuError = new InvalidOperationException("menu cleanup");
        var greetingError = new InvalidOperationException("greeting cleanup");
        var failure = Assert.Throws<AggregateException>(() =>
            ModuleCleanup.Dispose(new Resource(() => { calls.Add("menu"); throw menuError; }), null,
                new Resource(() => { calls.Add("greeting"); throw greetingError; }),
                new Resource(() => calls.Add("api"))));
        Assert.Equal(new[] { "menu", "greeting", "api" }, calls);
        Assert.Equal(new Exception[] { menuError, greetingError }, failure.InnerExceptions);
    }

    [Fact]
    public void CleanupAcceptsAbsentResourcesAndSuccessfulDisposal()
    {
        bool disposed = false;
        ModuleCleanup.Dispose(null, new Resource(() => disposed = true));
        Assert.True(disposed);
    }

    private sealed class Resource : IDisposable
    {
        private readonly Action dispose;
        public Resource(Action dispose) => this.dispose = dispose;
        public void Dispose() => dispose();
    }
}
