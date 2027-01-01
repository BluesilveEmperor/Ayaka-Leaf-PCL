using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.Ayakaleaf.Collab;
using PCL.Core.UI;
using PCL.Core.Users;

namespace PCL;

/// <summary>
/// 远程协作页：房主开放本机 Ayakaleaf 服务、队友经邀请码接入。
/// 页面仅做状态展示与按钮调度，全部业务在 <see cref="CollabSession"/> 中。
/// </summary>
public partial class PageCollab
{
    private readonly CollabSession _session;
    private bool _subscribed;

    public PageCollab()
    {
        InitializeComponent();
        _session = CollabService.GetOrCreateSession();
        _session.ConfirmPreviousHost = static (email, prefix) => Application.Current.Dispatcher.Invoke(() =>
            ModMain.MyMsgBox($"本机曾用 {email} 加入 A/{prefix}-… 。\n\n如果这次是同一房主换了邀请码，可使用原密码登录并保留项目权限。不同房主请跳过，以免向对方发送原密码。",
                "确认协作房主", "同一房主，使用原账号", "跳过") == 1);
        TextInvite.TextChanged += (_, _) => UpdateJoinButton();
        Loaded += PageCollab_Loaded;
        Unloaded += PageCollab_Unloaded;
        // 显示名默认预填启动器本地用户名，可修改（FR-010；未登录本地用户则留空，清洗后回退 guest）
        if (string.IsNullOrWhiteSpace(TextDisplayName.Text))
            TextDisplayName.Text = LocalUserSession.Instance.Current?.UserName ?? "";
        Refresh();
    }

    private void PageCollab_Loaded(object sender, RoutedEventArgs e)
    {
        // 切页返回时重新订阅状态变化（Unloaded 时已退订）
        if (!_subscribed)
        {
            _session.Changed += OnSessionChanged;
            _subscribed = true;
        }
        Refresh();
    }

    private void PageCollab_Unloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed) return;
        _subscribed = false;
        _session.Changed -= OnSessionChanged;
    }

    private void OnSessionChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(Refresh);
            return;
        }
        Refresh();
    }

    private void AddMemberRow(string name, string details, string? email)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        if (email is not null)
        {
            var copy = new MyButton
            {
                Text = "复制邮箱", Width = 95, Height = 30,
                Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "复制协作邮箱，用于分享项目",
            };
            copy.Click += (_, _) =>
            {
                try
                {
                    Clipboard.SetDataObject(email, true);
                    HintService.Hint("已复制协作邮箱，可在项目「分享」中邀请该队友", HintType.Success);
                }
                catch (Exception ex) { HintService.Hint("复制失败：" + ex.Message, HintType.Error); }
            };
            DockPanel.SetDock(copy, Dock.Right);
            row.Children.Add(copy);
        }
        row.Children.Add(new TextBlock
        {
            Text = name + details, FontSize = 12.5, Opacity = 0.9,
            Margin = new Thickness(0, 2, 0, 2), TextWrapping = TextWrapping.Wrap,
        });
        PanMembers.Children.Add(row);
    }

    private void UpdateJoinButton()
    {
        BtnJoin.IsEnabled = (_session.Stage is CollabStage.Idle or CollabStage.Failed)
                            && !string.IsNullOrWhiteSpace(TextInvite.Text);
    }

    private void Refresh()
    {
        var stage = _session.Stage;
        var role = _session.Role;
        bool idle = stage is CollabStage.Idle or CollabStage.Failed;
        bool active = stage is CollabStage.Working or CollabStage.Ready;

        bool guest = active && role == CollabRole.Guest;
        bool guestReady = guest && stage == CollabStage.Ready;
        HostHelp.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        HostCard.Title = active && !guest ? "邀请队友" : "我是房主";
        GuestCard.Title = guest ? "协作工作台" : "我是队友";
        HostCard.Visibility = guest ? Visibility.Collapsed : Visibility.Visible;
        GuestCard.Visibility = active && !guest ? Visibility.Collapsed : Visibility.Visible;
        LiteHint.Visibility = idle ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(GuestCard, guest ? 0 : 2);
        Grid.SetColumnSpan(GuestCard, guest ? 3 : 1);
        Grid.SetColumnSpan(HostCard, active && !guest ? 3 : 1);
        BtnStop.Text = guest ? "退出协作" : "停止协作";
        Details.Visibility = stage == CollabStage.Ready ? Visibility.Visible : Visibility.Collapsed;
        if (idle) Details.IsExpanded = false;

        // 状态文案
        LabStatus.Text = stage switch
        {
            CollabStage.Idle => "未开启协作。",
            CollabStage.Working => _session.StatusText,
            CollabStage.Ready => role == CollabRole.Host
                ? "协作进行中：本机服务已对队友开放，等待队友加入。"
                : "已加入协作，等待房主连接信息。",
            CollabStage.Failed => "协作出错：" + _session.StatusText,
            _ => "未知状态",
        };

        if (_session.HostMember is { } host)
        {
            string delayText = host.LatencyMs is double delay ? $" · {delay:0} ms" : "";
            LabStatus.Text = $"已加入协作   ·   房主 {host.IPv4}   ·   {(host.IsDirect ? "直连" : "中继")}{delayText}";
        }

        // 公共节点
        if (stage == CollabStage.Ready && _session.ConnectedNodes >= 0)
        {
            LabNodes.Text = $"已连接 {_session.ConnectedNodes} 个公共中转节点";
            LabNodes.Visibility = Visibility.Visible;
        }
        else
        {
            LabNodes.Visibility = Visibility.Collapsed;
        }

        // 成员列表
        PanMembers.Children.Clear();
        if (stage == CollabStage.Ready)
        {
            MemberCard.Visibility = Visibility.Visible;
            if (_session.Members.Count == 0 && (role != CollabRole.Host || !_session.GuestLogins.Any()))
            {
                PanMembers.Children.Add(new TextBlock
                {
                    Text = role == CollabRole.Host ? "暂未发现在线队友。" : "未发现其他成员。",
                    Opacity = 0.6,
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap,
                });
            }
            else
            {
                foreach (var member in _session.Members)
                {
                    string link = member.IsDirect ? "直连" : "中继";
                    string latency = member.LatencyMs is double ms ? $"{ms:0} ms" : "—";
                    AddMemberRow(member == _session.HostMember ? "房主" : member.GuestEmail ?? member.Hostname, $"（{member.IPv4}）· {link} · {latency}", member.GuestEmail);
                }
            }
        }
        else
        {
            MemberCard.Visibility = Visibility.Collapsed;
        }

        if (role == CollabRole.Host && stage == CollabStage.Ready)
        {
            MemberCard.Title = "网络成员与协作邮箱";
            var logins = _session.GuestLogins.ToArray();
            foreach (var email in logins.Where(e => !_session.Members.Any(m => m.GuestEmail == e)))
                AddMemberRow(email, " · 本次协作已登录，在线状态未知", email);
            if (logins.Length > 0 || _session.Members.Count > 0)
                LabStatus.Text = $"协作进行中，网络成员 {_session.Members.Count} 人，本次已登录 {logins.Length} 个协作账号。";
        }
        else MemberCard.Title = "网络成员";

        // 按钮
        BtnStartHost.IsEnabled = idle;
        UpdateJoinButton();
        BtnStop.Visibility = active ? Visibility.Visible : Visibility.Collapsed;

        // 房主：邀请码
        bool hostReady = role == CollabRole.Host && stage == CollabStage.Ready && _session.InviteCode is not null;
        LabPackages.Text = hostReady && !_session.PackageHostReady
            ? "登录邮箱通知和协作宏包管理正在连接。若持续未就绪，请用新版重启服务并重新开启协作。"
            : "在线队友获得你项目的编辑权限后，可在编辑器中管理服务宏包。装卸影响全部项目，操作会在本机留存记录。";
        BtnStartHost.Visibility = hostReady ? Visibility.Collapsed : Visibility.Visible;
        LabInviteCode.Visibility = hostReady ? Visibility.Visible : Visibility.Collapsed;
        LabInviteCode.Text = _session.InviteCode ?? "";
        BtnCopyCode.Visibility = hostReady ? Visibility.Visible : Visibility.Collapsed;

        // 队友：转发地址与工作台
        PanForwards.Children.Clear();
        var languages = _session.GuestLanguages;
        if (!ReferenceEquals(Languages.ItemsSource, languages))
        {
            Languages.ItemsSource = languages;
            Languages.SelectedIndex = languages.Count > 0 ? 0 : -1;
        }
        Languages.Visibility = languages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        CopyEmail.Visibility = guestReady && _session.PairingState == CollabPairingState.Paired &&
            _session.GuestAccount is not null ? Visibility.Visible : Visibility.Collapsed;
        PanJoinFields.Visibility = BtnJoin.Visibility = guestReady ? Visibility.Collapsed : Visibility.Visible;
        PanForwards.Visibility = guestReady ? Visibility.Visible : Visibility.Collapsed;
        if (guestReady)
        {
            foreach (var forward in _session.Forwards)
            {
                var language = _session.GuestLanguages.FirstOrDefault(l => l.LocalPort == forward.LocalPort);
                string text = language is null
                    ? $"http://localhost:{forward.LocalPort}（房主端口 {forward.RemotePort}）"
                    : $"{language.Name}：http://localhost:{forward.LocalPort}";
                PanForwards.Children.Add(new TextBlock
                {
                    Text = text,
                    FontSize = 12.5,
                    Opacity = 0.8,
                    Margin = new Thickness(0, 2, 0, 2),
                    TextWrapping = TextWrapping.Wrap,
                });
            }
        }
        Actions.Visibility =
            guestReady && _session.GuestLanguages.Count > 0 && _session.MainLocalPort is not null
                ? Visibility.Visible
                : Visibility.Collapsed;

        if (guestReady && Actions.Visibility == Visibility.Collapsed)
            LabStatus.Text = "已加入协作，未检测到工作台。请检查房主服务或展开连接详情。";

        // 队友：协作账号配对状态（独立于加入状态：配对失败不影响转发可用，可重试）
        LabPairing.Text = _session.PairingState switch
        {
            CollabPairingState.Pairing => _session.PairingStatusText,
            CollabPairingState.Paired =>
                $"协作账号   {_session.GuestAccount?.Email}",
            CollabPairingState.Failed => "自动配对失败：" + _session.PairingStatusText,
            _ => "",
        };
        LabPairing.Visibility = guestReady && _session.PairingState != CollabPairingState.NotPaired
            ? Visibility.Visible
            : Visibility.Collapsed;
        BtnRetryPairing.Visibility =
            guestReady && _session.PairingState == CollabPairingState.Failed
                ? Visibility.Visible
                : Visibility.Collapsed;
    }

    private void BtnPackageLog_Click(object sender, MouseButtonEventArgs e)
    {
        var path = CollabSession.PackageLogPath;
        if (!System.IO.File.Exists(path))
        {
            ModMain.MyMsgBox("还没有协作宏包操作记录。", "协作宏包");
            return;
        }
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo("notepad.exe") { UseShellExecute = false };
            info.ArgumentList.Add(path);
            System.Diagnostics.Process.Start(info);
        }
        catch (Exception ex) { ModMain.MyMsgBox($"无法打开记录：{ex.Message}\n{path}", "协作宏包"); }
    }

    private void BtnStartHost_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            _ = _session.StartHostAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            HintService.Hint(ex.Message, HintType.Error);
        }
        Refresh();
    }

    private void BtnJoin_Click(object sender, MouseButtonEventArgs e)
    {
        var code = TextInvite.Text;
        if (string.IsNullOrWhiteSpace(code))
        {
            HintService.Hint("请先输入房主分享的邀请码", HintType.Info);
            return;
        }
        try
        {
            // 显示名默认预填本地用户名、可修改；为空时由配对流程清洗后回退 guest
            _ = _session.JoinAsync(code, TextDisplayName.Text, CancellationToken.None);
        }
        catch (Exception ex)
        {
            HintService.Hint(ex.Message, HintType.Error);
        }
        Refresh();
    }

    private void BtnStop_Click(object sender, MouseButtonEventArgs e)
    {
        _ = _session.StopAsync();
        Refresh();
    }

    private void BtnCopyCode_Click(object sender, MouseButtonEventArgs e)
    {
        var code = _session.InviteCode;
        if (string.IsNullOrEmpty(code))
        {
            BtnCopyCode.Visibility = Visibility.Collapsed;
            return;
        }
        try
        {
            Clipboard.SetDataObject(code, true);
            HintService.Hint("邀请码已复制，发给队友即可邀请加入", HintType.Success);
        }
        catch (Exception ex)
        {
            HintService.Hint("复制失败：" + ex.Message, HintType.Error);
        }
    }

    private void BtnRetryPairing_Click(object sender, MouseButtonEventArgs e)
    {
        try
        {
            _ = _session.RetryPairingAsync();
        }
        catch (Exception ex)
        {
            HintService.Hint(ex.Message, HintType.Error);
        }
        Refresh();
    }

    private void CopyEmail_Click(object sender, MouseButtonEventArgs e)
    {
        if (_session.GuestAccount is not { } account) return;
        try
        {
            Clipboard.SetDataObject(account.Email, true);
            HintService.Hint("已复制协作邮箱", HintType.Success);
        }
        catch (Exception ex) { HintService.Hint("复制失败：" + ex.Message, HintType.Error); }
    }

    private void BtnOpenWorkbench_Click(object sender, MouseButtonEventArgs e)
    {
        if (_session.MainLocalPort is null || _session.GuestLanguages.Count == 0)
        {
            Actions.Visibility = Visibility.Collapsed;
            return;
        }
        var language = Languages.SelectedItem as CollabGuestLanguage;
        // 配对成功：注入协作账号会话，打开即已登录（零网页输入）；
        // 未配对/配对失败：打开普通访客工作台（转发可用，可经网页手工登录，转发不受配对影响）
        if (_session.PairingState == CollabPairingState.Paired &&
            _session.GuestAccount is not null &&
            !string.IsNullOrEmpty(_session.GuestSessionId))
        {
            var pairedWindow = new WorkbenchWindow(_session.GuestLanguages, _session.GuestAccount, _session.GuestSessionId, language: language);
            pairedWindow.Show();
            return;
        }
        var window = new WorkbenchWindow(_session.GuestLanguages, language: language);
        window.Show();
    }
}
