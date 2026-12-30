using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.Ayakaleaf;

namespace PCL;

public partial class PagePackages
{
    private enum Scope { Installed, Available, All }
    private const int PageSize = 25;
    private Scope _scope;
    private IReadOnlyList<TexPackageInfo>? _local, _remote;
    private IReadOnlyList<TexPackageInfo> _results = [];
    private CancellationTokenSource? _loading;
    private bool _changing;
    private int _page;

    public PagePackages()
    {
        InitializeComponent();
        Loaded += async (_, _) => { if (!_changing) await LoadAsync(true); };
        Unloaded += (_, _) => _loading?.Cancel();
        BtnInstalled.Click += async (_, _) => await SwitchAsync(Scope.Installed);
        BtnAvailable.Click += async (_, _) => await SwitchAsync(Scope.Available);
        BtnAll.Click += async (_, _) => await SwitchAsync(Scope.All);
        BtnRefresh.Click += async (_, _) => await LoadAsync(true);
        BtnSearch.Click += async (_, _) => await LoadAsync(false);
        TextKeyword.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            await LoadAsync(false);
        };
        BtnPrev.Click += (_, _) => RenderPage(_page - 1);
        BtnNext.Click += (_, _) => RenderPage(_page + 1);
        BtnPrevBottom.Click += (_, _) => RenderPage(_page - 1);
        BtnNextBottom.Click += (_, _) => RenderPage(_page + 1);
    }

    private async Task SwitchAsync(Scope scope)
    {
        _scope = scope;
        BtnInstalled.ColorType = scope == Scope.Installed ? MyButton.ColorState.Highlight : MyButton.ColorState.Normal;
        BtnAvailable.ColorType = scope == Scope.Available ? MyButton.ColorState.Highlight : MyButton.ColorState.Normal;
        BtnAll.ColorType = scope == Scope.All ? MyButton.ColorState.Highlight : MyButton.ColorState.Normal;
        await LoadAsync(false);
    }

    private async Task LoadAsync(bool refresh, string? feedback = null)
    {
        _loading?.Cancel();
        using var request = new CancellationTokenSource();
        _loading = request;
        var ct = request.Token;
        if (refresh) _local = _remote = null;
        PanResults.Children.Clear();
        PanPager.Visibility = Visibility.Collapsed;
        var warning = "";
        try
        {
            var recovery = AyakaleafService.PackageRestore;
            if (!recovery.IsCompleted)
            {
                LabStatus.Text = "正在恢复之前补装的宏包…";
                _local = null;
            }
            var restoreError = await recovery.WaitAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (restoreError.Length > 0) warning = "上次自动恢复未完成：" + restoreError;
            if (_local == null)
            {
                LabStatus.Text = "正在读取服务容器内的宏包…";
                var local = await PackageManagerService.ReadDatabaseAsync(false, ct);
                ct.ThrowIfCancellationRequested();
                _local = local;
            }

            IEnumerable<TexPackageInfo> items = _local;
            if (_scope != Scope.Installed)
            {
                if (_remote == null)
                {
                    LabStatus.Text = "正在读取在线包库，可切回“已安装”查看本地列表…";
                    try
                    {
                        var remote = await PackageManagerService.ReadDatabaseAsync(true, ct);
                        ct.ThrowIfCancellationRequested();
                        _remote = remote;
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested && _scope == Scope.All)
                    {
                        warning = "仅显示已安装的宏包。在线查询失败：" + ex.Message;
                    }
                }
                if (_remote != null)
                {
                    var available = _remote.ExceptBy(_local.Select(p => p.Name), p => p.Name, StringComparer.OrdinalIgnoreCase);
                    items = _scope == Scope.All ? _local.Concat(available) : available;
                }
            }
            _results = PackageManagerService.Filter(items, TextKeyword.Text);
            RenderPage(feedback == null ? 0 : _page);
            var summary = _results.Count == 0
                ? _scope == Scope.Installed ? "未找到已安装的宏包，可切换到“全部宏包”查询。" : "当前分类没有匹配的宏包。"
                : _scope == Scope.Installed ? "被其他宏包或集合依赖的项目已锁定。" : "安装时会自动补齐依赖。";
            LabStatus.Text = string.Join("\n", new[] { feedback, warning, summary }.Where(s => !string.IsNullOrEmpty(s)));
        }
        catch (Exception) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            LabStatus.Text = (feedback == null ? "" : feedback + "\n") + "读取失败：" + ex.Message;
        }
        finally
        {
            if (_loading == request) _loading = null;
        }
    }

    private void RenderPage(int index)
    {
        var pages = Math.Max(1, (_results.Count + PageSize - 1) / PageSize);
        _page = Math.Clamp(index, 0, pages - 1);
        LabPage.Text = $"共 {_results.Count} 项    第 {_page + 1} / {pages} 页";
        BtnPrev.IsEnabled = _page > 0;
        BtnNext.IsEnabled = _page + 1 < pages;
        PanPager.Visibility = Visibility.Visible;
        PanResults.Children.Clear();
        foreach (var item in _results.Skip(_page * PageSize).Take(PageSize))
            PanResults.Children.Add(BuildRow(item));
        PanBack.ScrollToHome();
    }

    private FrameworkElement BuildRow(TexPackageInfo item)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
        var text = new StackPanel { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = item.Name, FontWeight = FontWeights.SemiBold, FontSize = 13, TextWrapping = TextWrapping.Wrap
        });
        var detail = item.ShortDesc;
        var key = TextKeyword.Text.Trim();
        var file = item.Files.FirstOrDefault(f => f.Equals(key, StringComparison.OrdinalIgnoreCase) ||
            System.IO.Path.GetFileNameWithoutExtension(f).Equals(key, StringComparison.OrdinalIgnoreCase));
        if (file != null && !item.Name.Equals(key, StringComparison.OrdinalIgnoreCase))
            detail = file + (detail.Length == 0 ? "" : " · " + detail);
        if (detail.Length == 0) detail = string.Join("、", item.Files.Take(2));
        if (item.Protection != null) detail = item.Protection + (detail.Length == 0 ? "" : " · " + detail);
        if (detail.Length > 0)
            text.Children.Add(new TextBlock
            {
                Text = detail, FontSize = 11, Opacity = 0.72, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0)
            });

        var action = new MyButton
        {
            Height = 30, Width = 84, VerticalAlignment = VerticalAlignment.Center,
            Text = item.Protection != null ? "已安装" : item.Installed ? "卸载" : "安装",
            ColorType = item.Protection != null ? MyButton.ColorState.Normal :
                item.Installed ? MyButton.ColorState.Red : MyButton.ColorState.Highlight,
            IsEnabled = item.Protection == null
        };
        action.Click += async (_, _) => await ChangeAsync(item);
        DockPanel.SetDock(action, Dock.Right);
        row.Children.Add(action);
        row.Children.Add(text);
        return row;
    }

    private async Task ChangeAsync(TexPackageInfo item)
    {
        if (_changing || item.Protection != null) return;
        if (item.Installed && ModMain.MyMsgBox(
                $"确定卸载宏包 {item.Name} 吗？\n\n使用该宏包的项目可能无法编译，自动恢复清单也会移除此项。",
                "卸载宏包", "卸载", "取消", isWarn: true) != 1) return;

        _changing = true;
        PanBack.ScrollToHome();
        PanMain.IsEnabled = false;
        var verb = item.Installed ? "卸载" : "安装";
        LabStatus.Text = $"正在{verb} {item.Name}…";
        string message;
        try
        {
            var progress = new Progress<string>(line =>
            {
                if (_changing && _loading == null) LabStatus.Text = $"{item.Name}：{line}";
            });
            var result = item.Installed
                ? await PackageManagerService.RemoveAsync(item.Name, progress)
                : await PackageManagerService.InstallAsync([item.Name], progress);
            message = result.Success ? $"{item.Name} {result.Output}" : $"{item.Name} {verb}失败：{result.Output}";
        }
        catch (Exception ex) { message = $"{item.Name} {verb}时出错：{ex.Message}"; }
        try
        {
            // 重新读取完整本地快照，连同依赖关系和按钮的点击逻辑一起更新。
            _local = null;
            if (IsLoaded) await LoadAsync(false, message);
        }
        finally
        {
            _changing = false;
            PanMain.IsEnabled = true;
        }
    }
}
