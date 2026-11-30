namespace NivalisModdingToolkit;

internal static class ScreenshotFile
{
    public static bool IsCompletePng(byte[] bytes) => bytes.Length >= 20
        && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
        && bytes.AsSpan(bytes.Length - 12).SequenceEqual(new byte[] { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 });

    // Unity writes the requested frame after Update. Only file I/O runs on continuations.
    public static async Task<byte[]> ReadWhenReady(string path, CancellationToken cancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            while (true)
            {
                deadline.Token.ThrowIfCancellationRequested();
                try
                {
                    byte[] bytes = await File.ReadAllBytesAsync(path, deadline.Token).ConfigureAwait(false);
                    if (IsCompletePng(bytes)) return bytes;
                }
                catch (FileNotFoundException) { } // The requested frame has not been written yet.
                catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33) { } // Writer still owns the file.
                await Task.Delay(50, deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new ApiFailure(504, "Screenshot was not completed within eight seconds. Ensure the game is rendering.");
        }
    }
}
