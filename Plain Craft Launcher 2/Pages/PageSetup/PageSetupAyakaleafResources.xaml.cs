using System.Windows;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Ayakaleaf;

namespace PCL;

public partial class PageSetupAyakaleafResources
{
    public PageSetupAyakaleafResources()
    {
        InitializeComponent();
    }

    protected override void Reload()
    {
        var cfg = Config.Ayakaleaf;
        // 资源限制（FR-002）：0 表示不限制
        TextMemoryLimit.Text = cfg.MemoryLimitMb.ToString();
        TextCpuLimit.Text = cfg.CpuLimitCores.ToString();

        // 磁盘维护
        CheckCompactVhdx.SetChecked(cfg.CompactVhdxOnStop, false);
        CheckCleanCache.SetChecked(cfg.CleanCacheOnStop, false);
        TextCacheHours.Text = DiskMaintenanceService.CacheHours.ToString();
        TextOutputMinutes.Text = DiskMaintenanceService.OutputMinutes.ToString();
        TextDiskLimit.Text = cfg.DiskWarningGiB.ToString();

        // 高级
        TextOverleafImage.Text = cfg.OverleafImage;
        TextAdvancedEnv.Text = cfg.AdvancedEnv;
    }

    private void DiskValueLostFocus(object sender, RoutedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled != 0 || sender is not MyTextBox box) return;
        var (min, max, previous) = box == TextCacheHours
            ? (1, 168, DiskMaintenanceService.CacheHours)
            : box == TextOutputMinutes ? (5, 90, DiskMaintenanceService.OutputMinutes)
            : (0, 10240, Config.Ayakaleaf.DiskWarningGiB);
        if (!int.TryParse(box.Text.Trim(), out var value) || value < min || value > max)
        {
            box.Text = previous.ToString();
            HintService.Hint($"{Lang.Text("Setup.Ayakaleaf.Disk.Range")} {min}–{max}", log: false);
            return;
        }
        if (box == TextCacheHours) Config.Ayakaleaf.CompileCacheHours = value;
        else if (box == TextOutputMinutes) Config.Ayakaleaf.OutputCacheMinutes = value;
        else Config.Ayakaleaf.DiskWarningGiB = value;
    }
}
