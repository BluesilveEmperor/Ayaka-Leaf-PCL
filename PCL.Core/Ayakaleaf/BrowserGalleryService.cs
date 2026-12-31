using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf;

internal static class BrowserGalleryService
{
    private const string Container = AyakaleafService.OverleafContainer;
    private const string Root = "/overleaf/services/web/public/ayaka-gallery";
    private const string Site = "/etc/nginx/vhost-extras/overleaf/ayaka-gallery.conf";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static string Version => $"{System.Windows.Application.ResourceAssembly.ManifestModule.ModuleVersionId:N}-{typeof(BrowserGalleryService).Assembly.ManifestModule.ModuleVersionId:N}";
    internal static string ScriptTag => $"<script nonce=\"$ayaka_csp_nonce\" src=\"/ayaka-gallery/gallery-nav.js?v={Version}\" defer></script>";

    // 画廊有自己的样式和脚本。覆盖外层 sub_filter，避免再注入站点脚本或替换模板中的品牌名称。
    private const string Location = """
        location ^~ /ayaka-gallery/ {
            root /overleaf/services/web/public;
            index index.html;
            try_files $uri $uri/ =404;
            charset utf-8;
            sub_filter '</head>' '</head>';
            add_header Cache-Control "no-store";
            add_header X-Content-Type-Options "nosniff";
            add_header Content-Security-Policy "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self' https://raw.githubusercontent.com; form-action 'none'";
        }
        """;

    // 新启动的服务和升级后仍在运行的服务共用此入口，无需重启容器或清理项目。
    internal static async Task EnsureAsync(Action<string> progress, bool starting)
    {
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            bool installed = false;
            try
            {
                var check = await WslcInterop.RunAsync(
                    $"exec {Container} sh -c \"test -s {Root}/index.html && test -s {Site} && test -s /overleaf/services/web/public/ayaka-portable-zip.js && test -s /overleaf/services/web/public/ayaka-jszip.js && grep -Fq 'gallery-nav.js?v={Version}' /etc/nginx/conf.d/ayaka-lang.conf\"", 10000);
                if (check.IsSuccess && !starting) return;
                if (!starting && !await AyakaleafService.EnsureBrowserScriptAssetsAsync())
                {
                    progress("浏览器导出脚本更新失败，仍可下载原始 ZIP。");
                    return;
                }
                installed = check.IsSuccess || await InstallAsync();
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, "[Ayakaleaf] 生成浏览器画廊失败");
            }
            if (!installed)
            {
                progress("浏览器本地画廊部署失败，仍可从工作台打开。");
                if (!starting) return;
            }
            await AyakaleafService.WriteBrowserFiltersAsync(progress, installed);
        }
        finally { Gate.Release(); }
    }

    private static async Task<bool> InstallAsync()
    {
        var name = "ayaka-gallery-" + Guid.NewGuid().ToString("N") + ".tar";
        var local = Path.Combine(Path.GetTempPath(), name);
        var remote = "/tmp/" + name;
        try
        {
            // 一次传输全部内置工程，避免每个预览图和压缩包都启动一个 WSLC 进程。
            using (var file = new FileStream(local, FileMode.CreateNew, FileAccess.Write))
                BrowserGalleryBundle.Write(file);
            var copy = await WslcInterop.CopyToContainerAsync(Container, local, remote);
            if (!copy.IsSuccess)
            {
                // 部分 WSLC 版本没有 container cp，改用标准输入，不把大文件放进命令行。
                var data = Convert.ToBase64String(await File.ReadAllBytesAsync(local));
                copy = await WslcInterop.RunStreamingAsync(
                    $"exec -i {Container} sh -c \"base64 -d > {remote}\"", null, null, 120000, standardInput: data);
            }
            if (!copy.IsSuccess) throw new IOException(copy.ErrorText);
            var unpack = await WslcInterop.RunAsync(
                $"exec {Container} sh -c \"set -e; umask 022; tar -tf {remote} >/dev/null; mkdir -p {Root} /etc/nginx/vhost-extras/overleaf; rm -f {Root}/packages/lsu-bachelor.zip {Root}/packages/xjnu-bachelor.zip {Root}/packages/xjnu-master.zip; tar --no-same-owner -xf {remote} -C {Root}; test -s {Root}/gallery-nav.js\"");
            if (!unpack.IsSuccess) throw new IOException(unpack.ErrorText);
            if (!await WslcInterop.WriteTextToContainerAsync(Container, Site, Location)) return false;
            LogWrapper.Info("[Ayakaleaf] 浏览器本地画廊已部署到 /ayaka-gallery/");
            return true;
        }
        finally
        {
            File.Delete(local);
            await WslcInterop.RunAsync($"exec {Container} rm -f {remote}", 10000);
        }
    }
}
