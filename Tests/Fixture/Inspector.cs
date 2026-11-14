namespace NpcInspector;

public sealed class Inspector : IReloadableModule
{
    private Action<string> log = null!;
    private int count;
    public void Initialize(Action<string> logger, string? state)
    {
        log = logger;
#if V2
        log("behavior:v2");
#else
        log("behavior:v1");
#endif
        if (Environment.GetEnvironmentVariable("NPC_TEST_FAIL_INIT") == "1") throw new Exception("test initialization failure");
        count = int.Parse(state ?? "0");
    }
    public string CaptureState() => count.ToString();
    public void Update()
    {
        if (Environment.GetEnvironmentVariable("NPC_TEST_FAIL_UPDATE") == "1") throw new Exception("test callback failure");
        log($"tick:{++count}");
    }
    public void OnGUI() => log($"gui:{count}");
    public void Dispose() => log("disposed");
}
