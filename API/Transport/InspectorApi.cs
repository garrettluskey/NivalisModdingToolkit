using System.Net;
using System.Text;
using System.Text.Json;

namespace NivalisModdingToolkit;

// Accepts/writes HTTP asynchronously; invokes scene readers only inside Update.
internal sealed class InspectorApi : IDisposable
{
    public const string Address = "http://127.0.0.1:18940/";
    private readonly HttpListener listener = new();
    private readonly Func<bool, string> capture;
    private readonly Func<string> health;
    private readonly Func<string> quests;
    private readonly Func<DialogueQuery, string> dialogue;
    private readonly Func<string> currentDialogue;
    private readonly Func<string> items;
    private readonly Func<string> recipes;
    private readonly Func<string> ui;
    private readonly Func<UiCommand, string> uiAction;
    private readonly Func<CancellationToken, Task<byte[]>> screenshot;
    private readonly Action<string> log;
    private readonly Func<string> debug;
    private readonly Func<DebugCommand, string> debugAction;
    private readonly Func<string> questCandidates;
    private readonly Func<string> modQuests;
    private readonly Func<System.Collections.Specialized.NameValueCollection, string> modQuestAction;
    private readonly CancellationTokenSource lifetime = new();
    private Task<HttpListenerContext>? pending;
    private Task? response;
    private bool disposed;

    public InspectorApi(Func<bool, string> capture, Func<string> health, Func<string> ui,
        Func<UiCommand, string> uiAction, Func<CancellationToken, Task<byte[]>> screenshot,
        Func<string> quests, Func<DialogueQuery, string> dialogue, Func<string> currentDialogue,
        Func<string> items, Func<string> recipes, Action<string> log,
        Func<string> debug, Func<DebugCommand, string> debugAction,
        Func<string> questCandidates, Func<string> modQuests,
        Func<System.Collections.Specialized.NameValueCollection, string> modQuestAction)
    {
        this.modQuestAction = modQuestAction;
        this.questCandidates = questCandidates;
        this.modQuests = modQuests;
        this.debug = debug;
        this.debugAction = debugAction;
        this.capture = capture;
        this.health = health;
        this.quests = quests;
        this.dialogue = dialogue;
        this.currentDialogue = currentDialogue;
        this.items = items;
        this.recipes = recipes;
        this.ui = ui;
        this.uiAction = uiAction;
        this.screenshot = screenshot;
        this.log = log;
        listener.Prefixes.Add(Address);
        try
        {
            listener.Start();
            pending = listener.GetContextAsync();
        }
        catch { listener.Close(); throw; }
        log($"Toolkit API listening at {Address} (NPCs, quests, dialogue, items, recipes, screenshots, UI navigation).");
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
            var route = ApiRequest.Classify(request.HttpMethod, request.Headers["Origin"],
                request.Url!.AbsolutePath, request.QueryString["includeInactive"], request.Headers["X-Nivalis-Toolkit"] == "1");
            status = route.StatusCode;
            if (status == 405) context.Response.Headers["Allow"] = route.Allow;
            if (route.Route == ApiRoute.Screenshot)
            {
                response = SendScreenshot(context.Response, lifetime.Token);
                return;
            }
            json = route.Route switch
            {
                ApiRoute.Debug => debug(),
                ApiRoute.DebugAction => debugAction(DebugCommand.Parse(request.QueryString)),
                ApiRoute.Health => health(),
                ApiRoute.Npcs => capture(route.IncludeInactive),
                ApiRoute.Quests => quests(),
                ApiRoute.QuestCandidates => questCandidates(),
                ApiRoute.ModQuests => modQuests(),
                ApiRoute.ModQuestAction => modQuestAction(request.QueryString),
                ApiRoute.Dialogue => dialogue(DialogueQuery.Parse(request.QueryString)),
                ApiRoute.DialogueCurrent => currentDialogue(),
                ApiRoute.Items => items(),
                ApiRoute.Recipes => recipes(),
                ApiRoute.Ui => ui(),
                ApiRoute.UiAction => uiAction(UiCommand.Parse(request.QueryString)),
                _ => Error(route.Error!)
            };
        }
        catch (ApiFailure error)
        {
            status = error.StatusCode;
            json = Error(error.Message);
        }
        catch (Exception error)
        {
            status = 500;
            json = Error("Game API request failed. See BepInEx/LogOutput.log.");
            log($"NPC API request failed: {error}");
        }
        response = Send(context.Response, status, json);
    }

    private static string Error(string message) => JsonSerializer.Serialize(new { Error = message });

    private async Task SendScreenshot(HttpListenerResponse response, CancellationToken cancellation)
    {
        try
        {
            byte[] png = await screenshot(cancellation).ConfigureAwait(false);
            await Send(response, 200, png, "image/png").ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { response.Close(); }
        catch (ApiFailure error) { await Send(response, error.StatusCode, Error(error.Message)).ConfigureAwait(false); }
        catch (Exception error)
        {
            log($"Game screenshot failed: {error}");
            await Send(response, 500, Error("Screenshot capture failed. See BepInEx/LogOutput.log.")).ConfigureAwait(false);
        }
    }

    private static Task Send(HttpListenerResponse response, int status, string json) =>
        Send(response, status, Encoding.UTF8.GetBytes(json), "application/json; charset=utf-8");

    private static async Task Send(HttpListenerResponse response, int status, byte[] bytes, string contentType)
    {
        try
        {
            response.StatusCode = status;
            response.ContentType = contentType;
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
        if (disposed) return;
        disposed = true;
        lifetime.Cancel();
        listener.Close();
        lifetime.Dispose();
        pending = null;
        response = null;
    }
}
