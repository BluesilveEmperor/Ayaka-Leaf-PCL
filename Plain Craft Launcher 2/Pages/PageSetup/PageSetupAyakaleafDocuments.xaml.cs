using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Ayakaleaf;

namespace PCL;

public partial class PageSetupAyakaleafDocuments
{
    public PageSetupAyakaleafDocuments()
    {
        InitializeComponent();
    }

    protected override void Reload()
    {
        var cfg = Config.Ayakaleaf;
        // Pandoc 文档导入：镜像已内置，状态行异步刷新（见 RefreshPandocStatusAsync）
        _ = RefreshPandocStatusAsync();

        // 文献引用
        CheckZotero.SetChecked(cfg.EnableZotero, false);
        TextZoteroClientId.Text = cfg.ZoteroClientId;
        TextZoteroClientSecret.Password = cfg.ZoteroClientSecret;
        CheckMendeley.SetChecked(cfg.EnableMendeley, false);
        TextMendeleyClientId.Text = cfg.MendeleyClientId;
        TextMendeleyClientSecret.Password = cfg.MendeleyClientSecret;
    }

    /// <summary>
    ///     异步刷新 Pandoc 导入状态行：
    ///     服务未启动 → 提示启动后检测；已启动且尚未探测 → 执行探测；
    ///     已有探测结果 → 直接展示（容器运行期间结果不会变化）。
    /// </summary>
    private bool _pandocRefreshing;

    private async Task RefreshPandocStatusAsync()
    {
        if (_pandocRefreshing)
            return;
        _pandocRefreshing = true;
        try
        {
            if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer))
            {
                LabPandocStatus.Text = Lang.Text("Setup.Ayakaleaf.Pandoc.ServiceOffline");
                return;
            }
            LabPandocStatus.Text = Lang.Text("Setup.Ayakaleaf.Pandoc.Checking");
            if (ImportPipelineConfig.PandocAvailable == null)
                await ImportPipelineConfig.ProbeAsync();
            LabPandocStatus.Text = ImportPipelineConfig.PandocAvailable == true
                ? $"{Lang.Text("Setup.Ayakaleaf.Pandoc.Available")}（{ImportPipelineConfig.PandocVersion}）"
                : Lang.Text("Setup.Ayakaleaf.Pandoc.Unavailable");
        }
        catch (Exception)
        {
            // 状态刷新失败不阻塞设置页
            LabPandocStatus.Text = Lang.Text("Setup.Ayakaleaf.Pandoc.Unavailable");
        }
        finally
        {
            _pandocRefreshing = false;
        }
    }
}
