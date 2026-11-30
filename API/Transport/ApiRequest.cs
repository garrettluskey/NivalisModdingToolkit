namespace NivalisModdingToolkit;

internal enum ApiRoute { Rejected, Health, Npcs, Quests, Dialogue, DialogueCurrent, Items, Recipes, Screenshot, Ui, UiAction, Debug, DebugAction, QuestCandidates, ModQuests, ModQuestAction }

internal sealed record ApiRequest(ApiRoute Route, int StatusCode = 200, bool IncludeInactive = false, string? Error = null, string Allow = "GET")
{
    public static ApiRequest Classify(string method, string? origin, string path, string? includeInactive, bool commandHeader = false)
    {
        if (origin != null && origin != InspectorApi.Address.TrimEnd('/'))
            return new(ApiRoute.Rejected, 403, Error: "Cross-origin requests are not supported.");
        if (path is "/ui/action" or "/debug/action" or "/mod-quests/action")
        {
            if (method != "POST") return new(ApiRoute.Rejected, 405, Error: "Actions require POST.", Allow: "POST");
            if (!commandHeader) return new(ApiRoute.Rejected, 403, Error: "Actions require X-Nivalis-Toolkit: 1.");
            return new(path switch { "/ui/action" => ApiRoute.UiAction, "/debug/action" => ApiRoute.DebugAction, _ => ApiRoute.ModQuestAction });
        }
        if (method != "GET")
            return new(ApiRoute.Rejected, 405, Error: "Only GET is supported.");
        if (path == "/debug") return new(ApiRoute.Debug);
        if (path == "/health") return new(ApiRoute.Health);
        if (path == "/quests") return new(ApiRoute.Quests);
        if (path == "/quest-candidates") return new(ApiRoute.QuestCandidates);
        if (path == "/mod-quests") return new(ApiRoute.ModQuests);
        if (path == "/dialogue") return new(ApiRoute.Dialogue);
        if (path == "/dialogue/current") return new(ApiRoute.DialogueCurrent);
        if (path == "/items") return new(ApiRoute.Items);
        if (path == "/recipes") return new(ApiRoute.Recipes);
        if (path == "/screenshot") return new(ApiRoute.Screenshot);
        if (path == "/ui") return new(ApiRoute.Ui);
        if (path != "/npcs")
            return new(ApiRoute.Rejected, 404, Error: "Use GET /health, /npcs, /quests, /quest-candidates, /mod-quests, /debug, /dialogue, /dialogue/current, /items, /recipes, /screenshot, /ui, or POST /ui/action, /debug/action, or /mod-quests/action.");
        bool inactive = false;
        if (includeInactive != null && !bool.TryParse(includeInactive, out inactive))
            return new(ApiRoute.Rejected, 400, Error: "includeInactive must be true or false.");
        return new(ApiRoute.Npcs, IncludeInactive: inactive);
    }
}
