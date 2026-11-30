using BepInEx;
using UnityEngine;

namespace NivalisModdingToolkit;

internal static class GameScreenshot
{
    // Invoked on Unity's main thread; no Unity calls occur after returning this task.
    public static Task<byte[]> Capture(CancellationToken cancellation)
    {
        string folder = Path.Combine(ToolkitPaths.Data, "screenshots");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.png");
        ScreenCapture.CaptureScreenshot(path);
        return ScreenshotFile.ReadWhenReady(path, cancellation);
    }
}
