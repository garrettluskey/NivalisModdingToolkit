using System.Text.Json;
namespace NivalisModdingToolkit;

public sealed class LocalApiModule : IFeatureModule
{
    private ModuleServices services = null!;
    private InspectorApi? api;
    private MenuAutomation? menuAutomation;
    private DebugAutomation? debugAutomation;
    private ModQuestCatalog? modQuests;
    private Action<string> log = null!;
    private bool started;
    public void Configure(ModuleServices services) => this.services = services;
    public void Initialize(Action<string> log, string? state)
    {
        this.log = log;
        menuAutomation = new MenuAutomation();
        debugAutomation = new DebugAutomation();
        modQuests = new ModQuestCatalog();
    }
    public string? CaptureState() => null;
    public void Update()
    {
        if (!started)
        {
            started = true;
            api = new InspectorApi(
                inactive => JsonSerializer.Serialize(NpcReader.Capture(inactive, log)),
                () => services.HealthJson(),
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
    public void OnGUI() { }
    public void Dispose() { api?.Dispose(); api = null; menuAutomation = null; debugAutomation = null; modQuests = null; }
}
