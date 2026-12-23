// 独立回归检查。链接实际服务代码，使用内存中的 HTTP 响应，不访问任何账号或网络。
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using PCL.Core.Ayakaleaf;

namespace PCL.Core.Logging
{
    static class LogWrapper
    {
        public static void Info(string _) { }
        public static void Warn(string _) { }
        public static void Warn(Exception e, string _) { }
    }
}
namespace PCL.Core.Users { }
namespace PCL.Core.App
{
    static class Config
    {
        internal static class Ayakaleaf { public static string TemplateCategories => "exam answersheet thesis"; }
    }
}
namespace PCL.Core.Ayakaleaf.Agent
{
    static class OverleafProjectContentService
    {
        public record Compilation(bool IsSuccess, string Status);
        public record FileResult(string Build);
        public static Task<Compilation> CompileAsync(string _, CancellationToken ct) => Task.FromResult(new Compilation(true, "ok"));
        public static FileResult FindOutputFile(Compilation _, string kind) => new("test-build");
    }
}
namespace PCL.Core.Ayakaleaf
{
    public record AyakaleafAccount;
    class AyakaleafAccountException : Exception { }
    static class AyakaleafAccountService
    {
        public static Task<AyakaleafAccount> GetOrCreateAccountAsync(string _) => Task.FromResult(new AyakaleafAccount());
        public static Task<string> LoginWithRecoveryAsync(AyakaleafAccount _) => Task.FromResult("mock");
    }
    static class AyakaleafService { public static string BaseUrl => "https://gallery.test"; }
    // 仅测试程序集覆盖两个服务的 HttpClient 构造，保留 SendAsync 等框架行为。
    sealed class HttpClient : System.Net.Http.HttpClient
    {
        public static Func<HttpRequestMessage, Task<HttpResponseMessage>> Respond = null!;
        public HttpClient(HttpClientHandler unused) : base(new SimulatedServer()) => unused.Dispose();
        private sealed class SimulatedServer : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
                => Respond(req);
        }
    }
}

internal static class Checks
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    [STAThread]
    static void Main()
    {
        var app = new System.Windows.Application();
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Catalog")!);
        string catalog = reader.ReadToEnd();
        using var json = JsonDocument.Parse(catalog[catalog.IndexOf('[')..(catalog.LastIndexOf(']') + 1)]);
        var ids = new HashSet<string>();
        foreach (var row in json.RootElement.EnumerateArray())
        foreach (var variant in row.GetProperty("options").EnumerateObject())
        {
            if (!variant.Value.TryGetProperty("id", out var prop)) continue;
            string id = prop.GetString()!;
            Require(ids.Add(id), "duplicate ID");
            var info = TemplateLibraryService.GetGalleryTemplate(id)!;
            if (id.StartsWith("jr-"))
                Require(info.Category == TemplateCategory.Journal && info.Engine == variant.Value.GetProperty("engine").GetString(), "journal " + id);
            Require(TemplateLibraryService.LoadPreview(info)?.Length > 1000, "preview " + id);
            using var zip = new ZipArchive(new MemoryStream(TemplateLibraryService.ExportProjectZip(info)));
            Require(zip.GetEntry("main.tex") != null && zip.GetEntry("template.json") == null &&
                zip.GetEntry("preview.png") == null, "export " + id);
        }
        Require(ids.Count == 63 && TemplateLibraryService.GetTemplates().Count == 5, "registry scope");
        Require(TemplateLibraryService.GetGalleryTemplate("../pku-master") == null, "invalid id");
        Console.WriteLine("PASS: 63 resource exports and startup scope");
        CheckBrowserGallery(ids);
        CheckPipeline().GetAwaiter().GetResult();
        app.Shutdown();
    }

    static void CheckBrowserGallery(HashSet<string> ids)
    {
        using var archive = new MemoryStream();
        BrowserGalleryBundle.Write(archive);
        archive.Position = 0;
        using var tar = new System.Formats.Tar.TarReader(archive);
        var files = new Dictionary<string, byte[]>();
        while (tar.GetNextEntry() is { } entry)
        {
            using var data = new MemoryStream();
            entry.DataStream!.CopyTo(data);
            files.Add(entry.Name, data.ToArray());
        }
        Require(files.Count == 5 + ids.Count * 2, "browser file count");
        foreach (var name in new[] { "index.html", "gallery.css", "gallery.js", "catalog.js", "gallery-nav.js" })
            Require(files[name].Length > 0, name);
        string script = Encoding.UTF8.GetString(files["gallery-nav.js"]);
        Require(!script.Contains("__AYAKA_ORIGINS__") && script.Contains("/ayaka-gallery/"), "browser navigation");
        foreach (var id in ids)
        {
            Require(files[$"preview/{id}.png"].SequenceEqual(
                TemplateLibraryService.LoadPreview(TemplateLibraryService.GetGalleryTemplate(id)!)!), "browser preview " + id);
            using var project = new ZipArchive(new MemoryStream(files[$"packages/{id}.zip"]));
            Require(project.GetEntry("main.tex") != null && project.GetEntry("preview.png") == null &&
                project.GetEntry("template.json") == null, "browser ZIP " + id);
        }
        Console.WriteLine($"PASS: browser navigation, {ids.Count} previews and project ZIPs");
    }

    static async Task CheckPipeline()
    {
        int uploads = 0, deletes = 0, compilers = 0, publishes = 0;
        bool failSettings = false, unsupported = false;
        var published = new HashSet<string>();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool pdfSet = false;
        PCL.Core.Ayakaleaf.HttpClient.Respond = async request =>
        {
            await start.Task.ConfigureAwait(false);
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync();
            int code = 200;
            string text = "{}";
            switch (request.RequestUri!.AbsolutePath)
            {
                case "/user/settings": text = "<meta name=\"ol-csrfToken\" content=\"fake\">"; break;
                case "/api/template":
                    if (unsupported) code = 404;
                    var title = Uri.UnescapeDataString(request.RequestUri.Query.Split("&val=")[1]);
                    text = published.Contains(title) ? "{}" : "null";
                    break;
                case "/project/new/upload":
                    uploads++;
                    text = "{\"project_id\":\"123456789012345678901234\"}";
                    break;
                case var path when path.EndsWith("/settings"):
                    if (body.Contains("pdflatex")) pdfSet = true;
                    if (body.Contains("xelatex") || body.Contains("pdflatex")) compilers++;
                    if (failSettings) code = 400;
                    break;
                case var path when path.StartsWith("/template/new/"):
                    using (var payload = JsonDocument.Parse(body))
                    {
                        Require(!payload.RootElement.GetProperty("override").GetBoolean(), "must not overwrite");
                        if (++publishes == 2) code = 500;
                        else published.Add(payload.RootElement.GetProperty("name").GetString()!);
                    }
                    text = "{\"template_id\":\"mock-id\"}";
                    break;
                case var path when path.StartsWith("/Project/"):
                    if (request.Method == HttpMethod.Delete) deletes++;
                    break;
                default: code = 404; break;
            }
            return new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(text) };
        };
        var seen = new List<GalleryImportRun>();
        TemplateGalleryImportService.ProgressChanged += () => seen.Add(TemplateGalleryImportService.LastRun!);
        var first = TemplateGalleryImportService.ImportAllAsync("mock");
        var busy = await TemplateGalleryImportService.ImportAllAsync("mock");
        start.SetResult();
        var run = await first;
        Require(busy.IsRunning && run.Items.Count == 5 && run.Items.Count(i => i.Status == TemplateImportStatus.Failed) == 1, "failure or concurrency");
        Require(seen.Count(s => s.CurrentTitle != null) == 5 && !seen.Last().IsRunning, "progress");
        var retry = await TemplateGalleryImportService.ImportAllAsync("mock");
        var filled = retry.Items.Single(i => i.Status == TemplateImportStatus.Success);
        Require(filled.TemplateId == "answersheet" && retry.Items.Count(i => i.Status == TemplateImportStatus.Skipped) == 4 &&
            uploads == 6 && deletes == 6 && compilers == 6, "next startup fills only the missing template");
        var skipped = await TemplateGalleryImportService.ImportAllAsync("mock");
        Require(skipped.Items.Count == 5 &&
            skipped.Items.All(i => i.Status == TemplateImportStatus.Skipped) && uploads == 6, "automatic restart skips existing templates");
        unsupported = true;
        var stopped = await TemplateGalleryImportService.ImportAllAsync("mock");
        Require(stopped.NotSupportedReason != null && uploads == 6, "server 404");
        var info = TemplateLibraryService.GetGalleryTemplate("pku-master")!;
        var created = await TemplateLibraryService.CreateProjectFromTemplateAsync(info, "mock");
        Require(created.Status == TemplateCreateStatus.Created && !created.CompilerSetupFailed && compilers == 7, "compiler");
        failSettings = true;
        var partial = await TemplateLibraryService.CreateProjectFromTemplateAsync(info, "mock");
        Require(partial.Status == TemplateCreateStatus.Created && partial.CompilerSetupFailed && uploads == 8 && deletes == 6, "no duplicate on compiler failure");
        failSettings = false;
        var journal = TemplateLibraryService.GetGalleryTemplate("jr-tog")!;
        Require(journal.Engine == "pdflatex" && TemplateLibraryService.GetGalleryTemplate("jr-../tog") == null, "journal engine and id");
        var submitted = await TemplateLibraryService.CreateProjectFromTemplateAsync(journal, "journal");
        Require(submitted.Status == TemplateCreateStatus.Created && !submitted.CompilerSetupFailed && compilers == 9 && pdfSet, "pdfLaTeX compiler");
        Console.WriteLine("PASS: progress, concurrency, automatic retry without overwrite, cleanup, duplicates, 404, creation and compiler fallback");
    }
}
