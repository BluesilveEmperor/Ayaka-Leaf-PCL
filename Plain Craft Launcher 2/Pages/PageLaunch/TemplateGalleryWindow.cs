using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using PCL.Core.App;
using PCL.Core.Ayakaleaf;
using PCL.Core.Users;

namespace PCL;

/// <summary>本地画廊使用独立的虚拟站点。只向宿主传操作和包标识，不向页面传递会话。</summary>
public sealed class TemplateGalleryWindow : Window
{
    private const string Origin = "https://gallery.ayaka.invalid";
    private const string Home = Origin + "/index.html";
    private readonly WebView2 _web = new();
    private bool _closed;
    private bool _fallback;
    private bool _busy;

    public static void OpenGallery()
    {
        var current = System.Windows.Application.Current.Windows.OfType<TemplateGalleryWindow>().FirstOrDefault();
        if (current is null) new TemplateGalleryWindow().Show();
        else
        {
            if (current.WindowState == WindowState.Minimized) current.WindowState = WindowState.Normal;
            current.Activate();
        }
    }

    private TemplateGalleryWindow()
    {
        Title = "Ayaka Leaf · LaTeX 模板画廊";
        Width = Math.Min(1280, SystemParameters.WorkArea.Width);
        Height = Math.Min(850, SystemParameters.WorkArea.Height);
        MinWidth = 540;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = _web;
        Loaded += Initialize;
        Closed += (_, _) => { _closed = true; if (!_fallback) _web.Dispose(); };
    }

    private async void Initialize(object sender, RoutedEventArgs e)
    {
        Loaded -= Initialize;
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AyakaLeaf", "GalleryWebView");
            var env = await CoreWebView2Environment.CreateAsync(null, folder);
            if (_closed) return;
            await _web.EnsureCoreWebView2Async(env);
            if (_closed) return;
            var core = _web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.AddWebResourceRequestedFilter(Origin + "/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += Serve;
            core.ProcessFailed += (_, args) =>
            {
                if (args.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited
                    or CoreWebView2ProcessFailedKind.RenderProcessExited)
                    Dispatcher.InvokeAsync(ShowFallback);
            };
            core.NavigationCompleted += (_, args) =>
            {
                if (!args.IsSuccess) Dispatcher.InvokeAsync(ShowFallback);
            };
            core.WebMessageReceived += HandleMessage;
            core.NavigationStarting += (_, args) => args.Cancel = args.Uri != Home;
            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (!args.IsUserInitiated || !Uri.TryCreate(args.Uri, UriKind.Absolute, out var url) ||
                    url.Scheme != "https" || !url.IsDefaultPort || url.UserInfo.Length != 0 ||
                    url.Host is not ("cms-resources.apps.public.k8s.springernature.io" or
                        "ctan.org" or
                        "epubs.siam.org" or
                        "github.com" or
                        "journals.ieeeauthorcenter.ieee.org" or
                        "www.eg.org" or
                        "www.elsevier.com" or
                        "www.overleaf.com" or
                        "www.springernature.com")) return;
                try { Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception ex) { Reply("无法打开浏览器，请检查默认浏览器设置。" + ex.Message); }
            };
            core.Navigate(Home);
        }
        catch (Exception ex)
        {
            if (_closed) return;
            ModBase.Log(ex, "[Ayakaleaf] 模板画廊初始化失败");
            ShowFallback();
        }
    }

    private void ShowFallback()
    {
        if (_closed || _fallback) return;
        _fallback = true;
        Content = null;
        _web.Dispose();
        var panel = new StackPanel
        {
            Width = 410, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
        };
        panel.Children.Add(new TextBlock { Text = "LaTeX 模板画廊", FontSize = 24, FontWeight = FontWeights.Bold });
        panel.Children.Add(new TextBlock
        {
            Margin = new Thickness(0, 12, 0, 18), TextWrapping = TextWrapping.Wrap,
            Text = "启动器未能加载 WebView2。可保存独立画廊，用浏览器打开后搜索、预览并下载模板。"
        });
        var save = new Button { Content = "保存独立画廊（HTML）", Height = 36 };
        save.Click += (_, _) =>
        {
            var dialog = new SaveFileDialog { FileName = "Ayaka-Leaf-Gallery.html", Filter = "HTML (*.html)|*.html" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                File.WriteAllText(dialog.FileName, BuildOfflineHtml());
                save.Content = "已保存，可用浏览器打开";
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存失败"); }
        };
        var classic = new Button { Content = "进入经典内置模板库", Height = 36, Margin = new Thickness(0, 12, 0, 0) };
        classic.Click += (_, _) =>
        {
            // The classic template page lives in the launcher, which may have been hidden.
            ModMain.frmMain?.ShowWindowToTop();
            ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.Templates });
            Close();
        };
        panel.Children.Add(save);
        panel.Children.Add(classic);
        Content = panel;
    }

    internal static string BuildOfflineHtml()
    {
        static string Read(string file)
        {
            using var stream = Resource("/" + file) ?? throw new FileNotFoundException(file);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        var catalog = Read("catalog.js");
        var assets = new Dictionary<string, byte[][]>();
        using var json = JsonDocument.Parse(catalog[catalog.IndexOf('[')..(catalog.LastIndexOf(']') + 1)]);
        foreach (var row in json.RootElement.EnumerateArray())
        foreach (var variant in row.GetProperty("options").EnumerateObject())
        {
            if (!variant.Value.TryGetProperty("id", out var key)) continue;
            var id = key.GetString()!;
            var info = TemplateLibraryService.GetGalleryTemplate(id) ?? throw new FileNotFoundException(id);
            assets[id] = [TemplateLibraryService.LoadPreview(info) ?? [], TemplateLibraryService.ExportProjectZip(info)];
        }
        return Read("index.html")
            .Replace("<link rel=\"stylesheet\" href=\"gallery.css\">", "<style>" + Read("gallery.css") + "</style>")
            .Replace("<script src=\"catalog.js\"></script>",
                "<script>const localAssets=" + JsonSerializer.Serialize(assets) + ";\n" + catalog + "</script>")
            .Replace("<script src=\"gallery.js\"></script>", "<script>" + Read("gallery.js") + "</script>");
    }

    private static Stream? Resource(string path) =>
        System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Resources/ayakaleaf/gallery" + path))?.Stream;

    private void Serve(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var env = _web.CoreWebView2.Environment;
        var path = new Uri(e.Request.Uri).AbsolutePath;
        try
        {
            var mime = path switch
            {
                "/index.html" => "text/html; charset=utf-8",
                "/gallery.js" or "/catalog.js" => "text/javascript; charset=utf-8",
                "/gallery.css" => "text/css; charset=utf-8",
                _ => null
            };
            byte[]? bytes = null;
            if (mime != null)
            {
                using var file = Resource(path);
                if (file != null)
                {
                    using var buffer = new MemoryStream();
                    file.CopyTo(buffer);
                    bytes = buffer.ToArray();
                }
            }
            else if (path.StartsWith("/preview/", StringComparison.Ordinal) && path.EndsWith(".png", StringComparison.Ordinal))
            {
                var info = TemplateLibraryService.GetGalleryTemplate(path[9..^4]);
                if (info != null) bytes = TemplateLibraryService.LoadPreview(info);
                mime = "image/png";
            }
            if (bytes != null)
            {
                const string policy = "default-src 'none'; img-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; base-uri 'none'; form-action 'none'";
                e.Response = env.CreateWebResourceResponse(new MemoryStream(bytes, writable: false), 200, "OK",
                    $"Content-Type: {mime}\r\nCache-Control: no-store\r\nContent-Security-Policy: {policy}");
                return;
            }
        }
        catch (Exception ex) { ModBase.Log(ex, "[Ayakaleaf] 读取模板资源失败"); }
        e.Response = env.CreateWebResourceResponse(null, 404, "Not Found", "");
    }

    private void Reply(string message)
    {
        if (!_closed && !_fallback) _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { message }));
    }

    private async void HandleMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_busy || e.Source != Home || _web.CoreWebView2.Source != Home) return;
        _busy = true;
        try
        {
            using var json = JsonDocument.Parse(e.WebMessageAsJson);
            var data = json.RootElement;
            var action = data.GetProperty("action").GetString();
            if (action == "server")
            {
                if (!Config.Ayakaleaf.EnableTemplateGallery)
                {
                    Reply("请先在服务设置中开启模板画廊并重启服务。本地模板仍可使用。");
                    return;
                }
                var account = await AyakaleafAccountService.GetOrCreateAccountAsync(
                    LocalUserSession.Instance.Current?.UserName ?? "");
                var sid = await AyakaleafAccountService.LoginWithRecoveryAsync(account);
                if (!_closed) new WorkbenchWindow(account, sid, "/templates").Show();
                Reply("已打开工作台画廊。");
                return;
            }
            var id = data.GetProperty("id").GetString() ?? "";
            var template = TemplateLibraryService.GetGalleryTemplate(id)
                ?? throw new InvalidDataException("未找到本地模板包。");
            if (action == "export")
            {
                var dialog = new SaveFileDialog
                {
                    Filter = "ZIP (*.zip)|*.zip", DefaultExt = ".zip",
                    FileName = template.Title + ".zip", OverwritePrompt = true
                };
                if (dialog.ShowDialog(this) != true) { Reply("已取消保存。"); return; }
                await File.WriteAllBytesAsync(dialog.FileName, TemplateLibraryService.ExportProjectZip(template));
                Reply("已保存项目 ZIP，主文件为 " + template.Entry + "。");
                return;
            }
            if (action != "create") throw new InvalidOperationException("未知操作。");
            var name = data.GetProperty("projectName").GetString()?.Trim();
            if (name is { Length: > 100 } || name?.Any(char.IsControl) == true)
                throw new InvalidDataException("请检查项目名称。");
            var result = await TemplateLibraryService.CreateProjectFromTemplateAsync(
                template, LocalUserSession.Instance.Current?.UserName ?? "", name);
            if (result.Status != TemplateCreateStatus.Created)
            {
                Reply(result.Error ?? "创建失败，请确认服务已启动。");
                return;
            }
            if (_closed) return;
            try
            {
                new WorkbenchWindow(result.Account!, result.SessionId!, "/project/" + result.ProjectId).Show();
                Reply(result.CompilerSetupFailed
                    ? $"项目已创建，请在项目中手动选择 {template.Engine}。"
                    : "项目已创建，已打开工作台。");
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Ayakaleaf] 已创建模板项目，工作台打开失败");
                Reply("项目已创建，请从工作台项目列表打开，无需重复创建。");
            }
        }
        catch (Exception ex) { Reply("操作未完成。" + ex.Message); }
        finally { _busy = false; }
    }
}
