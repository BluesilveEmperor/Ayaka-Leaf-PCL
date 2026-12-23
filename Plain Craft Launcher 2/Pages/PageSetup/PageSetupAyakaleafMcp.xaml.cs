using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;
using PCL.Core.Ayakaleaf;
using PCL.Core.Ayakaleaf.Agent;

namespace PCL;

public partial class PageSetupAyakaleafMcp
{
    private sealed record Client(string Name, Func<string, string> Build);
    private bool _suppressProjectSelectionWrite;

    public PageSetupAyakaleafMcp()
    {
        InitializeComponent();
        ComboMcpProjects.SelectionChanged += ComboMcpProjects_SelectionChanged;
        Unloaded += (_, _) => HideToken();
    }

    protected override void Reload()
    {
        CheckMcp.SetChecked(Config.Ayakaleaf.McpEnabled, false);
        TextMcpPort.Text = Config.Ayakaleaf.McpPort.ToString();
        var selection = ComboClient.SelectedIndex;
        ComboClient.ItemsSource = new Client[]
        {
            new("ChatGPT Codex", AgentClientConfig.CodexToml),
            new("Claude Code", AgentClientConfig.ClaudeCommands),
            new("DevEco Code", AgentClientConfig.DevecoJson),
            new("ZCode", AgentClientConfig.ZCodeJson),
            new("WorkBuddy", AgentClientConfig.WorkBuddyJson),
            new("Antigravity", AgentClientConfig.AntigravityJson),
            new(Lang.Text("Setup.Ayakaleaf.Mcp.Generic"), AgentClientConfig.GenericJson),
        };
        ComboClient.SelectedIndex = Math.Max(0, selection);
        RefreshMcpStatus();
        _ = RefreshProjectsAsync(silent: true);
    }

    private void RefreshMcpStatus()
    {
        var running = AgentMcpHost.IsRunning;
        var error = Config.Ayakaleaf.McpEnabled && !running ? AgentMcpHost.LastError : null;
        var failed = !string.IsNullOrEmpty(error);
        DotMcpStatus.Fill = running ? Brushes.SeaGreen : failed ? Brushes.IndianRed : Brushes.Gray;
        LabMcpStatus.Text = Lang.Text(running ? "Setup.Ayakaleaf.Mcp.Status.Running"
            : failed ? "Setup.Ayakaleaf.Mcp.Status.Failed" : "Setup.Ayakaleaf.Mcp.Status.Off");
        LabMcpError.Text = error ?? "";
        LabMcpError.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
        LabEndpoint.Text = AgentMcpHost.EndpointUrl;
        HideToken();
    }

    private void McpCheckChange(object senderRaw, bool user)
    {
        if (ModAnimation.AniControlEnabled != 0) return;
        var enabled = CheckMcp.Checked == true;
        ConfigService.TrySetValue("AyakaleafMcpEnabled", enabled);
        AgentMcpHost.ApplyConfig();
        RefreshMcpStatus();
        if (enabled && user)
            _ = RefreshProjectsAsync(silent: false);
    }

    private void McpPortLostFocus(object sender, RoutedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled != 0) return;
        if (!int.TryParse(TextMcpPort.Text.Trim(), out var port) || port < 1 || port > 65535)
        {
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.Port.Invalid"), log: false);
            TextMcpPort.Text = Config.Ayakaleaf.McpPort.ToString();
            return;
        }
        TextMcpPort.Text = port.ToString();
        if (port == Config.Ayakaleaf.McpPort) return;
        ConfigService.TrySetValue("AyakaleafMcpPort", port);
        AgentMcpHost.ApplyConfig();
        RefreshMcpStatus();
    }

    private void HideToken()
    {
        LabTokenValue.Text = "";
        LabTokenValue.Visibility = Visibility.Collapsed;
        BtnShowToken.Text = Lang.Text("Setup.Ayakaleaf.Mcp.Show");
        var hasToken = !string.IsNullOrWhiteSpace(Config.Ayakaleaf.McpToken);
        BtnShowToken.IsEnabled = BtnCopyToken.IsEnabled = hasToken;
        LabTokenMask.Text = hasToken ? "••••••••••••" : Lang.Text("Setup.Ayakaleaf.Mcp.NoToken");
    }

    private void BtnShowToken_Click(object sender, MouseButtonEventArgs e)
    {
        if (LabTokenValue.Visibility == Visibility.Visible)
        {
            HideToken();
            return;
        }
        LabTokenValue.Text = Config.Ayakaleaf.McpToken.Trim();
        LabTokenValue.Visibility = Visibility.Visible;
        BtnShowToken.Text = Lang.Text("Setup.Ayakaleaf.Mcp.Hide");
    }

    private void BtnMcpTokenReset_OnClick(object sender, MouseButtonEventArgs e)
    {
        AgentMcpHost.ResetToken();
        RefreshMcpStatus();
        HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.TokenReset.Hint"), log: false);
    }

    private void BtnCopyAddress_Click(object sender, MouseButtonEventArgs e) =>
        CopyText(AgentMcpHost.EndpointUrl, Lang.Text("Setup.Ayakaleaf.Mcp.AddressCopied"));

    private void BtnCopyToken_Click(object sender, MouseButtonEventArgs e)
    {
        HideToken();
        CopyText(Config.Ayakaleaf.McpToken.Trim(), Lang.Text("Setup.Ayakaleaf.Mcp.TokenCopied"));
    }

    private void BtnCopyConfig_Click(object sender, MouseButtonEventArgs e)
    {
        if (ComboClient.SelectedItem is not Client client) return;
        var token = AgentMcpHost.EnsureToken();
        HideToken();
        CopyText(client.Build(token), Lang.Text("Setup.Ayakaleaf.Mcp.Copied"));
    }

    private static void CopyText(string text, string message)
    {
        try
        {
            Clipboard.SetText(text);
            HintService.Hint(message, log: false);
        }
        catch (Exception)
        {
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.CopyFailed"), HintType.Error, log: false);
        }
    }

    private async void BtnMcpRefreshProjects_OnClick(object sender, MouseButtonEventArgs e) =>
        await RefreshProjectsAsync(silent: false);

    private async Task RefreshProjectsAsync(bool silent)
    {
        if (!BtnRefreshProjects.IsEnabled) return;
        BtnRefreshProjects.IsEnabled = false;
        try
        {
            SetProjectList(null, Lang.Text("Setup.Ayakaleaf.Mcp.Loading"));
            if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer))
            {
                SetProjectList(null, Lang.Text("Setup.Ayakaleaf.Mcp.Offline"));
                if (!silent)
                    HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.Projects.Offline"), log: false);
                return;
            }
            SetProjectList(await OverleafProjectCatalog.ListAsync());
        }
        catch (Exception ex)
        {
            SetProjectList(null, Lang.Text("Setup.Ayakaleaf.Mcp.LoadFailed"));
            if (!silent) HintService.Hint(ex.Message, log: false);
        }
        finally
        {
            BtnRefreshProjects.IsEnabled = true;
        }
    }

    // 空选项表示由客户端指定 project_id。刷新列表时不隐式选中第一个项目，也不改写已有配置。
    private void SetProjectList(List<OverleafProjectInfo>? projects, string? placeholder = null)
    {
        _suppressProjectSelectionWrite = true;
        try
        {
            var savedId = (Config.Ayakaleaf.McpDefaultProjectId ?? "").Trim();
            var entries = new List<OverleafProjectInfo>
            {
                new("", placeholder ?? Lang.Text("Setup.Ayakaleaf.Mcp.NoDefault"), null)
            };
            if (projects != null) entries.AddRange(projects);
            var index = entries.FindIndex(p => string.Equals(p.Id, savedId, StringComparison.OrdinalIgnoreCase));
            if (projects != null && index < 0)
            {
                index = entries.Count;
                entries.Add(new(savedId, Lang.Text("Setup.Ayakaleaf.Mcp.Missing"), null));
            }
            ComboMcpProjects.ItemsSource = entries;
            ComboMcpProjects.SelectedIndex = Math.Max(index, 0);
            ComboMcpProjects.IsEnabled = projects != null;
        }
        finally
        {
            _suppressProjectSelectionWrite = false;
        }
    }

    private void ComboMcpProjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProjectSelectionWrite || ModAnimation.AniControlEnabled != 0) return;
        if (ComboMcpProjects.SelectedItem is OverleafProjectInfo project)
            ConfigService.TrySetValue("AyakaleafMcpDefaultProjectId", project.Id);
    }
}
