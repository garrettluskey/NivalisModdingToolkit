using NpcInspector;
using System.Runtime.CompilerServices;

var bytes = File.ReadAllBytes(args[0]);
var replacement = File.ReadAllBytes(args[1]);
var messages = new List<string>();
using var loader = new ReloadController(messages.Add);
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message + "\n" + string.Join("\n", messages));
    Console.WriteLine("PASS " + message);
}
loader.Reload(bytes);
loader.Update();
Check(messages.Contains("tick:1"), "initial module runs");
loader.Reload(bytes);
Check(!messages.Contains("disposed"), "unchanged bytes do not reload");
Reload(loader, replacement);
loader.Update();
Check(messages.Contains("disposed") && messages.Contains("tick:2"), "replacement cleans up and preserves state");
Check(messages.Contains("behavior:v1") && messages.Contains("behavior:v2"), "different compiled C# executes after replacement");
var retired = loader.RetiredContext!;
for (int i = 0; i < 10 && retired.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
Check(!retired.IsAlive, "retired module context is collectible");
loader.Reload(new byte[] { 0, 1, 2 });
loader.Update();
Check(messages.Contains("tick:3"), "invalid DLL retains working module");
int rejected = messages.Count;
loader.Reload(new byte[] { 0, 1, 2 });
Check(messages.Count == rejected, "invalid unchanged DLL is not retried every frame");
Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", "1");
loader.Reload(bytes, true);
Environment.SetEnvironmentVariable("NPC_TEST_FAIL_INIT", null);
loader.Update();
Check(messages.Contains("tick:4"), "initialization failure retains working module");
Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", "1");
loader.Update();
int suspended = messages.Count;
loader.Update();
loader.OnGUI();
Check(messages.Count == suspended, "callback failure suspends without log spam");
Environment.SetEnvironmentVariable("NPC_TEST_FAIL_UPDATE", null);
loader.Reload(bytes, true);
loader.Update();
loader.OnGUI();
Check(messages.Contains("tick:5") && messages.Contains("gui:5"), "forced reload recovers callbacks");
loader.Dispose();
int disposed = messages.Count;
loader.Update();
loader.OnGUI();
Check(messages.Count == disposed, "shutdown stops callbacks");

[MethodImpl(MethodImplOptions.NoInlining)]
static void Reload(ReloadController loader, byte[] bytes) => loader.Reload(bytes, true);
