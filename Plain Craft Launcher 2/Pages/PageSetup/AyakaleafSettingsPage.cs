using System.Windows;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;

namespace PCL;

public abstract class AyakaleafSettingsPage : MyPageRight
{
    protected AyakaleafSettingsPage()
    {
        Loaded += (_, _) =>
        {
            PanScroll = (MyScrollViewer)Child;
            PanScroll.ScrollToHome();
            // 每次进入只刷新当前页，避免初始化控件时回写设置。
            ModAnimation.AniControlEnabled++;
            try { Reload(); }
            finally { ModAnimation.AniControlEnabled--; }
        };
    }

    protected abstract void Reload();

    protected void CheckBoxChange(object senderRaw, bool user)
    {
        var sender = (MyCheckBox)senderRaw;
        if (ModAnimation.AniControlEnabled != 0)
            return;
        ConfigService.TrySetValue(sender.Tag?.ToString() ?? "", sender.Checked ?? false);
        if (user && sender.Tag is not ("AyakaleafCleanCacheOnStop" or "AyakaleafCompactVhdxOnStop"))
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.RestartHint"), log: false);
    }

    protected void SecretLostFocus(object sender, RoutedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled == 0 && sender is System.Windows.Controls.PasswordBox { Tag: string key } box)
            ConfigService.TrySetValue(key, box.Password);
    }

    protected void TextLostFocus(object sender, RoutedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled != 0)
            return;
        var box = (MyTextBox)sender;
        var tag = box.Tag?.ToString();
        if (string.IsNullOrEmpty(tag))
            return;
        // 整数项：内存上限（MB）/ CPU 核心上限，解析失败按 0 处理
        if (tag is "AyakaleafMemoryLimitMb" or "AyakaleafCpuLimitCores")
        {
            ConfigService.TrySetValue(tag, int.TryParse(box.Text.Trim(), out var value) ? value : 0);
            return;
        }
        ConfigService.TrySetValue(tag, box.Text);
    }
}
