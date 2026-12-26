using PCL.Core.App;

namespace PCL;

public partial class PageSetupAyakaleafGit
{
    public PageSetupAyakaleafGit()
    {
        InitializeComponent();
    }

    protected override void Reload()
    {
        var cfg = Config.Ayakaleaf;
        // Git-Bridge / MCP
        CheckGitBridge.SetChecked(cfg.EnableGitBridge, false);

        // Git 双向同步
        CheckGithub.SetChecked(cfg.EnableGithubSync, false);
        TextGithubUrl.Text = cfg.GithubSyncUrl;
        TextGithubClientId.Text = cfg.GithubClientId;
        TextGithubClientSecret.Password = cfg.GithubClientSecret;
        CheckGitlab.SetChecked(cfg.EnableGitlabSync, false);
        TextGitlabUrl.Text = cfg.GitlabSyncUrl;
        TextGitlabClientId.Text = cfg.GitlabClientId;
        TextGitlabClientSecret.Password = cfg.GitlabClientSecret;
        CheckGitea.SetChecked(cfg.EnableGiteaSync, false);
        TextGiteaUrl.Text = cfg.GiteaSyncUrl;
        TextGiteaClientId.Text = cfg.GiteaClientId;
        TextGiteaClientSecret.Password = cfg.GiteaClientSecret;
    }
}
