// Exercise the actual page markup, event handlers and service, without a running launcher or network.
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using PCL.Core.Ayakaleaf;
using PCL.Core.Ayakaleaf.Collab;
namespace PCL.Core.Logging
{
    static class LogWrapper { public static void Warn(Exception e, string tag, string message) => Console.WriteLine(e); }
}
namespace PCL.Core.Ayakaleaf.Collab
{
    static class ChildProcessJob { public static void Assign(System.Diagnostics.Process child) => throw new NotSupportedException(); }
}

namespace PCL.Core.Ayakaleaf
{
    static class AyakaleafService
    {
        public const string OverleafContainer = "test";
        public static Task<string> PackageRestore => Task.FromResult("");
    }
    static class DiskMaintenanceService
    {
        public static IDisposable BeginOperation() => new MemoryStream();
    }
    record WslResult(int ExitCode, string Stdout, string Stderr = "")
    {
        public bool IsSuccess => ExitCode == 0;
    }
    static class WslcInterop
    {
        public static string? FindExe() => null;
        public static bool Installed, Offline, Stopped, Updated;
        public static int Writes;
        const string Local = """
            name collection-pictures
            category Collection
            depend pgf
            name pgf
            category Package
            shortdesc Graphics, pictures, diagrams
             texmf-dist/tex/latex/pgf/tikz.sty
            name texlive.infra
            category TLCore
            name a2ping.x86_64-linux
            category Package
            """;
        const string Extra = "name extra\ncategory Package\n RELOC/tex/latex/extra/art.sty\n";
        public static Task<WslResult> RunAsync(string cmd, int timeout, CancellationToken ct)
        {
            if (Stopped) return Task.FromResult(new WslResult(1, "", "WSLC_E_CONTAINER_NOT_RUNNING"));
            if (cmd.Contains("--remote"))
                return Task.FromResult(Offline ? new WslResult(1, "", "cannot download") :
                    new WslResult(0, Local + "\n" + Extra + "name extra\nshortdesc Extra tools\n"));
            var filler = string.Concat(Enumerable.Range(1, 26).Select(i => $"name fixture{i}\ncategory Package\n"));
            return Task.FromResult(new WslResult(0, Local + "\n" + filler + (Installed ? Extra : "")));
        }
        public static Task<WslResult> RunStreamingAsync(string cmd, Action<string> line, Action<string>? error,
            int timeout, CancellationToken ct)
        {
            Writes++;
            if (cmd.EndsWith("install extra"))
            {
                if (!Updated) return Task.FromResult(new WslResult(1, "", "tlmgr itself needs to be updated"));
                Installed = true;
            }
            else if (cmd.EndsWith("update --self")) Updated = true;
            else if (cmd.EndsWith("remove extra")) Installed = false;
            else throw new InvalidOperationException(cmd);
            return Task.FromResult(new WslResult(0, ""));
        }
    }
}

namespace PCL
{
    public class MyPageRight : AdornerDecorator
    {
        public static readonly DependencyProperty PanScrollProperty =
            DependencyProperty.Register(nameof(PanScroll), typeof(MyScrollViewer), typeof(MyPageRight));
        public MyScrollViewer PanScroll
        {
            get => (MyScrollViewer)GetValue(PanScrollProperty);
            set => SetValue(PanScrollProperty, value);
        }
    }
    public class MyScrollViewer : ScrollViewer;
    public class MyCard : ContentControl { public string Title { get; set; } = ""; }
    public class MyTextBox : TextBox { public string HintText { get; set; } = ""; }
    public class MyButton : Button
    {
        public enum ColorState { Normal, Highlight, Red }
        public ColorState ColorType { get; set; }
        public string Text { get; set; } = "";
        public void Press() { if (!IsEnabled) throw new Exception("disabled: " + Text); OnClick(); }
    }
    static class ModMain
    {
        public static int MyMsgBox(string text, string title, string yes, string no, bool isWarn) => 1;
    }
    static class Program
    {
        static void Check(bool value, string title)
        {
            if (!value) throw new Exception(title);
            Console.WriteLine("PASS: " + title);
        }
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            var p = new PagePackages();
            var window = new Window { Content = p, ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
            window.Show();
            window.UpdateLayout();
            MyButton Action() => (MyButton)((DockPanel)p.PanResults.Children[0]).Children[0];
            p.BtnRefresh.Press();
            Check(p.LabPage.Text.Contains("27") && p.PanResults.Children.Count == 25, "paging and platform filtering");
            p.BtnNext.Press();
            Check(p.PanResults.Children.Count == 2, "last page");
            p.TextKeyword.Text = "tikz.sty";
            p.BtnSearch.Press();
            Check(p.PanResults.Children.Count == 1 && !Action().IsEnabled, "file owner and collection protection");
            Check(!PackageManagerService.RemoveAsync("pgf").Result.Success &&
                !PackageManagerService.InstallAsync(["--all"]).Result.Success && WslcInterop.Writes == 0, "backend guard");
            p.TextKeyword.Text = "extra";
            p.BtnAvailable.Press();
            Check(Action().Text == "安装", "remote catalog");
            p.BtnAll.Press();
            Action().Press();
            Check(Action().Text == "卸载" && WslcInterop.Installed && WslcInterop.Writes == 3 &&
                PackageManagerService.TrackedPackages().Contains("extra"), "update, retry, verify and remember");
            WslcInterop.Installed = false;
            Check(PackageManagerService.RestoreAsync(default).Result.Success && WslcInterop.Installed, "restore after rebuild");
            Action().Press();
            Check(Action().Text == "安装" && !WslcInterop.Installed &&
                !PackageManagerService.TrackedPackages().Contains("extra"), "second click removes and forgets");
            WslcInterop.Offline = true;
            p.TextKeyword.Text = "pictures";
            p.BtnRefresh.Press();
            Check(p.LabStatus.Text.Contains("仅显示已安装") && p.PanResults.Children.Count == 1, "offline local fallback");
            WslcInterop.Stopped = true;
            p.BtnRefresh.Press();
            Check(p.LabStatus.Text.Contains("启动 Ayakaleaf") && p.PanResults.Children.Count == 0, "service stopped");
            app.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(p.LabStatus.Text.Contains("启动 Ayakaleaf"), "late progress cannot replace the current status");
            window.Close();
            WslcInterop.Stopped = WslcInterop.Offline = false;
            TestGuest();
            app.Shutdown();
        }
        private static void TestGuest()
        {
            var online = false;
            string? loggedIn = null;
            var host = new CollabPackageHost("host@example.com", _ => online, email => loggedIn = email);
            var req = new CollabPackageHost.Request("install", "extra", "available", "", 1,
                new string('a', 24), "editor.234a@collab.ayaka.local", new string('b', 24), "project\nsecond", "host@example.com", true);
            CollabPackageHost.Reply Run(CollabPackageHost.Request r) =>
                host.HandleAsync(Guid.NewGuid(), r, default).GetAwaiter().GetResult();
            int writes = WslcInterop.Writes;
            Check(Run(req with { Action = "guest-login", Allowed = false }).Ok && loggedIn == req.Email &&
                  Run(req with { Action = "guest-login", Email = "other@example.com" }).Denied,
                  "login notification independent of editor membership");
            int start = File.Exists(CollabPackageHost.LogPath) ? File.ReadLines(CollabPackageHost.LogPath).Count() : 0;
            Check(Run(req).Denied, "offline peer blocked");
            online = true;
            Check(Run(req with { Allowed = false }).Denied && Run(req with { Owner = req.Email }).Denied &&
                  Run(req with { Email = "other@example.com" }).Denied, "read-only, guest-owned, non-guest blocked");
            Check(!Run(req).Ok && !Run(req with { Name = "--all" }).Ok &&
                !Run(req with { Action = "remove", Name = "pgf" }).Ok && WslcInterop.Writes == writes,
                "missing catalog, invalid option and protected package blocked");
            Check(Run(req with { Action = "list" }).Total == 1 && Run(req).Ok && WslcInterop.Installed,
                "guest list and install");
            Check(Run(req with { Action = "remove" }).Ok && !WslcInterop.Installed, "guest removal");
            var log = File.ReadLines(CollabPackageHost.LogPath).Skip(start).ToList();
            Check(log.All(s => s.Contains("project second")) && log.Count(s => s.Contains(req.Email)) == 14 &&
                log.Single(s => s.Contains("other@example.com")).Contains("拒绝") &&
                log.Count(s => s.Contains("拒绝")) == 4 && log.Count(s => s.Contains("成功")) == 3 &&
                log.Count(s => s.Contains("开始")) == 5 && log.Count(s => s.Contains("失败")) == 3,
                "single-line host audit for denied, failed and completed operations");
        }
    }
}
