using NivalisModdingToolkit;
using System.Collections.Specialized;

public sealed class DialogueQueryTests
{
    [Fact]
    public void DefaultsToBoundedSummaryPage()
    {
        var result = DialogueQuery.Parse(new());
        Assert.Equal(0, result.Offset);
        Assert.Equal(25, result.Limit);
        Assert.False(result.IncludeNodes);
        Assert.Equal("all", result.Kind);
    }

    [Fact]
    public void GraphRequestsDefaultToSmallerPage()
    {
        var result = DialogueQuery.Parse(new() { ["includeNodes"] = "true" });
        Assert.True(result.IncludeNodes);
        Assert.Equal(5, result.Limit);
    }

    [Fact]
    public void FiltersPreserveIdsAndTrimSearch()
    {
        var result = DialogueQuery.Parse(new() { ["search"] = " test ", ["id"] = "conversation-id", ["speaker"] = "Ava",
            ["questId"] = "quest-id", ["kind"] = "story", ["offset"] = "2", ["limit"] = "10", ["includeNodes"] = "true" });
        Assert.Equal("test", result.Search);
        Assert.Equal("conversation-id", result.Id);
        Assert.Equal("Ava", result.Speaker);
        Assert.Equal("quest-id", result.QuestId);
        Assert.Equal("story", result.Kind);
        Assert.Equal(2, result.Offset);
        Assert.Equal(10, result.Limit);
        Assert.True(result.IncludeNodes);
    }

    public static IEnumerable<object[]> InvalidQueries()
    {
        var cases = new[]
        {
            new NameValueCollection { ["offset"] = "-1" },
            new NameValueCollection { ["offset"] = "2147483648" },
            new NameValueCollection { ["limit"] = "0" },
            new NameValueCollection { ["limit"] = "101" },
            new NameValueCollection { ["limit"] = "11", ["includeNodes"] = "true" },
            new NameValueCollection { ["includeNodes"] = "yes" },
            new NameValueCollection { ["kind"] = "unknown" },
            new NameValueCollection { ["search"] = "  " },
            new NameValueCollection { ["id"] = new string('a', 257) },
            new NameValueCollection { ["typo"] = "value" },
            new NameValueCollection { { "limit", "1" }, { "limit", "2" } }
        };
        return cases.Select(query => new object[] { query });
    }

    [Theory]
    [MemberData(nameof(InvalidQueries))]
    public void InvalidOrRepeatedFilterIsRejected(NameValueCollection query) =>
        Assert.Equal(400, Assert.Throws<ApiFailure>(() => DialogueQuery.Parse(query)).StatusCode);
}
