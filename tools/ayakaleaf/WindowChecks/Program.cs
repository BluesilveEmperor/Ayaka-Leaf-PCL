using System.Windows;
using System.Windows.Threading;

namespace PCL;

// Real WPF windows without a WebView, user data, logins or a running Overleaf instance.
internal sealed class WorkbenchWindow : Window;
internal sealed class TemplateGalleryWindow : Window;
internal sealed class SyncBindingsWindow : Window;

internal static class Program
{
    private static T Open<T>() where T : Window, new()
    {
        var window = new T
        {
            Width = 1, Height = 1, Opacity = 0, ShowActivated = false,
            WindowStyle = WindowStyle.None, ShowInTaskbar = false
        };
        window.Show();
        return window;
    }

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.InvokeAsync(() => frame.Continue = false, DispatcherPriority.ApplicationIdle);
        Dispatcher.PushFrame(frame);
    }

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        Console.WriteLine("PASS: " + name);
    }

    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var main = Open<Window>();
        var requests = 0;
        var lifetime = new LauncherWindowLifetime(main, () => requests++);
        main.Closing += (_, e) =>
        {
            e.Cancel = true;
            lifetime.CloseLauncher();
        };

        var unused = new WorkbenchWindow();
        var other = Open<Window>();
        main.Close();
        Check(requests == 1, "unshown workbench and unrelated window do not keep the launcher alive");
        unused.Close();
        other.Close();

        var gallery = Open<TemplateGalleryWindow>();
        main.Close();
        Check(!main.IsVisible && gallery.IsVisible && requests == 1, "closing the launcher leaves the gallery open");
        var work = Open<WorkbenchWindow>();
        gallery.Close();
        Drain();
        Check(!main.IsVisible && work.IsVisible && requests == 1, "workbench created after hiding is retained");
        work.Close();
        Drain();
        Check(requests == 2, "last window requests exit exactly once");

        main.Show();
        work = Open<WorkbenchWindow>();
        work.WindowState = WindowState.Minimized;
        main.Close();
        Check(!main.IsVisible && requests == 2, "minimized workbench is still open");
        main.Show();
        work.Close();
        Drain();
        Check(main.IsVisible && requests == 2, "reopening the launcher cancels automatic exit");

        gallery = Open<TemplateGalleryWindow>();
        main.Close();
        gallery.Close();
        main.Show();
        Drain();
        Check(main.IsVisible && requests == 2, "restore before deferred check wins");

        work = Open<WorkbenchWindow>();
        var second = Open<WorkbenchWindow>();
        var sync = Open<SyncBindingsWindow>();
        main.Close();
        main.Show();
        main.Close();
        work.Close();
        second.Close();
        Drain();
        Check(sync.IsVisible && requests == 2, "sync manager outlives multiple workbenches");
        sync.Close();
        Drain();
        Check(requests == 3, "repeated hide and restore does not duplicate exit");

        main.Show();
        gallery = Open<TemplateGalleryWindow>();
        work = Open<WorkbenchWindow>();
        main.Close();
        gallery.Close();
        work.Close();
        Drain();
        Check(requests == 4, "simultaneous last closures are coalesced");
        app.Shutdown();
    }
}
