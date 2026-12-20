using System.Windows;
using System.Windows.Threading;

namespace PCL;

/// <summary>
/// The launcher hosts several independent windows on the same WPF dispatcher.
/// Only a user closing the launcher goes through here. Updates and session shutdown
/// continue to use the application's explicit exit path.
/// </summary>
internal sealed class LauncherWindowLifetime(Window launcher, Action requestExit)
{
    private bool _checkQueued;

    internal void CloseLauncher()
    {
        if (!WatchOpenWindows())
        {
            requestExit();
            return;
        }

        // Keep the main window's handle and services alive for single-instance activation.
        launcher.Hide();
    }

    private bool WatchOpenWindows()
    {
        var found = false;
        foreach (Window window in System.Windows.Application.Current.Windows)
        {
            // A minimized window is still visible to WPF. Ignore unshown windows and dialogs.
            if (window is not (WorkbenchWindow or TemplateGalleryWindow or SyncBindingsWindow)
                || !window.IsVisible) continue;

            window.Closed -= WorkspaceClosed;
            window.Closed += WorkspaceClosed;
            found = true;
        }
        return found;
    }

    private void WorkspaceClosed(object? sender, EventArgs e)
    {
        if (launcher.IsVisible || _checkQueued || launcher.Dispatcher.HasShutdownStarted) return;
        _checkQueued = true;
        // Wait until WPF removes the closed window. A gallery can open a new workbench
        // while the launcher is hidden. Re-scan instead of relying on an initial count.
        launcher.Dispatcher.InvokeAsync(() =>
        {
            _checkQueued = false;
            if (!launcher.IsVisible && !WatchOpenWindows()) requestExit();
        }, DispatcherPriority.Background);
    }
}
