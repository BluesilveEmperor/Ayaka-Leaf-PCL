using System.Windows;
using System.Windows.Controls;
using PCL.Core.App;
using PCL.Core.App.Localization;

namespace PCL;

public partial class PageSetupLeft
{
    private PageSetupAyakaleafDocuments? _ayakaleafDocuments;
    private PageSetupAyakaleafMcp? _ayakaleafMcp;
    private PageSetupAyakaleafGit? _ayakaleafGit;
    private PageSetupAyakaleafSecurity? _ayakaleafSecurity;
    private PageSetupAyakaleafBranding? _ayakaleafBranding;
    private PageSetupAyakaleafResources? _ayakaleafResources;

    // 按侧栏顺序选择可见页。隐藏最后一项时保留个性化，方便恢复设置。
    internal void RefreshVisibility()
    {
        var hide = Config.Preference.Hide;
        Visibility Show(bool hidden) => hidden && !PageSetupUI.HiddenForceShow ? Visibility.Collapsed : Visibility.Visible;
        ItemUI.Visibility = Show(hide.SetupUi);
        ItemLauncherLanguage.Visibility = Show(hide.SetupLauncherLanguage);
        ItemLauncherMisc.Visibility = Show(hide.SetupLauncherMisc);
        ItemAyakaleafDocuments.Visibility = Show(hide.SetupAyakaleafDocuments);
        ItemAyakaleafMcp.Visibility = Show(hide.SetupAyakaleafMcp);
        ItemAyakaleafGit.Visibility = Show(hide.SetupAyakaleafGit);
        ItemAyakaleafSecurity.Visibility = Show(hide.SetupAyakaleafSecurity);
        ItemAyakaleafBranding.Visibility = Show(hide.SetupAyakaleafBranding);
        ItemAyakaleafResources.Visibility = Show(hide.SetupAyakaleafResources);
        ItemAbout.Visibility = Show(hide.SetupAbout);
        ItemUpdate.Visibility = Show(hide.SetupUpdate);
        ItemFeedback.Visibility = Show(hide.SetupFeedback);
        ItemLog.Visibility = Show(hide.SetupLog);

        var visible = PanItem.Children.OfType<MyListItem>().Where(item => item.Visibility == Visibility.Visible).ToList();
        if (visible.Count == 0)
        {
            ItemUI.Visibility = Visibility.Visible;
            visible.Add(ItemUI);
        }

        // 每个分组标题仅在其后有可见项时显示。
        TextBlock? category = null;
        foreach (UIElement element in PanItem.Children)
        {
            if (element is TextBlock title)
            {
                category = title;
                title.Visibility = Visibility.Collapsed;
            }
            else if (category != null && element.Visibility == Visibility.Visible)
            {
                category.Visibility = Visibility.Visible;
                category.Opacity = 0.6;
                category = null;
            }
        }

        var selected = visible.FirstOrDefault(item => ModBase.Val(item.Tag) == (int)pageID) ?? visible[0];
        if (!IsLoaded)
            pageID = (FormMain.PageSubType)ModBase.Val(selected.Tag);
        else if (!selected.Checked)
            selected.SetChecked(true, false, false);
    }

    public void Reset(object sender, EventArgs e)
    {
        switch (ModBase.Val(((MyIconButton)sender).Tag))
        {
            case (double)FormMain.PageSubType.SetupUI:
            {
                if (ModMain.MyMsgBox(Lang.Text("Setup.Left.Reset.Ui.Message"),
                        Lang.Text("Setup.Left.Reset.Title"), button2: Lang.Text("Common.Action.Cancel"), isWarn: true) == 1)
                {
                    if (ModMain.frmSetupUI is null)
                        ModMain.frmSetupUI = new PageSetupUI();
                    ModMain.frmSetupUI.Reset();
                    ItemUI.Checked = true;
                }

                break;
            }
            case (double)FormMain.PageSubType.SetupLauncherLanguage:
            {
                if (ModMain.MyMsgBox(Lang.Text("Setup.Left.Reset.Language.Message"), Lang.Text("Setup.Left.Reset.Title"), button2: Lang.Text("Common.Action.Cancel"), isWarn: true) == 1)
                {
                    if (ModMain.frmSetupLauncherLanguage is null)
                        ModMain.frmSetupLauncherLanguage = new PageSetupLauncherLanguage();
                    ModMain.frmSetupLauncherLanguage.Reset();
                    ItemLauncherLanguage.Checked = true;
                }

                break;
            }
            case (double)FormMain.PageSubType.SetupLauncherMisc:
            {
                if (ModMain.MyMsgBox(Lang.Text("Setup.Left.Reset.Misc.Message"), Lang.Text("Setup.Left.Reset.Title"), button2: Lang.Text("Common.Action.Cancel"), isWarn: true) == 1)
                {
                    if (ModMain.frmSetupLauncherMisc is null)
                        ModMain.frmSetupLauncherMisc = new PageSetupLauncherMisc();
                    ModMain.frmSetupLauncherMisc.Reset();
                    ItemLauncherMisc.Checked = true;
                }

                break;
            }
        }
    }

    public static void TryFeedback() // Handles ItemFeedback.Click
    {
        ModBase.RunInNewThread(() =>
        {
            if (!ModBase.CanFeedback(true))
                return;
            switch (ModMain.MyMsgBox(Lang.Text("Setup.Left.Feedback.Message"), Lang.Text("Setup.Left.Feedback.Title"),
                        Lang.Text("Setup.Left.Feedback.SubmitNew"), Lang.Text("Setup.Left.Feedback.ViewList"), Lang.Text("Common.Action.Cancel")))
            {
                case 1:
                {
                    ModBase.Feedback();
                    break;
                }
                case 2:
                {
                    ModBase.OpenWebsite("https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/issues/");
                    break;
                }
            }
        });
    }

    public void Refresh(object sender, EventArgs e) // 由边栏按钮匿名调用
    {
        switch (ModBase.Val(((MyIconButton)sender).Tag))
        {
            case (double)FormMain.PageSubType.SetupFeedback:
            {
                if (ModMain.frmSetupFeedback is not null) ModMain.frmSetupFeedback.Loader.Start(isForceRestart: true);
                ItemFeedback.Checked = true;
                break;
            }
        }

        HintService.Hint(Lang.Text("Setup.Left.Refreshing"), log: false);
    }

    #region 页面切换

    /// <summary>
    ///     当前设置子页，对应侧栏的 Tag。
    /// </summary>
    public FormMain.PageSubType pageID;

    public PageSetupLeft()
    {
        InitializeComponent();
        AnimatedControl = PanItem;
        RefreshVisibility();
        Loaded += (_, _) => RefreshVisibility();
    }

    /// <summary>
    ///     勾选事件改变页面。
    /// </summary>
    private void PageCheck(object senderRaw, ModBase.RouteEventArgs e)
    {
        var sender = (MyListItem)senderRaw;
        // 尚未初始化控件属性时，sender.Tag 为 Nothing，会跳过切换，且由于 PageID 默认为 0 而切换到第一个页面
        // 若使用 IsLoaded，则会导致模拟点击不被执行（模拟点击切换页面时，控件的 IsLoaded 为 False）
        if (sender.Tag is not null)
            PageChange((FormMain.PageSubType)ModBase.Val(sender.Tag));
    }

    /// <summary>
    ///     获取当前导航指定的右页面。
    /// </summary>
    public object PageGet(FormMain.PageSubType? id = null)
    {
        var targetID = id ?? pageID;
        switch (targetID)
        {
            case FormMain.PageSubType.SetupUI:
            {
                if (ModMain.frmSetupUI is null)
                    ModMain.frmSetupUI = new PageSetupUI();
                return ModMain.frmSetupUI;
            }
            case FormMain.PageSubType.SetupUpdate:
            {
                if (ModMain.frmSetupUpdate is null)
                    ModMain.frmSetupUpdate = new PageSetupUpdate();
                return ModMain.frmSetupUpdate;
            }
            case FormMain.PageSubType.SetupAbout:
            {
                if (ModMain.frmSetupAbout is null)
                    ModMain.frmSetupAbout = new PageSetupAbout();
                return ModMain.frmSetupAbout;
            }
            case FormMain.PageSubType.SetupLog:
            {
                if (ModMain.frmSetupLog is null)
                    ModMain.frmSetupLog = new PageSetupLog();
                return ModMain.frmSetupLog;
            }
            case FormMain.PageSubType.SetupFeedback:
            {
                if (ModMain.frmSetupFeedback is null)
                    ModMain.frmSetupFeedback = new PageSetupFeedback();
                return ModMain.frmSetupFeedback;
            }
            case FormMain.PageSubType.SetupLauncherLanguage:
            {
                if (ModMain.frmSetupLauncherLanguage is null)
                    ModMain.frmSetupLauncherLanguage = new PageSetupLauncherLanguage();
                return ModMain.frmSetupLauncherLanguage;
            }
            case FormMain.PageSubType.SetupLauncherMisc:
            {
                if (ModMain.frmSetupLauncherMisc is null)
                    ModMain.frmSetupLauncherMisc = new PageSetupLauncherMisc();
                return ModMain.frmSetupLauncherMisc;
            }
            case FormMain.PageSubType.SetupAyakaleafDocuments:
                return _ayakaleafDocuments ??= new PageSetupAyakaleafDocuments();
            case FormMain.PageSubType.SetupAyakaleafMcp:
                return _ayakaleafMcp ??= new PageSetupAyakaleafMcp();
            case FormMain.PageSubType.SetupAyakaleafGit:
                return _ayakaleafGit ??= new PageSetupAyakaleafGit();
            case FormMain.PageSubType.SetupAyakaleafSecurity:
                return _ayakaleafSecurity ??= new PageSetupAyakaleafSecurity();
            case FormMain.PageSubType.SetupAyakaleafBranding:
                return _ayakaleafBranding ??= new PageSetupAyakaleafBranding();
            case FormMain.PageSubType.SetupAyakaleafResources:
                return _ayakaleafResources ??= new PageSetupAyakaleafResources();

            default:
            {
                throw new Exception("未知的设置子页面种类：" + (int)targetID);
            }
        }
    }

    /// <summary>
    ///     切换现有页面。
    /// </summary>
    public void PageChange(FormMain.PageSubType id)
    {
        if (pageID == id)
            return;
        ModAnimation.AniControlEnabled += 1;
        try
        {
            PageChangeRun((MyPageRight)PageGet(id));
            pageID = id;
        }
        catch (Exception ex)
        {
            ModBase.Log(
                ex,
                $"切换分页面失败（ID {(int)id}）",
                ModBase.LogLevel.Feedback,
                userSummary: Lang.Text("Setup.Error.OperationFailed"));
        }
        finally
        {
            ModAnimation.AniControlEnabled -= 1;
        }
    }

    private static void PageChangeRun(MyPageRight target)
    {
        ModAnimation.AniStop("FrmMain PageChangeRight"); // 停止主页面的右页面切换动画，防止它与本动画一起触发多次 PageOnEnter
        if (target.Parent is not null)
            target.SetValue(ContentPresenter.ContentProperty, null);
        ModMain.frmMain.pageRight = target;
        ((MyPageRight)ModMain.frmMain.PanMainRight.Child).PageOnExit();
        ModAnimation.AniStart(new[]
        {
            ModAnimation.AaCode(() =>
            {
                ((MyPageRight)ModMain.frmMain.PanMainRight.Child).PageOnForceExit();
                ModMain.frmMain.PanMainRight.Child = ModMain.frmMain.pageRight;
                ModMain.frmMain.pageRight.Opacity = 0d;
            }, 130),
            ModAnimation.AaCode(() =>
            {
                // 延迟触发页面通用动画，以使得在 Loaded 事件中加载的控件得以处理
                ModMain.frmMain.pageRight.Opacity = 1d;
                ModMain.frmMain.pageRight.PageOnEnter();
            }, 30, true)
        }, "PageLeft PageChange");
    }

    #endregion
}
