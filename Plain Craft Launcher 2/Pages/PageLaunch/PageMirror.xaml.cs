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

    public PageMirror()
    {
        InitializeComponent();
        // 变体选项文案来自服务注册表（含体积标注，US3/SC-003）
        RadioVariantFull.Text = $"{AyakaleafService.OverleafVariants[0].Label}（{AyakaleafService.OverleafVariants[0].SizeLabel}）";
        RadioVariantCn.Text = $"{AyakaleafService.OverleafVariants[1].Label}（{AyakaleafService.OverleafVariants[1].SizeLabel}）";
        RadioVariantHs.Text = $"{AyakaleafService.OverleafVariants[2].Label}（{AyakaleafService.OverleafVariants[2].SizeLabel}）";
        RefreshVariantSelection();
        Loaded += (_, _) => RefreshImages();
    }

    /// <summary>
    /// 按配置恢复变体选中态并刷新提示（镜像覆盖配置优先生效时说明）。
    /// </summary>
    private void RefreshVariantSelection()
    {
        var selected = AyakaleafService.SelectedOverleafVariant;
        RadioVariantFull.SetChecked(selected.Id == AyakaleafService.OverleafVariants[0].Id, false);
        RadioVariantCn.SetChecked(selected.Id == AyakaleafService.OverleafVariants[1].Id, false);
        RadioVariantHs.SetChecked(selected.Id == AyakaleafService.OverleafVariants[2].Id, false);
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
                : $"未找到镜像包 {selected.TarballName}，部署前请先将其放入 runtime\\images，或改选另一变体。");
        if (overridden)
            hint += " 注意：已设置显式镜像覆盖（设置 → Ayakaleaf → 高级），启动时以覆盖值为准。";
        LabVariantHint.Text = hint;
    }

    /// <summary>变体切换：持久化选择并刷新提示（US3）。</summary>
    private void RadioVariant_Check(object sender, ModBase.RouteEventArgs e)
    {
        if (sender == RadioVariantFull)
            Config.Ayakaleaf.ImageVariant = AyakaleafService.OverleafVariants[0].Id;
        else if (sender == RadioVariantCn)
            Config.Ayakaleaf.ImageVariant = AyakaleafService.OverleafVariants[1].Id;
        else if (sender == RadioVariantHs)
            Config.Ayakaleaf.ImageVariant = AyakaleafService.OverleafVariants[2].Id;
        RefreshVariantHint();
    }

    private bool TryLock() => Interlocked.Exchange(ref _busy, 1) == 0;

    private void Unlock() => Interlocked.Exchange(ref _busy, 0);

    private async void RefreshImages()
    {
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
            : "警告：配置的镜像不在本地镜像列表中，启动服务将失败。请先导入对应镜像包，或在「设置 → Ayakaleaf → 高级」中修正镜像配置。";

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
