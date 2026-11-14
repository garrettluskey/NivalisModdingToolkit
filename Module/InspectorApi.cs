using System.Net;
using System.Text;
using System.Text.Json;

namespace NpcInspector;

// Accepts/writes HTTP asynchronously; invokes scene readers only inside Update.
internal sealed class InspectorApi : IDisposable
{
    public const string Address = "http://127.0.0.1:18940/";
    private readonly HttpListener listener = new();
    private readonly Func<bool, string> capture;
    private readonly Func<string> health;
    private readonly Action<string> log;
    private Task<HttpListenerContext>? pending;
    private Task? response;

    public InspectorApi(Func<bool, string> capture, Func<string> health, Action<string> log)
    {
        this.capture = capture;
        this.health = health;
        this.log = log;
        listener.Prefixes.Add(Address);
        try
        {
            listener.Start();
            pending = listener.GetContextAsync();
        }
        catch { listener.Close(); throw; }
        log($"NPC API listening at {Address} (GET /health, GET /npcs).");
    }

    public void Update()
    {
        if (response is { IsCompleted: false } || pending is not { IsCompleted: true }) return;
        if (response != null)
        {
            try { response.GetAwaiter().GetResult(); }
            catch (Exception error) { log($"NPC API response failed: {error.Message}"); }
            response = null;
        }
        HttpListenerContext context;
        try { context = pending.GetAwaiter().GetResult(); }
        catch (Exception error)
        {
            log($"NPC API listener stopped; F7 retries: {error.Message}");
            Dispose();
            return;
        }
        pending = listener.GetContextAsync();
        int status = 200;
        string json;
        try
        {
            var request = context.Request;
            if (request.Headers["Origin"] is string origin && origin != Address.TrimEnd('/'))
            {
                status = 403;
                json = Error("Cross-origin requests are not supported.");
            }
            else if (request.HttpMethod != "GET")
            {
                status = 405;
                context.Response.Headers["Allow"] = "GET";
                json = Error("Only GET is supported.");
            }
            else if (request.Url!.AbsolutePath == "/health") json = health();
            else if (request.Url.AbsolutePath == "/npcs")
            {
                var raw = request.QueryString["includeInactive"];
                bool inactive = false;
                if (raw != null && !bool.TryParse(raw, out inactive))
                {
                    status = 400;
                    json = Error("includeInactive must be true or false.");
                }
                else json = capture(inactive);
            }
            else
            {
                status = 404;
                json = Error("Use GET /health or GET /npcs?includeInactive=false.");
            }
        }
        catch (Exception error)
        {
            status = 500;
            json = Error("Scene inspection failed. See BepInEx/LogOutput.log.");
            log($"NPC API request failed: {error}");
        }
        response = Send(context.Response, status, json);
    }

    private static string Error(string message) => JsonSerializer.Serialize(new { Error = message });

    private static async Task Send(HttpListenerResponse response, int status, string json)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            response.StatusCode = status;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["Cache-Control"] = "no-store";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            response.ContentLength64 = bytes.Length;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await response.OutputStream.WriteAsync(bytes.AsMemory(), timeout.Token).ConfigureAwait(false);
        }
        catch (Exception error) when (error is HttpListenerException or IOException or ObjectDisposedException or OperationCanceledException)
        {
            // Disconnected client, timed-out write, or module reload. No game state is affected.
        }
        finally { response.Close(); }
    }

    public void Dispose()
    {
        listener.Close();
        pending = null;
        response = null;
    }
}
