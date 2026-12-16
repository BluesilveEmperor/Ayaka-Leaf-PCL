using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.Json.Serialization;
using PCL.Network;
using PCL.Core.App.Localization;

namespace PCL;

public partial class PageSetupFeedback
{
    private bool _isLoaded;

    public ModLoader.LoaderTask<bool, List<Feedback>> Loader;

    /// <summary>
    /// Issue 标签名（小写）→ 状态面板映射，随本仓库（Ayaka-Leaf-PCL）默认标签。
    /// <c>closed</c> 并非真实标签，而是「issue 已关闭」的伪标签（见 <see cref="ResolveTag"/>）。
    /// </summary>
    private static readonly Dictionary<string, (Func<PageSetupFeedback, StackPanel> Panel, string Icon)> TagMap = new()
    {
        ["bug"] = (p => p.PanListProcessing, "Blocks/CommandBlock.png"),
        ["question"] = (p => p.PanListWaitingProcess, "Blocks/RedstoneBlock.png"),
        ["help wanted"] = (p => p.PanListWait, "Blocks/Anvil.png"),
        ["enhancement"] = (p => p.PanListUpnext, "Blocks/RedstoneLampOn.png"),
        ["closed"] = (p => p.PanListCompleted, "Blocks/Grass.png"),
        ["wontfix"] = (p => p.PanListDecline, "Blocks/CobbleStone.png"),
        ["invalid"] = (p => p.PanListIgnored, "Blocks/CobbleStone.png"),
        ["duplicate"] = (p => p.PanListDuplicate, "Blocks/CobbleStone.png"),
    };

    public PageSetupFeedback()
    {
        InitializeComponent();
        Loader = new ModLoader.LoaderTask<bool, List<Feedback>>("FeedbackList", FeedbackListGet);
        Loaded += PageOtherFeedback_Loaded;
    }

    private void PageOtherFeedback_Loaded(object sender, RoutedEventArgs e)
    {
        PageLoaderInit(Load, PanLoad, PanContent, PanInfo, Loader, _ => RefreshList());
        // 重复加载部分
        PanBack.ScrollToHome();
        // 非重复加载部分
        if (_isLoaded)
            return;
        _isLoaded = true;
    }

    public void FeedbackListGet(ModLoader.LoaderTask<bool, List<Feedback>> task)
    {
        var list = Requester.FetchJson(
            "https://api.github.com/repos/BluesilveEmperor/Ayaka-Leaf-PCL/issues?state=all&sort=created&per_page=200",
            new RequestParam
            {
                Retries = 3,
                UseBrowserUserAgent = true
            }) as JsonArray; // 获取近期 200 条数据就够了
        if (list is null)
            throw new Exception(Lang.Text("Setup.Feedback.LoadFailed"));
        var res = new List<Feedback>();
        foreach (var i in list)
        {
            if (i is not JsonObject issue) continue;
            var pullRequestToken = issue["pull_request"];
            if (pullRequestToken is not null && pullRequestToken.GetValueKind() != JsonValueKind.Null) continue;

            var item = issue.Deserialize<Feedback>()!;
            item.User = issue["user"]!["login"]!.ToString();
            item.Id = issue["number"]!.ToString();

            var issueType = Lang.Text("Setup.Feedback.Uncategorized");
            var typeToken = issue["type"];
            if (typeToken is not null && typeToken.GetValueKind() == JsonValueKind.Object)
            {
                var typeNameToken = typeToken["name"];
                if (typeNameToken is not null) issueType = typeNameToken.ToString().ToLower();
            }

            item.Type = issueType;

            if (issue["labels"] is JsonArray thisTags)
                foreach (var thisTag in thisTags)
                    if (thisTag is JsonObject tagObj)
                    {
                        var name = tagObj["name"]?.ToString();
                        if (!string.IsNullOrEmpty(name)) item.Tags.Add(name.ToLowerInvariant());
                    }

            res.Add(item);
        }

        task.output = res;
    }

    private MyListItem CreateFeedbackItem(Feedback item, string logo)
    {
        var li = new MyListItem
        {
            Title = item.Title,
            Type = MyListItem.CheckType.Clickable,
            Info = $"{item.User} | {Lang.Date(item.Time)}",
            Logo = ModBase.pathImage + logo,
            Tags = item.Type
        };

        li.Click += (_, _) => ShowFeedbackDetail(item);

        return li;
    }

    private void ShowFeedbackDetail(Feedback item)
    {
        var timeSpanText = Lang.TimeSpan(item.Time - DateTime.Now);
        switch (ModMain.MyMsgBoxMarkdown(
                    Lang.Text("Setup.Feedback.Item.Submitter", item.User, timeSpanText) + "\n" +
                    Lang.Text("Setup.Feedback.Item.Type", item.Type) + "\n\n" +
                    item.Content,
                    $"#{item.Id} {item.Title}", button2: Lang.Text("Setup.Feedback.Item.ViewDetail")))
        {
            case 2:
            {
                ModBase.OpenWebsite(item.Url);
                break;
            }
        }
    }

    private void SetPanelVisibility(StackPanel panel, MyCard card)
    {
        card.Visibility = panel.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// 解析 issue 的归类标签：重复 / 拒绝 / 忽略优先，其次「已关闭 → 已完成」，
    /// 最后回落打开状态下第一个可识别的功能标签；无法归类返回 null（不展示）。
    /// </summary>
    private static string? ResolveTag(Feedback item)
    {
        if (item.Tags.Contains("duplicate")) return "duplicate";
        if (item.Tags.Contains("wontfix")) return "wontfix";
        if (item.Tags.Contains("invalid")) return "invalid";
        if (item.State == "closed") return "closed";
        return item.Tags.Find(TagMap.ContainsKey);
    }

    public void RefreshList()
    {
        PanListProcessing.Children.Clear();
        PanListWaitingProcess.Children.Clear();
        PanListWait.Children.Clear();
        PanListUpnext.Children.Clear();
        PanListCompleted.Children.Clear();
        PanListDecline.Children.Clear();
        PanListIgnored.Children.Clear();
        PanListDuplicate.Children.Clear();

        foreach (var item in Loader.output)
        {
            var tag = ResolveTag(item);
            if (tag is not null)
            {
                var (panel, icon) = TagMap[tag];
                panel(this).Children.Add(CreateFeedbackItem(item, icon));
            }
        }

        SetPanelVisibility(PanListProcessing, PanContentProcessing);
        SetPanelVisibility(PanListWaitingProcess, PanContentWaitingProcess);
        SetPanelVisibility(PanListWait, PanContentWait);
        SetPanelVisibility(PanListUpnext, PanContentUpnext);
        SetPanelVisibility(PanListCompleted, PanContentCompleted);
        SetPanelVisibility(PanListDecline, PanContentDecline);
        SetPanelVisibility(PanListIgnored, PanContentIgnored);
        SetPanelVisibility(PanListDuplicate, PanContentDuplicate);
    }

    private void Feedback_Click(object sender, MouseButtonEventArgs e)
    {
        PageSetupLeft.TryFeedback();
    }

    public class Feedback
    {
        [JsonIgnore]
        public string User { get; set; } = string.Empty;
        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;
        [JsonPropertyName("created_at")]
        public DateTime Time { get; init; }
        [JsonPropertyName("state")]
        public string State { get; init; } = "open";
        [JsonPropertyName("body")]
        public string Content { get; init; } = string.Empty;
        [JsonPropertyName("html_url")]
        public string Url { get; init; } = string.Empty;
        [JsonIgnore]
        public string Id { get; set; } = string.Empty;
        public List<string> Tags { get; } = new();
        public string Type { get; set; } = string.Empty;
    }
}