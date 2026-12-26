using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PCL.Core.App;
using PCL.Core.Ayakaleaf;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.Users;

namespace PCL;

public partial class PageServiceLeft
{
    private readonly DispatcherTimer _timer;
    // 轮询和启停由 UI 线程协调。轮询期间也要接受用户的首次点击。
    private Task<AyakaleafStatus>? _statusCheck;
    private bool _operating;
    private int _openBusy;
    private int _browserBusy;
    private bool _isLoaded;
    private DateTime _nextDiskCheck;
    private bool _diskWarningShown;

    public PageServiceLeft()
    {
        InitializeComponent();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) => RefreshStatusAsync();
        Loaded += (_, _) =>
        {
            if (!_isLoaded)
            {
                _isLoaded = true;
                _timer.Start();
            }
            RefreshStatusAsync();
        };
    }

    private void SetStatus(AyakaleafStatus status)
    {
        DotStatus.Fill = status switch
        {
            AyakaleafStatus.Running => System.Windows.Media.Brushes.ForestGreen,
            AyakaleafStatus.Starting or AyakaleafStatus.Stopping => System.Windows.Media.Brushes.Goldenrod,
            AyakaleafStatus.Error => System.Windows.Media.Brushes.Firebrick,
            AyakaleafStatus.NotDeployed => System.Windows.Media.Brushes.DarkOrange,
            _ => System.Windows.Media.Brushes.Gray,
        };
        LabStatus.Text = status switch
        {
            AyakaleafStatus.Running => "运行中",
            AyakaleafStatus.Starting => "启动中",
            AyakaleafStatus.Stopping => "停止中",
            AyakaleafStatus.Error => "异常",
            AyakaleafStatus.NotDeployed => "未部署",
            _ => "已停止",
        };
        LabStatusInfo.Text = status switch
        {
            AyakaleafStatus.Running => "Ayakaleaf 服务栈运行中，可从右侧打开站点使用。",
            AyakaleafStatus.Starting => "正在启动服务栈，请稍候…",
            AyakaleafStatus.Stopping => "正在停止服务栈…",
            AyakaleafStatus.Error => "服务异常，请查看服务日志。",
            AyakaleafStatus.NotDeployed => "首次使用请先在右侧完成内嵌运行时部署。",
            _ => "服务栈未运行。",
        };
        LabSiteUrl.Text = status is AyakaleafStatus.Running
            ? AyakaleafService.BrowserUrlForLanguage(Config.Ayakaleaf.InterfaceLanguage)
            : "";
        BtnStart.Text = status switch
        {
            AyakaleafStatus.Starting => "正在启动…",
            AyakaleafStatus.Running => "Ayakaleaf 已启动",
            AyakaleafStatus.Stopping => "正在停止…",
            _ => "启动 Ayakaleaf",
        };
        BtnStart.IsEnabled = status is AyakaleafStatus.Stopped or AyakaleafStatus.Error or AyakaleafStatus.NotDeployed;
        BtnStop.IsEnabled = status is AyakaleafStatus.Running;
        BtnOpen.IsEnabled = status is AyakaleafStatus.Running;
        BtnBrowser.IsEnabled = status is AyakaleafStatus.Running;
        if (status is not AyakaleafStatus.Starting && status is not AyakaleafStatus.Stopping)
            LabProgress.Visibility = Visibility.Collapsed;
    }

    private static async Task<AyakaleafStatus> ReadStatusAsync()
    {
        try
        {
            if (!Config.Ayakaleaf.Deployed) return AyakaleafStatus.NotDeployed;
            if (!await AyakaleafService.ProbeAsync()) return AyakaleafStatus.Stopped;
            // 启动器重启时补一次 HTTPS 探活，以显示正确的入口地址。
            if (!AyakaleafService.TlsAvailable)
                await AyakaleafService.RefreshTlsAvailabilityAsync();
            return AyakaleafStatus.Running;
        }
        catch
        {
            return AyakaleafStatus.Error;
        }
    }

    private async void RefreshStatusAsync()
    {
        if (_operating || _statusCheck != null) return;
        var check = _statusCheck = ReadStatusAsync();
        var status = await check;
        // 点击启停后，旧探测结果不能再覆盖进度或重新启用按钮。
        if (_statusCheck != check) return;
        _statusCheck = null;
        SetStatus(status);
        if (status == AyakaleafStatus.Running && DateTime.UtcNow >= _nextDiskCheck && !DiskMaintenanceService.Busy)
        {
            _nextDiskCheck = DateTime.UtcNow.AddMinutes(5);
            _ = CheckDiskWarningAsync();
        }
    }

    private async Task CheckDiskWarningAsync()
    {
        try
        {
            var warning = await DiskMaintenanceService.CheckWarningAsync();
            if (warning != null && !_diskWarningShown)
                HintService.Hint(warning + "可在「服务状态」中查看。", HintType.Info);
            _diskWarningShown = warning != null;
        }
        catch (Exception ex) { ModBase.Log(ex, "[Ayakaleaf] 检查磁盘用量失败", ModBase.LogLevel.Normal); }
    }

    private async void RunStackOperation(bool start)
    {
        if (_operating) return;
        _operating = true;
        var check = _statusCheck;
        _statusCheck = null;
        SetStatus(start ? AyakaleafStatus.Starting : AyakaleafStatus.Stopping);
        LabProgress.Visibility = Visibility.Visible;
        if (start && check != null)
        {
            LabProgress.Text = "正在确认服务状态，未运行时将自动启动…";
            if (await check == AyakaleafStatus.Running)
            {
                _operating = false;
                SetStatus(AyakaleafStatus.Running);
                return;
            }
        }
        LabProgress.Text = start ? "正在启动…" : "正在停止…";
        ModBase.RunInNewThread(() =>
        {
            try
            {
                var report = "";
                if (start)
                    AyakaleafService.StartAsync(msg => ModBase.RunInUi(() => LabProgress.Text = msg)).GetAwaiter().GetResult();
                else
                    AyakaleafService.StopAsync(msg =>
                    {
                        report = msg;
                        ModBase.RunInUi(() => LabProgress.Text = msg);
                    }).GetAwaiter().GetResult();
                ModBase.RunInUi(() =>
                    HintService.Hint(start
                        ? "Ayakaleaf 已就绪：" + AyakaleafService.BrowserUrlForLanguage(Config.Ayakaleaf.InterfaceLanguage)
                        : "服务栈已停止。" + (report.EndsWith('…') ? "" : report),
                        start ? HintType.Success : HintType.Info));
            }
            catch (EnvironmentNotReadyException)
            {
                // 环境未就绪（US2）：引导至环境自检页一键修复，而非当作启动失败
                ModBase.RunInUi(() =>
                {
                    HintService.Hint("运行环境未就绪，已跳转「环境自检」页，请修复后重试", HintType.Info);
                    LabProgress.Text = "环境未就绪：请到环境自检页修复后重试";
                    ModMain.frmMain?.PageChange(new FormMain.PageStackData { page = FormMain.PageType.Environment });
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Ayakaleaf] 服务栈操作失败");
                ModBase.RunInUi(() =>
                {
                    HintService.Hint(ex.Message, HintType.Error);
                    LabProgress.Text = ex.Message;
                });
            }
            finally
            {
                ModBase.RunInUi(() =>
                {
                    _operating = false;
                    RefreshStatusAsync();
                });
            }
        }, "Ayakaleaf Stack " + (start ? "Start" : "Stop"));
    }

    private void BtnStart_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => RunStackOperation(true);

    private void BtnStop_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => RunStackOperation(false);

    /// <summary>
    /// 打开内嵌工作台：后台线程自动开户（已存在则复用）+ 登录取会话，再在 UI 线程创建窗口。
    /// 账号流程失败按 <see cref="AyakaleafAccountException" /> 携带的中文文案原样展示（不拼前缀），
    /// 其它异常保留“打开工作台失败：”前缀；任何失败后刷新服务状态灯，使提示与状态灯保持一致。
    /// </summary>
    private void BtnOpen_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Interlocked.Exchange(ref _openBusy, 1) == 1) return;
        ModBase.RunInNewThread(() =>
        {
            // 未登录本地用户时传空串，由账号服务按“本地用户缺失”分类给出中文提示
            var failed = false;
            try
            {
                var userName = LocalUserSession.Instance.Current?.UserName ?? string.Empty;
                var account = AyakaleafAccountService.GetOrCreateAccountAsync(userName)
                    .GetAwaiter().GetResult();
                AyakaleafBrowserLoginService.EnsureBrowserFeaturesAsync().GetAwaiter().GetResult();
                // 复用共享会话缓存：同步/MCP/工作台共用同一 overleaf.sid，避免重复登录触发 /login 限流
                var sid = OverleafProjectContentService.GetNavigationSessionAsync().GetAwaiter().GetResult();
                ModBase.RunInUi(() => new WorkbenchWindow(account, sid).Show());
            }
            catch (AyakaleafAccountException ex)
            {
                // ex.Message 已是由账号服务提供的简体中文分类文案，可直接展示：不拼接前缀、不改写
                failed = true;
                ModBase.Log(ex, "[Ayakaleaf] 打开工作台失败");
                HintService.Hint(ex.Message, HintType.Error);
            }
            catch (Exception ex)
            {
                failed = true;
                ModBase.Log(ex, "[Ayakaleaf] 打开工作台失败");
                HintService.Hint("打开工作台失败：" + ex.Message, HintType.Error);
            }
            finally
            {
                Interlocked.Exchange(ref _openBusy, 0);
                if (failed) ModBase.RunInUi(RefreshStatusAsync);
            }
        }, "Ayakaleaf OpenWorkbench");
    }

    private async void BtnAccount_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            await LocalUserUi.ShowAccountCenterAsync();
            RefreshStatusAsync();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Ayakaleaf] 打开账户管理失败");
        }
    }

    /// <summary>
    /// 在系统默认浏览器中打开 Ayakaleaf 站点并自动登录：
    /// 复用工作台同款的自动开户与共享会话（只在会话失效时重登），
    /// 经本机一次性令牌跳板把 overleaf.sid 注入浏览器（30 天持久 Cookie），
    /// 免输入账号密码直达项目列表。会话过期后再点一次即无感恢复。
    /// </summary>
    private void BtnBrowser_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Interlocked.Exchange(ref _browserBusy, 1) == 1) return;
        ModBase.RunInNewThread(() =>
        {
            var failed = false;
            try
            {
                AyakaleafBrowserLoginService.OpenInBrowserAsync().GetAwaiter().GetResult();
            }
            catch (AyakaleafAccountException ex)
            {
                // ex.Message 已是账号服务提供的分类中文文案，可直接展示：不拼接前缀、不改写
                failed = true;
                ModBase.Log(ex, "[Ayakaleaf] 在浏览器中打开失败");
                HintService.Hint(ex.Message, HintType.Error);
            }
            catch (Exception ex)
            {
                failed = true;
                ModBase.Log(ex, "[Ayakaleaf] 在浏览器中打开失败");
                HintService.Hint("在浏览器中打开失败：" + ex.Message, HintType.Error);
            }
            finally
            {
                Interlocked.Exchange(ref _browserBusy, 0);
                if (failed) ModBase.RunInUi(RefreshStatusAsync);
            }
        }, "Ayakaleaf OpenInBrowser");
    }

    /// <summary>
    /// 打开本地同步管理窗口：不依赖工作台内页面（WebView2 会遮挡 WPF 叠加层），
    /// 未带项目时由管理窗口自行选择项目建立绑定。
    /// </summary>
    private void BtnSync_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        try
        {
            new SyncBindingsWindow(null, null).Show();
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Ayakaleaf] 打开本地同步管理窗口失败");
            HintService.Hint("打开本地同步管理失败：" + ex.Message, HintType.Error);
        }
    }
}
