using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PCL.Core.App;
using PCL.Core.App.Configuration;
using PCL.Core.App.Localization;
using PCL.Core.Ayakaleaf;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.Users;

namespace PCL;

public partial class PageSetupAyakaleaf
{
    private bool isLoaded;
    private int _caExportBusy;

    public PageSetupAyakaleaf()
    {
        InitializeComponent();
        // 默认项目选择变化 → 持久化 AyakaleafMcpDefaultProjectId（程序化刷新时由 guard 抑制）
        ComboMcpProjects.SelectionChanged += ComboMcpProjects_SelectionChanged;
        Loaded += PageSetupAyakaleaf_Loaded;
        Loaded += (_, _) =>
        {
            TemplateGalleryImportService.ProgressChanged += OnImportProgress;
            Reload();
        };
        Unloaded += (_, _) => TemplateGalleryImportService.ProgressChanged -= OnImportProgress;
    }

    private void PageSetupAyakaleaf_Loaded(object sender, RoutedEventArgs e)
    {
        PanBack.ScrollToHome();

        // 非重复加载部分
        if (isLoaded)
            return;
        isLoaded = true;

        ModAnimation.AniControlEnabled += 1;
        Reload();
        ModAnimation.AniControlEnabled -= 1;
    }

    /// <summary>
    ///     从配置刷新全部控件状态。
    /// </summary>
    public void Reload()
    {
        var cfg = Config.Ayakaleaf;

        // Git-Bridge / MCP
        CheckGitBridge.SetChecked(cfg.EnableGitBridge, false);

        // AI Agent 接入（本机 MCP）
        CheckMcp.SetChecked(cfg.McpEnabled, false);
        TextMcpPort.Text = cfg.McpPort.ToString();
        TextMcpToken.Text = cfg.McpToken ?? "";
        RefreshMcpStatus();
        _ = RefreshProjectsAsync(silent: true);

        // Pandoc 文档导入：镜像已内置，状态行异步刷新（见 RefreshPandocStatusAsync）
        _ = RefreshPandocStatusAsync();

        // 模板画廊
        CheckTemplate.SetChecked(cfg.EnableTemplateGallery, false);
        TextTemplateCategories.Text = cfg.TemplateCategories;
        TextTemplateUserId.Text = cfg.TemplatesUserId;
        _ = RefreshTemplateImportStatusAsync();

        // Git 双向同步
        CheckGithub.SetChecked(cfg.EnableGithubSync, false);
        TextGithubUrl.Text = cfg.GithubSyncUrl;
        TextGithubClientId.Text = cfg.GithubClientId;
        TextGithubClientSecret.Text = cfg.GithubClientSecret;
        CheckGitlab.SetChecked(cfg.EnableGitlabSync, false);
        TextGitlabUrl.Text = cfg.GitlabSyncUrl;
        TextGitlabClientId.Text = cfg.GitlabClientId;
        TextGitlabClientSecret.Text = cfg.GitlabClientSecret;
        CheckGitea.SetChecked(cfg.EnableGiteaSync, false);
        TextGiteaUrl.Text = cfg.GiteaSyncUrl;
        TextGiteaClientId.Text = cfg.GiteaClientId;
        TextGiteaClientSecret.Text = cfg.GiteaClientSecret;

        // 文献引用
        CheckZotero.SetChecked(cfg.EnableZotero, false);
        TextZoteroClientId.Text = cfg.ZoteroClientId;
        TextZoteroClientSecret.Text = cfg.ZoteroClientSecret;
        CheckMendeley.SetChecked(cfg.EnableMendeley, false);
        TextMendeleyClientId.Text = cfg.MendeleyClientId;
        TextMendeleyClientSecret.Text = cfg.MendeleyClientSecret;

        // 注册与安全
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
        TextRecaptchaSecretKey.Text = cfg.RecaptchaSecretKey;
        CheckHibp.SetChecked(cfg.EnableHibp, false);

        // 品牌化
        TextAppName.Text = cfg.AppName;
        TextNavTitle.Text = cfg.NavTitle;
        TextHeaderImageUrl.Text = cfg.HeaderImageUrl;
        TextHeaderImageUrlLight.Text = cfg.HeaderImageUrlLight;
        TextHeaderImageUrlDark.Text = cfg.HeaderImageUrlDark;

        // 高级
        TextOverleafImage.Text = cfg.OverleafImage;
        TextAdvancedEnv.Text = cfg.AdvancedEnv;

        // 资源限制（FR-002）：0 表示不限制
        TextMemoryLimit.Text = cfg.MemoryLimitMb.ToString();
        TextCpuLimit.Text = cfg.CpuLimitCores.ToString();

        // 磁盘维护
        CheckCompactVhdx.SetChecked(cfg.CompactVhdxOnStop, false);
        CheckCleanCache.SetChecked(cfg.CleanCacheOnStop, false);
        TextCacheHours.Text = DiskMaintenanceService.CacheHours.ToString();
        TextOutputMinutes.Text = DiskMaintenanceService.OutputMinutes.ToString();
        TextDiskLimit.Text = cfg.DiskWarningGiB.ToString();

        // 界面语言（18 语言复选列表）
        BuildLanguageList();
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

    // ---------------- AI Agent 接入（本机 MCP） ----------------

    /// <summary>刷新 MCP 服务状态行（运行中 / 未启用 / 启动失败）。</summary>
    private void RefreshMcpStatus()
    {
        if (AgentMcpHost.IsRunning)
            LabMcpStatus.Text = Lang.Text("Setup.Ayakaleaf.Mcp.Status.Running") + " " + AgentMcpHost.EndpointUrl;
        else if (Config.Ayakaleaf.McpEnabled && !string.IsNullOrEmpty(AgentMcpHost.LastError))
            LabMcpStatus.Text = Lang.Text("Setup.Ayakaleaf.Mcp.Status.Failed") + " " + AgentMcpHost.LastError;
        else
            LabMcpStatus.Text = Lang.Text("Setup.Ayakaleaf.Mcp.Status.Off");
    }

    private void McpCheckChange(object senderRaw, bool user)
    {
        if (ModAnimation.AniControlEnabled != 0)
            return;
        var box = (MyCheckBox)senderRaw;
        var enabled = box.Checked == true;
        ConfigService.TrySetValue("AyakaleafMcpEnabled", enabled);
        if (enabled)
            TextMcpToken.Text = AgentMcpHost.EnsureToken();
        AgentMcpHost.ApplyConfig();
        RefreshMcpStatus();
        if (enabled && user)
            _ = RefreshProjectsAsync(silent: false);
    }

    private void McpPortLostFocus(object sender, RoutedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled != 0)
            return;
        if (!int.TryParse(TextMcpPort.Text.Trim(), out var port) || port < 1 || port > 65535)
        {
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.Port.Invalid"), log: false);
            TextMcpPort.Text = Config.Ayakaleaf.McpPort.ToString();
            return;
        }
        ConfigService.TrySetValue("AyakaleafMcpPort", port);
        AgentMcpHost.ApplyConfig();
        RefreshMcpStatus();
    }

    private void BtnMcpTokenReset_OnClick(object sender, MouseButtonEventArgs e)
    {
        TextMcpToken.Text = AgentMcpHost.ResetToken();
        RefreshMcpStatus();
        HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.TokenReset.Hint"), log: false);
    }

    private async void BtnMcpRefreshProjects_OnClick(object sender, MouseButtonEventArgs e) =>
        await RefreshProjectsAsync(silent: false);

    /// <summary>抑制程序化刷新项目下拉时的选中写入（只有用户手动选择才持久化）。</summary>
    private bool _suppressProjectSelectionWrite;

    /// <summary>刷新项目下拉框（服务未运行时清空并静默跳过）；恢复当前默认项目的选中状态。</summary>
    private async Task RefreshProjectsAsync(bool silent)
    {
        if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer))
        {
            _suppressProjectSelectionWrite = true;
            try { ComboMcpProjects.ItemsSource = null; }
            finally { _suppressProjectSelectionWrite = false; }
            if (!silent)
                HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.Projects.Offline"), log: false);
            return;
        }
        try
        {
            var projects = await OverleafProjectCatalog.ListAsync();
            _suppressProjectSelectionWrite = true;
            try
            {
                ComboMcpProjects.ItemsSource = projects;
                if (projects.Count > 0)
                {
                    var savedId = (Config.Ayakaleaf.McpDefaultProjectId ?? "").Trim();
                    var index = string.IsNullOrEmpty(savedId)
                        ? -1
                        : projects.FindIndex(p =>
                            string.Equals(p.Id, savedId, StringComparison.OrdinalIgnoreCase));
                    ComboMcpProjects.SelectedIndex = index >= 0 ? index : 0;
                }
            }
            finally
            {
                _suppressProjectSelectionWrite = false;
            }
        }
        catch (Exception ex)
        {
            if (!silent)
                HintService.Hint(ex.Message, log: false);
        }
    }

    /// <summary>用户手动选择默认项目：写入配置（省略 project_id 时 MCP 项目工具作用于该项目）。</summary>
    private void ComboMcpProjects_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProjectSelectionWrite || ModAnimation.AniControlEnabled != 0)
            return;
        if (ComboMcpProjects.SelectedItem is OverleafProjectInfo project)
            ConfigService.TrySetValue("AyakaleafMcpDefaultProjectId", project.Id);
    }

    private async void BtnMcpCopyClaude_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.ClaudeCommands);

    private async void BtnMcpCopyDeveco_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.DevecoJson);

    private async void BtnMcpCopyZCode_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.ZCodeJson);

    private async void BtnMcpCopyWorkBuddy_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.WorkBuddyJson);

    private async void BtnMcpCopyChatGpt_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.CodexToml);

    private async void BtnMcpCopyAntigravity_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.AntigravityJson);

    private async void BtnMcpCopyGeneric_OnClick(object sender, MouseButtonEventArgs e) =>
        await CopyMcpConfigAsync(AgentClientConfig.GenericJson);

    /// <summary>
    ///     生成并复制客户端配置：仅含启动器本机 MCP 单服务器（不含 Overleaf 个人访问令牌）；
    ///     默认项目仅影响项目工具的缺省目标，未选择默认项目不阻塞复制。
    /// </summary>
    private Task CopyMcpConfigAsync(Func<string, string> build)
    {
        var launcherToken = AgentMcpHost.EnsureToken();
        TextMcpToken.Text = launcherToken;
        try
        {
            Clipboard.SetText(build(launcherToken));
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.Mcp.Copied"), log: false);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Ayakaleaf] 复制 MCP 客户端配置失败");
        }
        return Task.CompletedTask;
    }

    // ---------------- 模板画廊导入（US3 / US4） ----------------

    /// <summary>手动导入进行中标记（防按钮重复触发，与导入服务的信号量重入保护互补）。</summary>
    private bool _templateImporting;
    private bool _templateServiceRunning;
    private int _templateProbe;

    private void OnImportProgress() => Dispatcher.InvokeAsync(() =>
    {
        if (IsLoaded) RenderTemplateImportStatus();
    });

    /// <summary>
    ///     刷新模板画廊导入区块（US3）：开关关闭时明示「模板画廊未启用」（US4 / FR-009）；
    ///     服务未运行时置灰按钮并提示需先启动服务；否则展示最近一次导入结果
    ///     （成功 / 跳过 / 失败计数 + 触发方式与时间）与失败明细（FR-005 / FR-010）。
    /// </summary>
    private async Task RefreshTemplateImportStatusAsync()
    {
        var probe = ++_templateProbe;
        bool running;
        try
        {
            running = Config.Ayakaleaf.EnableTemplateGallery &&
                await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer);
        }
        catch (Exception) { running = false; }
        if (probe != _templateProbe) return;
        _templateServiceRunning = running;
        RenderTemplateImportStatus();
    }

    private void RenderTemplateImportStatus()
    {
        var galleryEnabled = Config.Ayakaleaf.EnableTemplateGallery;
        var run = TemplateGalleryImportService.LastRun;
        var importing = _templateImporting || run is { IsRunning: true };
        var serviceRunning = _templateServiceRunning || run is { IsRunning: true };

        // 黄色提示行：开关关闭 → 未启用；开启但服务未运行 → 需先启动服务
        if (!galleryEnabled)
        {
            HintTemplateImport.Text = Lang.Text("Setup.Ayakaleaf.Template.Import.Disabled");
            HintTemplateImport.Visibility = Visibility.Visible;
        }
        else if (!serviceRunning)
        {
            HintTemplateImport.Text = Lang.Text("Setup.Ayakaleaf.Template.Import.ServiceOffline");
            HintTemplateImport.Visibility = Visibility.Visible;
        }
        else
        {
            HintTemplateImport.Visibility = Visibility.Collapsed;
        }

        // 状态行：导入进行中 ＞ 从未导入 ＞ 上次运行结果
        if (importing)
        {
            LabTemplateImportStatus.Text = run is { IsRunning: true, CurrentTitle: not null }
                ? Lang.Text("Setup.Ayakaleaf.Template.Import.Progress", run.Items.Count + 1, run.Total, run.CurrentTitle)
                : Lang.Text("Setup.Ayakaleaf.Template.Import.Running");
            LabTemplateImportFailures.Visibility = Visibility.Collapsed;
        }
        else if (run is null)
        {
            LabTemplateImportStatus.Text = Lang.Text("Setup.Ayakaleaf.Template.Import.NotRun");
            LabTemplateImportFailures.Visibility = Visibility.Collapsed;
        }
        else
        {
            var trigger = Lang.Text(run.Trigger == GalleryImportTrigger.Auto
                ? "Setup.Ayakaleaf.Template.Import.Trigger.Auto"
                : "Setup.Ayakaleaf.Template.Import.Trigger.Manual");
            var finishedAt = (run.FinishedAtUtc ?? run.StartedAtUtc).ToLocalTime();
            var successCount = run.Items.Count(i => i.Status == TemplateImportStatus.Success);
            var skippedCount = run.Items.Count(i => i.Status == TemplateImportStatus.Skipped);
            var failedCount = run.Items.Count(i => i.Status == TemplateImportStatus.Failed);
            LabTemplateImportStatus.Text = Lang.Text("Setup.Ayakaleaf.Template.Import.Summary",
                trigger, Lang.Date(finishedAt), successCount, skippedCount, failedCount);

            // 失败明细：整轮全局原因 + 逐模板失败原因（US3 验收 3）
            var failureLines = new List<string>();
            if (!string.IsNullOrEmpty(run.NotSupportedReason))
                failureLines.Add(run.NotSupportedReason);
            failureLines.AddRange(run.Items
                .Where(i => i.Status == TemplateImportStatus.Failed)
                .Select(i => Lang.Text("Setup.Ayakaleaf.Template.Import.FailedItem", i.Title, i.Message)));
            if (failureLines.Count > 0)
            {
                LabTemplateImportFailures.Text = string.Join("\n", failureLines);
                LabTemplateImportFailures.Visibility = Visibility.Visible;
            }
            else
            {
                LabTemplateImportFailures.Visibility = Visibility.Collapsed;
            }
        }

        // 按钮与复选状态：开关开启 + 服务运行 + 未在导入时才可触发
        BtnTemplateReimport.IsEnabled = galleryEnabled && serviceRunning && !importing;
        BtnTemplateReimport.Text = importing
            ? Lang.Text("Setup.Ayakaleaf.Template.Import.Importing")
            : Lang.Text("Setup.Ayakaleaf.Template.Import.Reimport");
        CheckTemplateForceUpdate.IsEnabled = galleryEnabled && !importing;
        BtnRetryTemplates.Visibility = galleryEnabled && !importing && run is { CanRetry: true }
            ? Visibility.Visible : Visibility.Collapsed;
        BtnRetryTemplates.IsEnabled = serviceRunning && !importing;
    }

    /// <summary>
    ///     模板画廊开关切换：复用通用逻辑（写配置 + 重启服务提示），
    ///     并联动刷新导入区块（US4：关闭明示未启用、开启提示重启生效）。
    /// </summary>
    private void TemplateCheckChange(object senderRaw, bool user)
    {
        CheckBoxChange(senderRaw, user);
        _ = RefreshTemplateImportStatusAsync();
    }

    /// <summary>
    ///     手动「重新导入」（US3）：服务未运行时提示先启动；强制更新取复选值
    ///     （服务端对已存在同名模板覆盖发布、版本号递增）；
    ///     导入中按钮禁用并显示「导入中…」，完成后刷新状态行与失败明细。
    /// </summary>
    private async void BtnTemplateReimport_OnClick(object sender, MouseButtonEventArgs e)
    {
        if (_templateImporting || TemplateGalleryImportService.IsImporting || !Config.Ayakaleaf.EnableTemplateGallery)
            return;

        var retry = ReferenceEquals(sender, BtnRetryTemplates);
        var previous = TemplateGalleryImportService.LastRun;
        if (retry && previous is not { CanRetry: true }) return;
        var forceUpdate = retry ? previous!.ForceUpdate : CheckTemplateForceUpdate.Checked == true;
        if (forceUpdate)
        {
            var titles = retry
                ? previous!.Items.Where(i => i.Status == TemplateImportStatus.Failed).Select(i => i.Title)
                : TemplateLibraryService.GetTemplates().Select(t => t.Title);
            if (ModMain.MyMsgBox(Lang.Text("Setup.Ayakaleaf.Template.Import.Confirm", string.Join(" / ", titles)),
                    Lang.Text("Setup.Ayakaleaf.Template.Title"), Lang.Text("Common.Action.Confirm"),
                    Lang.Text("Common.Action.Cancel"), isWarn: true) != 1) return;
        }

        _templateImporting = true;
        RenderTemplateImportStatus();
        try
        {
            if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer))
            {
                HintService.Hint(Lang.Text("Setup.Ayakaleaf.Template.Import.ServiceOffline"), log: false);
                return;
            }
            if (!Config.Ayakaleaf.EnableTemplateGallery || TemplateGalleryImportService.IsImporting) return;
            var userName = LocalUserSession.Instance.Current?.UserName ?? string.Empty;
            var run = retry
                ? await TemplateGalleryImportService.RetryFailedAsync(userName, previous!)
                : await TemplateGalleryImportService.ImportAllAsync(userName, forceUpdate, GalleryImportTrigger.Manual);
            if (run.IsRunning) return;
            CheckTemplateForceUpdate.SetChecked(false, false);
            var successCount = run.Items.Count(i => i.Status == TemplateImportStatus.Success);
            var skippedCount = run.Items.Count(i => i.Status == TemplateImportStatus.Skipped);
            var failedCount = run.Items.Count(i => i.Status == TemplateImportStatus.Failed);
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.Template.Import.Summary",
                Lang.Text("Setup.Ayakaleaf.Template.Import.Trigger.Manual"),
                Lang.Date((run.FinishedAtUtc ?? run.StartedAtUtc).ToLocalTime()),
                successCount, skippedCount, failedCount), log: false);
        }
        catch (Exception ex)
        {
            ModBase.Log(ex, "[Ayakaleaf] 手动导入模板画廊失败");
            HintService.Hint(ex.Message, log: false);
        }
        finally
        {
            _templateImporting = false;
            RenderTemplateImportStatus();
            await RefreshTemplateImportStatusAsync();
        }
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
                Text = $"{lang.Name}（{lang.NativeName}）",
                Height = 22,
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

    private void CheckBoxChange(object senderRaw, bool user)
    {
        var sender = (MyCheckBox)senderRaw;
        if (ModAnimation.AniControlEnabled != 0)
            return;
        ConfigService.TrySetValue(sender.Tag?.ToString() ?? "", sender.Checked ?? false);
        if (user && sender != CheckCleanCache && sender != CheckCompactVhdx)
            HintService.Hint(Lang.Text("Setup.Ayakaleaf.RestartHint"), log: false);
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

    private void RadioBoxChange(object senderRaw, ModBase.RouteEventArgs e)
    {
        var sender = (MyRadioBox)senderRaw;
        var gotCfg = sender.Tag?.ToString()?.Split("/") ?? System.Array.Empty<string>();
        if (ModAnimation.AniControlEnabled != 0 || gotCfg.Length < 2)
            return;
        ConfigService.TrySetValue(gotCfg[0], int.Parse(gotCfg[1]));
        HintService.Hint(Lang.Text("Setup.Ayakaleaf.RestartHint"), log: false);
    }

    private void TextLostFocus(object sender, RoutedEventArgs e)
    {
        if (ModAnimation.AniControlEnabled != 0)
            return;
        var box = (MyTextBox)sender;
        var tag = box.Tag?.ToString();
        if (string.IsNullOrEmpty(tag))
            return;
        // 整数项：配额 / 内存上限（MB）/ CPU 核心上限，解析失败按 0 处理
        if (tag is "AyakaleafAiTokenQuota" or "AyakaleafMemoryLimitMb" or "AyakaleafCpuLimitCores")
        {
            ConfigService.TrySetValue(tag, int.TryParse(box.Text.Trim(), out var value) ? value : 0);
            return;
        }
        ConfigService.TrySetValue(tag, box.Text);
    }
}
