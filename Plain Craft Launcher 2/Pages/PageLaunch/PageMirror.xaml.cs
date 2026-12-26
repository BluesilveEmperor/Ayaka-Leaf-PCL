using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PCL.Core.App;
using PCL.Core.Ayakaleaf;
using PCL.Core.UI;

namespace PCL;

public partial class PageMirror
{
    private int _busy;
    private IReadOnlyList<RuntimeImagePackages.InstalledPackage> _checkedPackages = [];
    private readonly List<MyRadioBox> _variantRadios = new();
    private readonly Dictionary<MyRadioBox, string> _variantIds = new();

    public PageMirror()
    {
        InitializeComponent();
        // 变体选项按服务注册表动态生成（含体积标注，US3/SC-003）：
        // 注册表新增变体时此页无需改动。
        for (var i = 0; i < AyakaleafService.OverleafVariants.Count; i++)
        {
            var variant = AyakaleafService.OverleafVariants[i];
            var radio = new MyRadioBox
            {
                Height = 24,
                Margin = i == 0 ? new Thickness(0) : new Thickness(0, 8, 0, 0),
                Text = $"{variant.Label}（{variant.SizeLabel}）",
            };
            radio.Check += RadioVariant_Check;
            _variantRadios.Add(radio);
            _variantIds.Add(radio, variant.Id);
            PanVariants.Children.Add(radio);
        }
        RefreshVariantSelection();
        Loaded += (_, _) => RefreshImages();
    }

    /// <summary>
    /// 按配置恢复变体选中态并刷新提示（镜像覆盖配置优先生效时说明）。
    /// </summary>
    private void RefreshVariantSelection()
    {
        var selected = AyakaleafService.SelectedOverleafVariant;
        foreach (var radio in _variantRadios)
            radio.SetChecked(_variantIds[radio] == selected.Id, false);
        RefreshVariantHint();
    }

    private void RefreshVariantHint()
    {
        var selected = AyakaleafService.SelectedOverleafVariant;
        var tarball = Path.Combine(AyakaleafService.RuntimeDirectory, "images", selected.TarballName);
        var tarballExists = File.Exists(tarball);
        var overridden = !string.IsNullOrWhiteSpace(Config.Ayakaleaf.OverleafImage);
        var hint =
            $"当前选中：{selected.Label}，镜像 {selected.Tag}。" +
            (tarballExists
                ? $"部署将加载镜像包 {selected.TarballName}（{selected.SizeLabel}）。"
                : $"本地没有离线包 {selected.TarballName}。已加载的镜像仍可使用，重新导入前请补回离线包。");
        if (overridden)
            hint += " 注意：已设置显式镜像覆盖（设置 → 资源与磁盘 → 高级），启动时以覆盖值为准。";
        LabVariantHint.Text = hint;
    }

    /// <summary>变体切换：持久化选择并刷新提示（US3）。</summary>
    private void RadioVariant_Check(object sender, ModBase.RouteEventArgs e)
    {
        if (sender is MyRadioBox radio && _variantIds.TryGetValue(radio, out var id))
            Config.Ayakaleaf.ImageVariant = id;
        RefreshVariantHint();
    }

    private bool TryLock() => Interlocked.Exchange(ref _busy, 1) == 0;

    private void Unlock() => Interlocked.Exchange(ref _busy, 0);

    private async void RefreshImages()
    {
        if (_checkedPackages.Count > 0) ClearPackageMatches();
        if (!Config.Ayakaleaf.Deployed)
        {
            PanImages.Children.Clear();
            PanImages.Children.Add(new TextBlock
            {
                Text = "尚未部署内嵌运行时，请先在「服务」页完成部署。",
                Opacity = 0.6,
                FontSize = 12.5,
            });
            LabCurrentImage.Text = "";
            LabImageHint.Visibility = Visibility.Collapsed;
            return;
        }
        PanImages.Children.Clear();
        PanImages.Children.Add(new TextBlock { Text = "正在获取镜像列表…", Opacity = 0.6, FontSize = 12.5 });
        List<AyakaleafImage> images;
        try
        {
            images = await AyakaleafService.ListImagesAsync();
            await RefreshImageSummary(images);
        }
        catch (Exception ex)
        {
            PanImages.Children.Clear();
            PanImages.Children.Add(new TextBlock { Text = "获取镜像列表失败：" + ex.Message, Opacity = 0.6, FontSize = 12.5 });
            return;
        }
        PanImages.Children.Clear();
        if (images.Count == 0)
        {
            PanImages.Children.Add(new TextBlock
            {
                Text = "暂无镜像，请导入镜像文件或完成部署。",
                Opacity = 0.6,
                FontSize = 12.5,
            });
            return;
        }
        foreach (var image in images)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock
            {
                Text = $"{image.Repository}:{image.Tag}",
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(name, 0);
            var size = new TextBlock
            {
                Text = $"{image.Size}    {image.Created}",
                Opacity = 0.6,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 12, 0),
            };
            Grid.SetColumn(size, 1);
            var btnRemove = new MyIconButton { SvgIcon = "lucide/trash-2", LogoScale = 1.0, Opacity = 0.7 };
            var repo = image.Repository;
            var tag = image.Tag;
            btnRemove.Click += (_, _) => RemoveImage(repo, tag);
            Grid.SetColumn(btnRemove, 2);
            row.Children.Add(name);
            row.Children.Add(size);
            row.Children.Add(btnRemove);
            PanImages.Children.Add(row);
        }
    }

    private void RemoveImage(string repository, string tag)
    {
        if (ModMain.MyMsgBox($"确定删除镜像 {repository}:{tag} 吗？", "删除镜像",
                "删除", "取消", isWarn: true) != 1)
            return;
        if (!TryLock()) return;
        ModBase.RunInNewThread(() =>
        {
            try
            {
                AyakaleafService.RemoveImageAsync(repository, tag).GetAwaiter().GetResult();
                ModBase.RunInUi(() =>
                {
                    HintService.Hint("镜像已删除", HintType.Success);
                    RefreshImages();
                });
            }
            catch (Exception ex)
            {
                ModBase.RunInUi(() => HintService.Hint(ex.Message, HintType.Error));
            }
            finally
            {
                Unlock();
            }
        }, "Ayakaleaf ImageRemove");
    }

    private void BtnRefreshImages_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => RefreshImages();

    /// <summary>
    /// 刷新「当前镜像」摘要与升级提示（Phase 9 镜像版本管理）：
    /// 1. 显示启动配置实际使用的 Overleaf 镜像（含配置覆盖）；
    /// 2. 该镜像不在本地镜像列表 → 警告启动会失败，需先导入镜像包；
    /// 3. 运行中的 overleaf 容器镜像与配置不一致 → 提示重启服务将用新镜像重建容器。
    /// </summary>
    private async Task RefreshImageSummary(List<AyakaleafImage> images)
    {
        var effective = AyakaleafService.EffectiveOverleafImage;
        LabCurrentImage.Text = $"当前使用的 Overleaf 镜像：{effective}";

        var hasEffective = images.Any(i => $"{i.Repository}:{i.Tag}" == effective);
        var hint = hasEffective
            ? ""
            : "警告：配置的镜像不在本地镜像列表中，启动服务将失败。请先导入对应镜像包，或在「设置 → 资源与磁盘 → 高级」中修正镜像配置。";

        var containers = await AyakaleafService.GetContainersAsync();
        var overleaf = containers.FirstOrDefault(c => c.Name == AyakaleafService.OverleafContainer);
        if (hasEffective && overleaf != null && overleaf.Image != effective)
            hint = $"提示：运行中的容器仍在使用镜像 {overleaf.Image}，与当前配置（{effective}）不一致。重启服务将使用新镜像重建容器，数据卷不受影响。";

        if (hint.Length == 0)
        {
            LabImageHint.Visibility = Visibility.Collapsed;
            return;
        }
        LabImageHint.Text = hint;
        LabImageHint.Visibility = Visibility.Visible;
    }

    private void ClearPackageMatches()
    {
        _checkedPackages = [];
        PanMatches.Visibility = Visibility.Collapsed;
        PackageList.ItemsSource = null;
        LabRecycle.Visibility = Visibility.Collapsed;
    }

    private async void BtnCheckPackages_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!TryLock()) return;
        BtnCheckPackages.IsEnabled = false;
        ClearPackageMatches();
        LabRecycle.Text = "正在核对离线包…";
        LabRecycle.Visibility = Visibility.Visible;
        try
        {
            IProgress<string> progress = new Progress<string>(msg => LabRecycle.Text = msg);
            var packs = await RuntimeImagePackages.FindInstalledAsync(progress.Report);
            if (packs.Count == 0)
            {
                LabRecycle.Text = "未发现与已加载镜像完全匹配的内置离线包。";
                return;
            }
            _checkedPackages = packs;
            var size = DiskMaintenanceService.FormatSize(packs.Sum(p => p.Bytes));
            LabRecycle.Text = $"已匹配 {packs.Count} 个离线包，共 {size}。";
            PackageList.ItemsSource = packs.Select(p => new
            {
                Name = Path.GetFileName(p.Path),
                Size = DiskMaintenanceService.FormatSize(p.Bytes)
            }).ToArray();
            PanMatches.Visibility = Visibility.Visible;
        }
        catch (Exception ex) { LabRecycle.Text = "核对失败。" + ex.Message; }
        finally
        {
            BtnCheckPackages.IsEnabled = true;
            Unlock();
        }
    }

    private async void BtnRecycle_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var packs = _checkedPackages;
        if (packs.Count == 0 || !TryLock()) return;
        BtnRecycle.IsEnabled = BtnCheckPackages.IsEnabled = false;
        try
        {
            var folder = Path.GetDirectoryName(packs[0].Path);
            var size = DiskMaintenanceService.FormatSize(packs.Sum(p => p.Bytes));
            var body = new ContentPresenter
            {
                Width = 510,
                ContentTemplate = (DataTemplate)FindResource("RecycleConfirmation"),
                Content = new
                {
                    Heading = $"{packs.Count} 个离线镜像包",
                    TotalSize = size,
                    Folder = folder,
                    Rows = PackageList.ItemsSource
                }
            };
            var summary = $"将 {packs.Count} 个离线包（{size}）移入回收站？目录 {folder} 可能由多个启动器共用。未备份时请取消。\n"
                          + string.Join("\n", packs.Select(p => Path.GetFileName(p.Path)));
            if (ModMain.MyMsgBox(summary, "回收离线镜像包", "移入回收站", "取消", isWarn: true, body: body) != 1)
                return;

            // 仅显式确认后才进入回收流程。即使部分回收失败，旧的核对结果也不再适用。
            ClearPackageMatches();
            LabRecycle.Text = "正在移入回收站…";
            LabRecycle.Visibility = Visibility.Visible;
            await RuntimeImagePackages.RecycleAsync(packs);
            LabRecycle.Text = "镜像包已移入回收站。";
        }
        catch (OperationCanceledException) { LabRecycle.Text = "已取消后续操作。"; }
        catch (Exception ex) { LabRecycle.Text = "操作未完成。" + ex.Message; }
        finally
        {
            BtnRecycle.IsEnabled = BtnCheckPackages.IsEnabled = true;
            RefreshVariantHint();
            Unlock();
        }
    }

    private void BtnImport_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!Config.Ayakaleaf.Deployed)
        {
            HintService.Hint("请先在「服务」页完成内嵌运行时部署", HintType.Info);
            return;
        }
        var tar = SystemDialogs.SelectFile("镜像文件|*.tar;*.tar.gz;*.tgz|全部文件|*.*", "选择镜像文件",
            AyakaleafService.RuntimeDirectory);
        if (string.IsNullOrEmpty(tar)) return;
        if (!TryLock()) return;
        BtnImport.IsEnabled = false;
        LabImportProgress.Visibility = Visibility.Visible;
        LabImportProgress.Text = $"正在导入 {Path.GetFileName(tar)}（大文件需要数分钟）…";
        ModBase.RunInNewThread(() =>
        {
            try
            {
                AyakaleafService.ImportImageAsync(tar).GetAwaiter().GetResult();
                ModBase.RunInUi(() =>
                {
                    HintService.Hint("镜像导入完成", HintType.Success);
                    LabImportProgress.Visibility = Visibility.Collapsed;
                    RefreshImages();
                });
            }
            catch (Exception ex)
            {
                ModBase.Log(ex, "[Ayakaleaf] 镜像导入失败");
                ModBase.RunInUi(() =>
                {
                    HintService.Hint(ex.Message, HintType.Error);
                    LabImportProgress.Text = ex.Message;
                });
            }
            finally
            {
                Unlock();
                ModBase.RunInUi(() => BtnImport.IsEnabled = true);
            }
        }, "Ayakaleaf ImageImport");
    }
}
