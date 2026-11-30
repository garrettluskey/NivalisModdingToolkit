namespace NivalisModdingToolkit;

// The contract between the permanent host and a hotloaded module: lifecycle, state hand-over and Unity callbacks.
// Only plain CLR types cross this boundary. Never register module types with IL2CPP.
public interface IReloadableModule : IDisposable
{
    // Preparation only: restore managed state; do not subscribe or mutate the game here.
    void Initialize(Action<string> log, string? state);

    // Serializes the state the next build should resume from, or null for none.
    string? CaptureState();

    // Per-frame work, forwarded from the host's Unity Update.
    void Update();

    // IMGUI drawing, forwarded from the host's Unity OnGUI.
    void OnGUI();
}
