using System.Collections.Specialized;
using System.Globalization;

namespace NivalisModdingToolkit;

internal sealed class ApiFailure : Exception
{
    public int StatusCode { get; }
    public ApiFailure(int statusCode, string message) : base(message) => StatusCode = statusCode;
}

internal sealed record UiCommand(string Action, string Snapshot, int? Id, string? Direction)
{
    public static UiCommand Parse(NameValueCollection query)
    {
        string? action = query["action"];
        if (action is not ("open-settings" or "close-settings" or "click" or "select" or "move" or "submit" or "cancel"))
            throw new ApiFailure(400, "action must be open-settings, close-settings, click, select, move, submit, or cancel.");
        string? snapshot = query["snapshot"];
        if (!Guid.TryParseExact(snapshot, "N", out _)) throw new ApiFailure(400, "Supply SnapshotId from GET /ui.");
        int? id = null;
        if (action is "click" or "select")
        {
            if (!int.TryParse(query["id"], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                throw new ApiFailure(400, "click/select requires a control id from GET /ui.");
            id = parsed;
        }
        string? direction = query["direction"];
        if (action == "move" && direction is not ("up" or "down" or "left" or "right"))
            throw new ApiFailure(400, "move requires direction=up, down, left, or right.");
        return new(action, snapshot!, id, direction);
    }
}
