using System.Collections.Specialized;
using System.Globalization;

namespace NivalisModdingToolkit;

internal sealed record DialogueQuery(string? Search, string? Id, string? Speaker, string? QuestId,
    string Kind, int Offset, int Limit, bool IncludeNodes)
{
    public static DialogueQuery Parse(NameValueCollection query)
    {
        foreach (string? key in query.AllKeys)
        {
            if (key is not ("search" or "id" or "speaker" or "questId" or "kind" or "offset" or "limit" or "includeNodes"))
                throw new ApiFailure(400, $"Unknown dialogue filter: {key}");
            if (query.GetValues(key)?.Length != 1) throw new ApiFailure(400, $"Supply {key} only once.");
        }
        bool nodes = false;
        if (query["includeNodes"] is string raw && !bool.TryParse(raw, out nodes))
            throw new ApiFailure(400, "includeNodes must be true or false.");
        string kind = query["kind"] ?? "all";
        if (kind is not ("all" or "story" or "standalone" or "ambient"))
            throw new ApiFailure(400, "kind must be all, story, standalone, or ambient.");
        int maximum = nodes ? 10 : 100;
        return new(Text("search"), Text("id"), Text("speaker"), Text("questId"), kind,
            Number("offset", 0, 0, int.MaxValue), Number("limit", nodes ? 5 : 25, 1, maximum), nodes);

        string? Text(string key)
        {
            if (query[key] is not string value) return null;
            value = value.Trim();
            if (value.Length is 0 or > 256) throw new ApiFailure(400, $"{key} must contain 1–256 characters.");
            return value;
        }

        int Number(string key, int fallback, int minimum, int maximumValue)
        {
            if (query[key] is not string value) return fallback;
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
                || parsed < minimum || parsed > maximumValue)
                throw new ApiFailure(400, $"{key} must be between {minimum} and {maximumValue}.");
            return parsed;
        }
    }
}
