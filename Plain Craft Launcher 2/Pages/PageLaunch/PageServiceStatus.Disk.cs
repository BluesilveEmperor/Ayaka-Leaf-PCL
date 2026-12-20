using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.App;
using PCL.Core.Ayakaleaf;
using PCL.Core.UI;
using static PCL.Core.Ayakaleaf.DiskMaintenanceService;

namespace PCL;

public partial class PageServiceStatus
{
    private CancellationTokenSource? _scan;
    private DiskSnapshot? _disk;
    private bool _diskChanging;

    // du 遍历项目目录，仅在进入页面、手动刷新或操作完成后运行。
    private async Task ScanDisksAsync(string? message = null)
    {
        if (_diskChanging) return;
        _scan?.Cancel();
        using var cts = new CancellationTokenSource();
        _scan = cts;
        _disk = null;
        BtnMigrate.IsEnabled = BtnClean.IsEnabled = BtnCompact.IsEnabled = false;
        LabDiskStatus.Text = message ?? "正在分析磁盘…";
        try
        {
            if (!Config.Ayakaleaf.Deployed)
                throw new InvalidOperationException("部署完成后可查看磁盘占用。");
            var snapshot = await ScanAsync(cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            _disk = snapshot;
            LabDiskTotal.Text = FormatSize(snapshot.TotalBytes);
            LabDiskFree.Text = FormatSize(snapshot.FreeBytes);
            LabDiskPath.Text = snapshot.Directory;
            LabDiskWarning.Text = snapshot.Warning ?? "";
            LabDiskWarning.Visibility = snapshot.Warning == null ? Visibility.Collapsed : Visibility.Visible;
            DiskRows.Children.Clear();
            DiskRows.RowDefinitions.Clear();
            AddRow("用途", "磁盘文件", "卷内已用", true);
            foreach (var disk in snapshot.Disks)
            {
                var title = disk.Name switch
                {
                    "storage" => "镜像与容器",
                    "overleaf_data" => "Overleaf 数据",
                    "overleaf_logs" => "服务日志",
                    "mongo_data" => "MongoDB",
                    "redis_data" => "Redis",
                    "git_bridge_data" => "Git-Bridge",
                    "swap" => "交换空间",
                    _ => disk.Name
                };
                AddRow(title, FormatSize(disk.FileBytes), FormatSize(disk.UsedBytes));
            }
            LabDiskGap.Text = (snapshot.EstimatedGap is long gap
                ? $"已测磁盘内外相差 {FormatSize(gap)}，含文件系统开销。压缩后实际回收量以 Windows 为准。"
                : "暂时无法读取卷内用量。") +
                $" 另有 {FormatSize(snapshot.ArchiveBytes)} 离线镜像包，未计入虚拟磁盘。";
            string Metric(string key) => FormatSize(snapshot.Metrics.TryGetValue(key, out var n) ? n : null);
            LabCacheDetail.Text = $"编译目录 {Metric("data.compiles")}　输出 {Metric("data.output")}\n" +
                $"资源缓存 {Metric("data.cache")}　历史记录 {Metric("data.history")}";
            LabPolicy.Text = $"清理范围为 {CacheHours} 小时未改动的编译与资源缓存、{OutputMinutes} 分钟前的旧输出。" +
                "保留每个项目的最新输出。可在「设置 → Ayakaleaf → 磁盘维护」调整。";
            LabExpired.Text = Metric("eligible");
            BtnClean.IsEnabled = snapshot.Metrics.GetValueOrDefault("count") > 0;
            BtnClean.Text = snapshot.Idle ? "清理过期缓存" : "停止并清理";
            BtnCompact.IsEnabled = BtnMigrate.IsEnabled = snapshot.Idle;
            LabDiskStatus.Text = (message == null ? $"分析时间 {DateTime.Now:HH:mm:ss}。" : message + "\n") +
                (!snapshot.Metrics.ContainsKey("eligible") ? "数据卷未挂载或统计不可用，无法清理。"
                    : !BtnClean.IsEnabled ? "暂无符合条件的缓存。" : "") +
                (snapshot.Idle ? "" : "压缩或迁移前请停止所有容器并刷新。");
        }
        catch (Exception) when (cts.IsCancellationRequested) { }
        catch (Exception ex)
        {
            LabDiskStatus.Text = (message == null ? "" : message + "\n") + ex.Message;
            LabDiskTotal.Text = LabDiskFree.Text = LabExpired.Text = "—";
            LabDiskPath.Text = LabDiskGap.Text = LabCacheDetail.Text = LabPolicy.Text = "";
            LabDiskWarning.Visibility = Visibility.Collapsed;
            DiskRows.Children.Clear();
            DiskRows.RowDefinitions.Clear();
        }
        finally
        {
            if (ReferenceEquals(cts, _scan)) _scan = null;
        }
    }

    private void AddRow(string name, string file, string used, bool header = false)
    {
        var row = DiskRows.RowDefinitions.Count;
        DiskRows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string[] cells = [name, file, used];
        for (var i = 0; i < cells.Length; i++)
        {
            var label = new TextBlock
            {
                Text = cells[i], Margin = new Thickness(0, 3, 0, 3),
                TextAlignment = i == 0 ? TextAlignment.Left : TextAlignment.Right,
                FontWeight = header ? FontWeights.SemiBold : FontWeights.Normal,
                FontSize = 12.5, TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(label, row);
            Grid.SetColumn(label, i);
            DiskRows.Children.Add(label);
        }
    }

    private async void BtnScan_Click(object sender, MouseButtonEventArgs e) => await ScanDisksAsync();

    private async void BtnClean_Click(object sender, MouseButtonEventArgs e)
    {
        if (_disk is not { } disk || _diskChanging) return;
        var compact = Config.Ayakaleaf.CompactVhdxOnStop;
        if (ModMain.MyMsgBox(
                (disk.Idle ? "" : "将停止本机服务，当前编辑和编译会中断。请先保存，清理后需手动启动。\n\n") +
                $"本次扫描发现约 {LabExpired.Text} 过期缓存。执行时会重新检查所有项目，清理 {CacheHours} 小时未改动的编译与资源缓存，以及 {OutputMinutes} 分钟前的旧版输出。\n\n" +
                "保留最新输出、项目文件和历史。下次编译可能稍慢。" +
                (compact ? "随后将尝试压缩虚拟磁盘，可能需要管理员确认。" : "要释放 Windows 空间，可在清理后压缩磁盘。"),
                "清理过期缓存", disk.Idle ? "清理" : "停止并清理", "取消", isWarn: true) != 1) return;
        await ChangeDisksAsync(async progress =>
        {
            if (disk.Idle) return await MaintainIdleAsync(true, compact, progress);
            var result = "";
            await AyakaleafService.StopAsync(msg => { result = msg; progress(msg); }, cleanCache: true);
            return "服务已停止。" + result;
        });
    }

    private async void BtnCompact_Click(object sender, MouseButtonEventArgs e)
    {
        if (_disk?.Idle != true || _diskChanging) return;
        if (ModMain.MyMsgBox("将释放当前 WSLC 会话并压缩存储盘和 Ayakaleaf 数据卷。需要管理员确认，期间请勿启动容器。",
                "压缩虚拟磁盘", "压缩", "取消") == 1)
            await ChangeDisksAsync(progress => MaintainIdleAsync(false, true, progress));
    }

    private async void BtnMigrate_Click(object sender, MouseButtonEventArgs e)
    {
        if (_disk is not { Idle: true } disk || _diskChanging) return;
        var target = SystemDialogs.SelectFolder("选择其他本地磁盘上的存储目录");
        if (string.IsNullOrWhiteSpace(target)) return;
        if (ModMain.MyMsgBox($"将迁移当前 Windows 用户的整个 WSLC 默认会话，包括其他已停止的容器。\n\n原目录 {disk.Directory}\n目标根目录 {target}\n预计复制 {FormatSize(disk.TotalBytes)}。\n\n" +
                "请先备份并关闭其他 WSLC 工具。校验通过后将切换存储位置，原目录保留作备份，暂时仍占空间。迁移期间请勿退出启动器。",
                "迁移存储位置", "复制并切换", "取消", isWarn: true) != 1) return;
        await ChangeDisksAsync(progress => WslcStorageMigration.MigrateAsync(disk.Directory, target, progress));
    }

    private async Task ChangeDisksAsync(Func<Action<string>, Task<string>> action)
    {
        if (_diskChanging) return;
        _diskChanging = true;
        DiskActions.IsEnabled = BtnRestart.IsEnabled = BtnRefresh.IsEnabled = false;
        string result;
        try
        {
            var progress = new Progress<string>(text => LabDiskStatus.Text = text);
            result = await action(((IProgress<string>)progress).Report);
        }
        catch (Exception ex)
        {
            result = "维护未完成。" + ex.Message;
            ModBase.Log(ex, "[Ayakaleaf] 磁盘维护失败", ModBase.LogLevel.Normal);
        }
        finally
        {
            _diskChanging = false;
            DiskActions.IsEnabled = BtnRestart.IsEnabled = BtnRefresh.IsEnabled = true;
        }
        LabDiskStatus.Text = result;
        if (IsVisible)
        {
            _ = RefreshAsync();
            await ScanDisksAsync(result);
        }
    }
}
