using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using PCL.Core.Ayakaleaf;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.Ayakaleaf.Collab;

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    Console.WriteLine("PASS " + name);
}

// Only fake credentials under the test executable directory. No service, public node or real project.
var oldCode = CollabCode.Create();
var newCode = CollabCode.Create();
var name = "test-" + Guid.NewGuid().ToString("N")[..12];
var email = CollabGuestAccountStore.BuildCollabEmail(name);
var original = new AyakaleafAccount(email, "test-original");
CollabGuestAccountStore.SaveCredential(oldCode, original);
using var session = new CollabSession();
using var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var port = ((IPEndPoint)listener.LocalEndpoint).Port;
listener.Stop();
using var server = new HttpListener();
var url = $"http://localhost:{port}";
server.Prefixes.Add(url + "/");
server.Start();
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
var ct = timeout.Token;
int status = 302, attempts = 0;
using var stopping = CancellationTokenSource.CreateLinkedTokenSource(ct);
var requests = Task.Run(async () =>
{
    try
    {
        while (server.IsListening)
        {
            var ctx = await server.GetContextAsync().WaitAsync(stopping.Token);
            var req = ctx.Request;
            using var res = ctx.Response;
            if (req.Url?.AbsolutePath != "/login") throw new Exception("unexpected registration");
            if (req.HttpMethod == "GET")
            {
                await res.OutputStream.WriteAsync("<meta name=\"ol-csrfToken\" content=\"token\">"u8.ToArray(), ct);
                continue;
            }
            var data = await new StreamReader(req.InputStream).ReadToEndAsync(ct);
            if (!data.Contains("password=test-original")) throw new Exception("unexpected password");
            var id = Interlocked.Increment(ref attempts);
            res.Headers.Add("Set-Cookie", $"overleaf.sid=testing{id}; Path=/");
            res.StatusCode = status;
            if (status == 302) res.Redirect(url + "/project/");
            if (status == 200) await res.OutputStream.WriteAsync("{\"redir\":\"/account-suspended\"}"u8.ToArray(), ct);
        }
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
});

const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
var type = typeof(CollabSession);
void Set(string key, object val) => type.GetProperty(key)!.SetValue(session, val);
Set("InviteCode", newCode);
Set("Forwards", new CollabPortForward[] { new(port, port) });
Set("Stage", CollabStage.Ready);
Set("Role", CollabRole.Guest);
var languages = new CollabGuestLanguage[] { new("en", "English", port) };
Set("GuestLanguages", languages);
type.GetField("_pairCts", Private)!.SetValue(session, new CancellationTokenSource());
int prompts = 0;
session.ConfirmPreviousHost = (addr, prefix) => { prompts++; return addr == email && prefix == oldCode.Substring(2, 4); };
for (int i = 0; i < 2; i++)
{
    var pair = (Task)type.GetMethod("RunPairingAsync", Private)!.Invoke(session, [name, ct])!;
    await pair.WaitAsync(ct);
    Check(session.PairingState == CollabPairingState.Paired && prompts == 1 &&
        CollabGuestAccountStore.TryLoadCredential(newCode) == original, i == 0 ? "changed code" : "same code");
}

var sid = session.GuestSessionId!;
var renewed = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => session.RenewGuestSessionAsync(languages, sid)));
Check(renewed.All(x => x == "testing3") && attempts == 3, "one renewal for six windows");
await session.StopAsync();
Check(session.GuestSessionId == null && session.GuestAccount == null &&
    await session.RenewGuestSessionAsync(languages, sid) == null && attempts == 3, "ignore disconnected guest");
foreach (var code in new[] { 401, 403, 429, 503, 200 })
{
    status = code;
    using var client = new CollabAccountClient(url);
    try
    {
        await client.LoginAsync(original, ct);
        throw new Exception("accepted anonymous cookie");
    }
    catch (AyakaleafAccountException ex)
    {
        Check(ex.Kind == (code switch {
            401 => AyakaleafAccountErrorKind.CredentialInvalid,
            200 => AyakaleafAccountErrorKind.AccountSuspended,
            _ => AyakaleafAccountErrorKind.ServiceNotReady
        }), $"login HTTP {code}");
    }
}
stopping.Cancel();
await requests;
server.Stop();
for (int i = 0; i < 10; i++)
{
    var operation = (CancellationTokenSource)type.GetMethod("BeginOperation", Private)!.Invoke(session, null)!;
    Set("Stage", CollabStage.Working);
    var stop = session.StopAsync();
    if (stop.IsCompleted || !operation.IsCancellationRequested) throw new Exception("stop did not wait");
    type.GetMethod("EndOperation", Private)!.Invoke(session, [operation]);
    await stop.WaitAsync(ct);
}
Check(session.Stage == CollabStage.Idle, "stop and restart ten times");

const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
var content = typeof(OverleafProjectContentService);
var cache = (System.Collections.IDictionary)content.GetField("ZipCache", Static)!.GetValue(null)!;
var zipType = content.GetNestedType("ZipCacheEntry", BindingFlags.NonPublic)!;
var user = content.GetProperty("CurrentUser", Static)!.GetValue(null);
const string project = "abcdef0123456789abcdef01";
void Cache(string text)
{
    using var bytes = new MemoryStream();
    using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
    using (var writer = new StreamWriter(zip.CreateEntry("src/main.tex").Open())) writer.Write(text);
    cache[project] = Activator.CreateInstance(zipType, DateTime.UtcNow, user, bytes.ToArray());
}
Cache("version 1");
Check(await OverleafProjectContentService.ReadProjectFileTextAsync(project, "src/main.tex", ct) == "version 1", "read cached file");
content.GetMethod("InvalidateZip", Static)!.Invoke(null, [project.ToUpperInvariant()]);
Check(!cache.Contains(project), "write invalidates ZIP regardless of id casing");
Cache("version 2");
Check(await OverleafProjectContentService.ReadProjectFileTextAsync(project, "src/main.tex", ct) == "version 2" &&
    await OverleafProjectContentService.TryGetFileSizeAsync(project, "src/main.tex", ct) == 9, "new data and metadata");
