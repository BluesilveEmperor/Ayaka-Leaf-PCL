using System.Collections.Generic;
using System.Linq;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;
using PCL.Core.Ayakaleaf;

namespace PCL;

public partial class PageSetupAyakaleafBranding
{
    public PageSetupAyakaleafBranding()
    {
        InitializeComponent();
    }

    protected override void Reload()
    {
        var cfg = Config.Ayakaleaf;
        TextAppName.Text = cfg.AppName;
        TextNavTitle.Text = cfg.NavTitle;
        TextHeaderImageUrl.Text = cfg.HeaderImageUrl;
        TextHeaderImageUrlLight.Text = cfg.HeaderImageUrlLight;
        TextHeaderImageUrlDark.Text = cfg.HeaderImageUrlDark;

        // 界面语言（18 语言复选列表）
        BuildLanguageList();
    }

    /// <summary>
    ///     按镜像内置语言列表构建 18 语言复选列表：
    ///     en 固定勾选且禁用（绑定主端口），其余语言勾选状态取自 EnabledLanguages。
    /// </summary>
    private void BuildLanguageList()
    {
        PanLanguages.Children.Clear();
        var enabled = AyakaleafService.GetEnabledLanguages();
        foreach (var lang in AyakaleafService.SupportedLanguages)
        {
            var box = new MyCheckBox
            {
                Text = lang.NativeName,
                ToolTip = $"{lang.Name} · {lang.Code}",
                Height = 28,
                Tag = lang.Code,
            };
            if (lang.Code == "en")
            {
                // en 固定启用：默认语言绑定主端口，页脚/工作台语言切换的兜底目标
                box.SetChecked(true, false);
                box.IsEnabled = false;
            }
            else
            {
                box.SetChecked(enabled.Contains(lang.Code), false);
                box.Change += LanguageCheckBoxChange;
            }
            PanLanguages.Children.Add(box);
        }
    }

    /// <summary>
    ///     语言复选状态变化：按列表顺序重建 EnabledLanguages（en 固定首位）。
    ///     端口分配随语言列表变化，重启服务后容器会按新端口映射自动重建。
    /// </summary>
    private void LanguageCheckBoxChange(object senderRaw, bool user)
    {
        if (!user || ModAnimation.AniControlEnabled != 0)
            return;
        var codes = new List<string>();
        foreach (var box in PanLanguages.Children.OfType<MyCheckBox>())
        {
            if (box.Tag is not string code || code == "en") continue;
            if (box.Checked == true) codes.Add(code);
        }
        ConfigService.TrySetValue("AyakaleafEnabledLanguages",
            codes.Count > 0 ? "en," + string.Join(",", codes) : "en");
        HintService.Hint(Lang.Text("Setup.Ayakaleaf.RestartHint"), log: false);
    }
}
