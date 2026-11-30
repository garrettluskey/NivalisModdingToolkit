using System.Text.Json;
using System.Text.Json.Nodes;
using NivalisModdingToolkit;

// The id is the saved-settings key in modules.json; do not rename it.
[assembly: ToolkitModule("api", "Local API", ToolkitContract.Version, EnabledByDefault = true)]

namespace NivalisModdingToolkit;

// Serves the local HTTP API (NPCs, quests, dialogue, items, recipes, screenshots, UI automation and /health).
public sealed class LocalApiModule : IFeatureModule
{
    // The data endpoints wired below, advertised in /health so clients can tell what this build serves.
    private static readonly string[] Capabilities = { "npcs", "quests", "dialogue", "dialogue-current", "items", "recipes", "screenshot", "ui", "ui-actions" };
    private ModuleServices services = null!;
    private InspectorApi? api;
    private MenuAutomation? menuAutomation;
    private DebugAutomation? debugAutomation;
    private ModQuestCatalog? modQuests;
    private Action<string> log = null!;
    private bool started;
    // Keeps the shared services; /health is built from the runtime's report.
    public void Configure(ModuleServices services) => this.services = services;

    // Prepares the automation and quest catalog state; the HTTP server starts on the first Update.
    public void Initialize(Action<string> log, string? state)
    {
        this.log = log;
        menuAutomation = new MenuAutomation();
        debugAutomation = new DebugAutomation();
        modQuests = new ModQuestCatalog();
    }
    // The API keeps no state across a reload.
    public string? CaptureState() => null;

    // Starts the HTTP server once, then services its pending requests.
    public void Update()
    {
        if (!started)
        {
            started = true;
            api = new InspectorApi(
                inactive => JsonSerializer.Serialize(NpcReader.Capture(inactive, log)),
                HealthJson,
                () => JsonSerializer.Serialize(menuAutomation!.Capture()),
                command => JsonSerializer.Serialize(menuAutomation!.Execute(command)), GameScreenshot.Capture,
                () => JsonSerializer.Serialize(QuestSnapshot.Capture(log)),
                query => JsonSerializer.Serialize(DialogueCatalog.Capture(query, log)),
                () => JsonSerializer.Serialize(DialogueSnapshot.Capture(log)),
                () => JsonSerializer.Serialize(ItemSnapshot.Capture(log)),
                () => JsonSerializer.Serialize(RecipeSnapshot.Capture(log)), log,
                () => JsonSerializer.Serialize(debugAutomation!.Capture()),
                command => JsonSerializer.Serialize(debugAutomation!.Execute(command)),
                () => JsonSerializer.Serialize(QuestCandidates.Capture(log)),
                () => JsonSerializer.Serialize(modQuests!.Capture(log)),
                query => JsonSerializer.Serialize(ModQuestCatalog.Send(query)));
        }
        api?.Update();
    }
    // The runtime's /health document with this module's Capabilities appended (unchanged when the runtime returned "{}").
    private string HealthJson()
    {
        string json = services.HealthJson();
        if (JsonNode.Parse(json) is not JsonObject health || health.Count == 0) return json;
        health.Add("Capabilities", new JsonArray(Capabilities.Select(capability => (JsonNode?)capability).ToArray()));
        return health.ToJsonString();
    }

    // Draws nothing.
    public void OnGUI() { }

    // Stops the HTTP server and drops the automation state.
    public void Dispose() { api?.Dispose(); api = null; menuAutomation = null; debugAutomation = null; modQuests = null; }
}
