using System.Windows;
using System.Windows.Input;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;
using PCL.Core.Ayakaleaf;

namespace PCL;

public partial class PageSetupAyakaleafSecurity
{
    private int _caExportBusy;

    public PageSetupAyakaleafSecurity()
    {
        InitializeComponent();
    }

    protected override void Reload()
    {
        var cfg = Config.Ayakaleaf;
        var regRadio = cfg.RegistrationMode switch
        {
            AyakaleafRegistrationMode.Open => RadioRegOpen,
            AyakaleafRegistrationMode.DomainList => RadioRegDomainList,
            _ => RadioRegClosed
        };
        regRadio.SetChecked(true, false);
        TextRegistrationDomains.Text = cfg.RegistrationDomains;
        CheckRecaptcha.SetChecked(cfg.EnableRecaptcha, false);
        TextRecaptchaSiteKey.Text = cfg.RecaptchaSiteKey;
        TextRecaptchaSecretKey.Password = cfg.RecaptchaSecretKey;
        CheckHibp.SetChecked(cfg.EnableHibp, false);
    }

    // ---------------- 本地 https 证书（仅限 localhost 的非 CA 叶证书） ----------------

    /// <summary>
    ///     导出本机 https 证书（CA）独立安装包：后台从服务容器取回当前证书 + 内嵌安装脚本打包为 zip，
    ///     完成后提示路径并在资源管理器中选中文件。证书每机生成，必须从本机容器取回（需先启动服务）。
    /// </summary>
    private void BtnExportCaCert_OnClick(object sender, MouseButtonEventArgs e)
    {
        if (Interlocked.Exchange(ref _caExportBusy, 1) == 1) return;
        LabCaCertExport.Visibility = Visibility.Visible;
        LabCaCertExport.Text = Lang.Text("Setup.Ayakaleaf.CaCert.Exporting");
        ModBase.RunInNewThread(() =>
        {
            try
            {
                var file = AyakaleafService.ExportCaCertPackageAsync().GetAwaiter().GetResult();
                ModBase.RunInUi(() =>
                {
                    HintService.Hint(Lang.Text("Setup.Ayakaleaf.CaCert.ExportedHint") + file, HintType.Success);
                    LabCaCertExport.Text = Lang.Text("Setup.Ayakaleaf.CaCert.Exported") + file;
                    ModBase.OpenExplorer(file);
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Ayakaleaf] 导出 CA 证书安装包失败");
                ModBase.RunInUi(() =>
                {
                    HintService.Hint(Lang.Text("Setup.Ayakaleaf.CaCert.ExportFailed") + ex.Message, HintType.Error);
                    LabCaCertExport.Text = ex.Message;
                });
            }
            finally
            {
                Interlocked.Exchange(ref _caExportBusy, 0);
            }
        }, "Ayakaleaf ExportCaCert");
    }

    private void RadioBoxChange(object senderRaw, ModBase.RouteEventArgs e)
    {
        var sender = (MyRadioBox)senderRaw;
        var gotCfg = sender.Tag?.ToString()?.Split("/") ?? System.Array.Empty<string>();
        if (ModAnimation.AniControlEnabled != 0 || gotCfg.Length < 2)
            return;
        ConfigService.TrySetValue(gotCfg[0], int.Parse(gotCfg[1]));
        HintService.Hint(Lang.Text("Setup.Ayakaleaf.RestartHint"), log: false);
    }
}
