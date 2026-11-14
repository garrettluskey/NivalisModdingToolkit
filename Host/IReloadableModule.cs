namespace NpcInspector;

// Only plain CLR types cross this boundary. Never register module types with IL2CPP.
public interface IReloadableModule : IDisposable
{
    // Preparation only: restore managed state; do not subscribe or mutate the game here.
    void Initialize(Action<string> log, string? state);
    string? CaptureState();
    void Update();
    void OnGUI();
}
