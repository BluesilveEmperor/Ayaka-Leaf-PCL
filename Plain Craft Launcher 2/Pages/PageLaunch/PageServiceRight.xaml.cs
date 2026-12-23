using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PCL.Core.App;
using PCL.Core.Ayakaleaf;

namespace PCL;

public partial class PageServiceRight
{
    private int _busy;

    public PageServiceRight()
    {
        InitializeComponent();
        Loaded += (_, _) => RefreshAll();
        // 本页为单例（ModMain.frmServiceRight 仅构造一次），Loaded 只在首次挂载触发；
        // 镜像可能在启动器运行期间被外部删除/清理，页面重新显示时再探测一次。
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true && IsLoaded)
            {
                _ = RefreshDeployCardAsync();
                RefreshFeatureChips();
            }
        };
        // 局域网地址若不跟随网络变化刷新，切网（Wi-Fi↔热点等）后会一直显示旧 IP 误导用户。
        // NetworkAddressChanged 在后台线程触发，须切回 UI 线程更新界面。
        NetworkChange.NetworkAddressChanged += (_, _) => ModBase.RunInUi(RefreshLanAddress);
    }

    private void BtnServiceStatus_Click(object sender, MouseButtonEventArgs e)
    {
        ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.ServiceStatus });
    }

    private void BtnPackages_Click(object sender, MouseButtonEventArgs e)
    {
        ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.Packages });
    }

    private void BtnAccounts_Click(object sender, MouseButtonEventArgs e)
    {
        ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.Accounts });
    }

    private void BtnEnvironment_Click(object sender, MouseButtonEventArgs e)
    {
        ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.Environment });
    }

    private void BtnTemplates_Click(object sender, MouseButtonEventArgs e)
    {
        TemplateGalleryWindow.OpenGallery();
    }

    private void RefreshAll()
    {
        CardDeploy.Visibility = Config.Ayakaleaf.Deployed ? Visibility.Collapsed : Visibility.Visible;
        ResetDeployCardTexts();
        _ = RefreshDeployCardAsync();
        CheckLanAccess.SetChecked(Config.Ayakaleaf.AllowLanAccess, false);
        RefreshLanAddress();
        RefreshFeatureChips();
        CardContainers.Visibility = CardLog.Visibility = Config.Ayakaleaf.Deployed ? Visibility.Visible : Visibility.Collapsed;
        if (!CardContainers.IsSwapped) RefreshContainers();
        if (!CardLog.IsSwapped) RefreshLog();
    }

    private void ResetDeployCardTexts()
    {
        LabDeployTitle.Text = "部署内嵌运行时";
        LabDeployDesc.Text = "请先运行「环境自检」。部署时将通过 WSL 容器工具（wslc）导入基础镜像和所选的 Overleaf 镜像。";
        BtnDeploy.Text = "开始部署";
    }

    /// <summary>
    /// 已部署状态下复查本地镜像库：wslc 容器/会话被外部清理时镜像可能一并丢失，
    /// 此时重新显示部署卡片用于补齐镜像（DeployAsync 幂等，数据卷不受影响）。
    /// </summary>
    private async Task RefreshDeployCardAsync()
    {
        if (!Config.Ayakaleaf.Deployed) return;
        List<string> missing;
        try
        {
            var required = new List<string>
            {
                AyakaleafService.MongoImage,
                AyakaleafService.RedisImage,
                AyakaleafService.EffectiveOverleafImage,
            };
            if (Config.Ayakaleaf.EnableGitBridge) required.Add(AyakaleafService.GitBridgeImage);

            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var image in await AyakaleafService.ListImagesAsync())
                present.Add($"{image.Repository}:{image.Tag}");
            missing = required.Where(r => !present.Contains(r)).ToList();
        }
        catch
        {
            return; // 探测失败按原有状态展示，不阻塞页面
        }

        if (missing.Count == 0)
        {
            // 镜像已补齐且不在部署过程中：收起修复卡片
            if (Volatile.Read(ref _busy) == 0) CardDeploy.Visibility = Visibility.Collapsed;
            return;
        }
        CardDeploy.Visibility = Visibility.Visible;
        LabDeployTitle.Text = "内嵌运行时镜像缺失";
        LabDeployDesc.Text =
            $"缺少镜像 {string.Join("、", missing)}。重新部署会从 runtime\\images 加载镜像包，保留项目数据。";
        BtnDeploy.Text = "重新部署";
    }

    /// <summary>
    /// 刷新功能状态速览：把当前配置下实际生效的功能渲染为 chips
    /// （与 AyakaleafService.BuildFeatureEnvironment 的门控条件一致）。
    /// </summary>
    private void RefreshFeatureChips()
    {
        PanFeatureChips.Children.Clear();
        var names = AyakaleafService.GetEnabledFeatureNames();
        CardFeatures.Title = $"已启用功能（{names.Count}）";
        if (CardFeatures.IsSwapped) return;
        foreach (var name in names)
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 0, 8, 8),
            };
            chip.Child = new TextBlock
            {
                Text = name,
                FontSize = 12,
            };
            chip.SetResourceReference(Border.BackgroundProperty, "ColorBrush7");
            PanFeatureChips.Children.Add(chip);
        }
    }

    private void CardFeatures_Swap(object sender, ModBase.RouteEventArgs e)
    {
        if (!CardFeatures.IsSwapped) RefreshFeatureChips();
    }

    private void CardContainers_Swap(object sender, ModBase.RouteEventArgs e)
    {
        if (!CardContainers.IsSwapped) RefreshContainers();
    }

    private void CardLog_Swap(object sender, ModBase.RouteEventArgs e)
    {
        if (!CardLog.IsSwapped) RefreshLog();
    }

    /// <summary>
    /// 更新局域网访问地址提示（跟随开关状态与本机当前 IP）。
    /// </summary>
    private void RefreshLanAddress()
    {
        var url = AyakaleafService.LanSiteUrl;
        PanLanAddresses.Visibility = url == null ? Visibility.Collapsed : Visibility.Visible;
        LabLocalOnly.Visibility = url == null ? Visibility.Visible : Visibility.Collapsed;
        if (url == null) return;

        LabLanAddress.Text = url;
        var showChinese = AyakaleafService.IsLanguageEnabled("zh-CN");
        PanChineseAddress.Visibility = showChinese ? Visibility.Visible : Visibility.Collapsed;
        if (showChinese)
            LabChineseAddress.Text = new UriBuilder(url) { Port = AyakaleafService.ChinesePort }.Uri.GetLeftPart(UriPartial.Authority);
    }

    private void CheckLanAccess_Change(object sender, bool user)
    {
        if (!user) return; // 初始化赋值不处理
        Config.Ayakaleaf.AllowLanAccess = CheckLanAccess.Checked == true;
        RefreshLanAddress();
        HintService.Hint("已保存。重启服务后生效（若服务正在运行，请停止后重新启动）", HintType.Success);
    }

    private bool TryLock()
    {
        return Interlocked.Exchange(ref _busy, 1) == 0;
    }

    private void Unlock()
    {
        Interlocked.Exchange(ref _busy, 0);
    }

    private async void RefreshContainers()
    {
        if (!Config.Ayakaleaf.Deployed) return;
        PanContainers.Children.Clear();
        PanContainers.Children.Add(new TextBlock { Text = "正在获取容器列表…", Opacity = 0.6, FontSize = 12.5 });
        List<AyakaleafContainer> containers;
        try
        {
            containers = await AyakaleafService.GetContainersAsync();
        }
        catch (Exception ex)
        {
            PanContainers.Children.Clear();
            PanContainers.Children.Add(new TextBlock { Text = "获取容器列表失败：" + ex.Message, TextWrapping = TextWrapping.Wrap, Opacity = 0.6, FontSize = 12.5 });
            return;
        }
        PanContainers.Children.Clear();
        if (containers.Count == 0)
        {
            PanContainers.Children.Add(new TextBlock
            {
                Text = "暂无容器（服务栈未启动或未部署）",
                Opacity = 0.6,
                FontSize = 12.5,
            });
            return;
        }
        foreach (var c in containers)
        {
            var running = c.Status.StartsWith("Up", StringComparison.OrdinalIgnoreCase);
            var item = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            item.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = running ? Brushes.ForestGreen : Brushes.Gray,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 9, 0),
            };
            Grid.SetColumn(dot, 0);
            var name = new TextBlock
            {
                Text = c.Name,
                TextWrapping = TextWrapping.Wrap,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(name, 1);
            var status = new TextBlock
            {
                Text = c.Status,
                MaxWidth = 180,
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.65,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
            };
            Grid.SetColumn(status, 2);
            item.Children.Add(dot);
            item.Children.Add(name);
            item.Children.Add(status);
            PanContainers.Children.Add(item);
        }
    }

    private async void RefreshLog()
    {
        if (!Config.Ayakaleaf.Deployed) return;
        LabLog.Text = "正在获取日志…";
        try
        {
            var log = await AyakaleafService.GetLogsAsync();
            LabLog.Text = string.IsNullOrWhiteSpace(log) ? "（暂无日志）" : log;
        }
        catch (Exception ex)
        {
            LabLog.Text = "获取日志失败：" + ex.Message;
        }
    }

    private void BtnRefreshContainers_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => RefreshContainers();

    private void BtnRefreshLog_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => RefreshLog();

    private void BtnDeploy_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!TryLock()) return;
        BtnDeploy.IsEnabled = false;
        LabDeployProgress.Visibility = Visibility.Visible;
        LabDeployProgress.Text = "准备部署…";
        ModBase.RunInNewThread(() =>
        {
            try
            {
                AyakaleafService.DeployAsync(
                    msg => ModBase.RunInUi(() => LabDeployProgress.Text = msg)).GetAwaiter().GetResult();
                ModBase.RunInUi(() =>
                {
                    HintService.Hint("内嵌运行时部署完成", HintType.Success);
                    RefreshAll();
                });
            }
            catch (EnvironmentNotReadyException)
            {
                // 环境未就绪（US2）：引导至环境自检页一键修复，而非当作部署失败
                ModBase.RunInUi(() =>
                {
                    HintService.Hint("运行环境未就绪，已跳转「环境自检」页，请修复后重试", HintType.Info);
                    LabDeployProgress.Text = "环境未就绪：请到环境自检页修复后重试";
                    ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.Environment });
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Ayakaleaf] 部署失败");
                ModBase.RunInUi(() =>
                {
                    HintService.Hint(ex.Message, HintType.Error);
                    LabDeployProgress.Text = ex.Message;
                });
            }
            finally
            {
                Unlock();
                ModBase.RunInUi(() => BtnDeploy.IsEnabled = true);
            }
        }, "Ayakaleaf Deploy");
    }
}
