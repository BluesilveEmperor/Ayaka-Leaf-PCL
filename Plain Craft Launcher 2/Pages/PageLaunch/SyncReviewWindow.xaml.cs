using System;
using System.ComponentModel;
using System.IO;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using PCL.Core.Ayakaleaf.Agent;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using PCL.Core.Ayakaleaf;
using Sync = PCL.Core.Ayakaleaf.FolderSyncService;

namespace PCL;

public partial class SyncReviewWindow
{
    private readonly SyncBinding _binding;
    private SyncConflict[] _items = [];
    private SyncReview? _review;
    private bool _busy;
    private bool _dirty;

    public SyncReviewWindow(SyncBinding binding)
    {
        InitializeComponent();
        _binding = binding;
        Heading.Text = binding.ProjectName + "  ·  同步活动与冲突处理";
        Loaded += (_, _) => RefreshList();
        Closing += OnClosing;
    }

    private void RefreshList()
    {
        try
        {
            ReadActivity();
            _items = Sync.GetConflicts(_binding).ToArray();
            _review = null;
            _dirty = false;
            Choices.ItemsSource = _items.Select(item =>
                $"{item.AtUtc.ToLocalTime():MM-dd HH:mm:ss}    {item.Path}    {(item.Draft != null ? "已存草稿" : "")}").ToArray();
            ConflictsTab.Header = $"待处理冲突  ({_items.Length})";
            ConflictsTab.IsEnabled = _items.Length > 0;
            if (_items.Length == 0)
            {
                Tabs.SelectedIndex = 1;
                Status.Text = "没有待合并的文本冲突。二进制文件请在本地核对副本。";
            }
            else Choices.SelectedIndex = 0;
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private void ReadActivity() => Events.ItemsSource = Sync.GetActivity(_binding).Select(e => new
    {
        Time = e.AtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), e.Action, e.Path, e.Detail
    }).ToArray();

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy && SaveChanges()) RefreshList();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_busy || !SaveChanges()) e.Cancel = true;
    }

    private bool SaveChanges()
    {
        if (_review == null || !_dirty) return true;
        try
        {
            Sync.SaveDraft(_binding, _review, Draft.Text);
            _dirty = false;
            Status.Text = "草稿已保存到本机。";
            return true;
        }
        catch (Exception ex) { Status.Text = ex.Message; return false; }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _dirty = true;
        SaveChanges();
    }

    private async void Choose_Click(object sender, SelectionChangedEventArgs e)
    {
        if (Choices.SelectedIndex < 0 || _busy) return;
        if (!SaveChanges())
        {
            _busy = true;
            Choices.SelectedIndex = Array.FindIndex(_items, x => x.Id == _review?.Conflict.Id);
            _busy = false;
            return;
        }
        await LoadSelectedAsync();
    }

    private async void Reload_Click(object sender, RoutedEventArgs e)
    {
        if (SaveChanges()) await LoadSelectedAsync();
    }

    private async Task LoadSelectedAsync()
    {
        if (_busy || Choices.SelectedIndex < 0) return;
        _busy = true;
        PanelReview.IsEnabled = false;
        var item = _items[Choices.SelectedIndex];
        _review = null;
        Original.Text = item.Original ?? "无共同原文，使用全文对照。";
        LocalCopy.Text = item.Local;
        Server.Text = Draft.Text = "";
        RemoteLabel.Text = "协作版本";
        Info.Text = "保留副本  ·  " + item.Backup;
        Status.Text = "正在读取协作版本…";
        try
        {
            var review = await Sync.OpenReviewAsync(_binding, item.Id);
            Server.Text = review.Remote.Text;
            RemoteLabel.Text = $"协作版本  ·  v{review.Remote.Version}";
            Draft.Text = review.Draft;
            _review = review;
            _dirty = false;
            Status.Text = review.Rebased && !review.Remote.Writable ?
                "协作版本有更新。当前显示草稿原先对照的版本，请先处理标记，再重新对照。" :
                review.Rebased ? "已用最新协作版本重新对照草稿，请核对后再提交。" :
                "独立修改已合入草稿。段落按钮依次处理第一处冲突，也可以直接编辑草稿。";
            Locate();
        }
        catch (Exception ex)
        {
            // 断网或文件被改名时仍可找回已经保存的草稿，但不能向旧地址提交。
            SyncConflict? saved = null;
            try { saved = Sync.GetConflicts(_binding).FirstOrDefault(x => x.Id == item.Id); }
            catch (Exception readError) { Status.Text = readError.Message; return; }
            if (saved?.Draft != null && saved.Compared != null)
            {
                Server.Text = saved.Compared.Text;
                RemoteLabel.Text = "上次对照  ·  离线副本";
                Draft.Text = saved.Draft;
                _review = new SyncReview(saved, saved.Compared with { Writable = false }, saved.Draft, false);
            }
            Status.Text = ex.Message;
        }
        finally
        {
            PanelReview.IsEnabled = true;
            Draft.IsReadOnly = _review == null;
            UpdateSummary();
            _busy = false;
        }
    }

    private void Draft_Changed(object sender, TextChangedEventArgs e)
    {
        if (_review == null) return;
        _dirty = true;
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        bool blocked = SyncTextMerge.Unresolved(Draft.Text);
        PreviewPdf.IsEnabled = Submit.IsEnabled = _review?.Remote.Writable == true && !blocked;
        Summary.Text = _review == null ? "请重新对照" : blocked ? "仍有冲突标记，暂不可提交" :
            _review.Remote.Writable ? "提交后项目成员将看到修改" : "当前版本仅可保存草稿";
    }

    private void Locate()
    {
        int index = Draft.Text.IndexOf(SyncTextMerge.Start, StringComparison.Ordinal);
        if (index < 0) return;
        Draft.Select(index, SyncTextMerge.Start.Length);
        Draft.ScrollToLine(Draft.GetLineIndexFromCharacterIndex(index));
    }

    private void Locate_Click(object sender, RoutedEventArgs e) => Locate();

    private void Resolve_Click(object sender, RoutedEventArgs e)
    {
        if (_review == null) return;
        bool? side = (((Button)sender).Tag as string) switch { "local" => true, "remote" => false, _ => null };
        Draft.Text = SyncTextMerge.ChooseNext(Draft.Text, side);
        Locate();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        if (Choices.SelectedIndex < 0 || MessageBox.Show(this,
            "将此项标为已处理并移除本机草稿？原始冲突副本会保留，协作项目不变。",
            "标为已处理", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        try
        {
            Sync.DismissConflict(_binding, _items[Choices.SelectedIndex].Id);
            RefreshList();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (_review == null || _busy || !SaveChanges()) return;
        _busy = true;
        PanelReview.IsEnabled = false;
        Status.Text = "正在本机服务的临时工作区试编译…";
        try
        {
            var pdf = await OverleafProjectContentService.PreviewMergeAsync(_binding, _review, Draft.Text);
            using var viewer = new WebView2();
            var window = new Window
            {
                Owner = this, Title = "草稿预览 · " + _review.Conflict.Path, Width = 860, Height = 720,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = viewer
            };
            window.Loaded += async (_, _) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ayakaleaf", "Preview"));
                    if (!window.IsLoaded) return;
                    await viewer.EnsureCoreWebView2Async(env);
                    const string uri = "https://preview.invalid/draft.pdf";
                    viewer.CoreWebView2.AddWebResourceRequestedFilter(uri, CoreWebView2WebResourceContext.All);
                    viewer.CoreWebView2.WebResourceRequested += (_, args) =>
                        args.Response = env.CreateWebResourceResponse(new MemoryStream(pdf, false), 200, "OK",
                            "Content-Type: application/pdf\r\nCache-Control: no-store");
                    viewer.CoreWebView2.Navigate(uri);
                }
                catch (Exception ex)
                {
                    Status.Text = ex.Message;
                    if (window.IsLoaded) window.Close();
                }
            };
            Status.Text = "试编译成功。草稿尚未提交。";
            window.ShowDialog();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { _busy = false; PanelReview.IsEnabled = true; }
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (_review == null || MessageBox.Show(this, $"将草稿提交至「{_review.Conflict.Path}」？所有协作者将看到修改。",
            "提交合并", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        _busy = true;
        PanelReview.IsEnabled = false;
        bool done = false;
        try
        {
            await Sync.ApplyReviewAsync(_binding, _review, Draft.Text);
            done = true;
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { _busy = false; PanelReview.IsEnabled = true; }
        if (done) RefreshList();
    }
}
