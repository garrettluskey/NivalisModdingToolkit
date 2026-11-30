using System.Collections.Specialized;
using System.Globalization;

namespace NivalisModdingToolkit;

internal sealed record DebugCommand(string Action, string Snapshot, float X, float Y, float Z, int CharacterId, int Choice)
{
    public static DebugCommand Parse(NameValueCollection query)
    {
        string? action = query["action"];
        if (action is not ("teleport" or "start-dialogue" or "advance-dialogue" or "choose-dialogue"))
            throw new ApiFailure(400, "action must be teleport, start-dialogue, advance-dialogue, or choose-dialogue.");
        if (!Guid.TryParseExact(query["snapshot"], "N", out _))
            throw new ApiFailure(400, "Supply SnapshotId from GET /debug.");
        float Coordinate(string name)
        {
            if (!float.TryParse(query[name], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value))
                throw new ApiFailure(400, $"{name} must be a finite world coordinate.");
            return value;
        }
        int Integer(string name)
        {
            if (!int.TryParse(query[name], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                throw new ApiFailure(400, $"{name} must be an integer.");
            return value;
        }
        int choice = action == "choose-dialogue" ? Integer("choice") : 0;
        if (choice < 0) throw new ApiFailure(400, "choice must be non-negative.");
        return new(action, query["snapshot"]!, action == "teleport" ? Coordinate("x") : 0,
            action == "teleport" ? Coordinate("y") : 0, action == "teleport" ? Coordinate("z") : 0,
            action == "start-dialogue" ? Integer("characterId") : 0, choice);
    }
}
