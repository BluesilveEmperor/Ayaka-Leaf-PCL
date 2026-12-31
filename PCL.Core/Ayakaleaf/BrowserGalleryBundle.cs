using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace PCL.Core.Ayakaleaf;

/// <summary>从启动器现有资源生成浏览器静态站点，不打包本地用户数据或会话。</summary>
internal static class BrowserGalleryBundle
{
    private static string Read(string path)
    {
        var uri = new Uri("pack://application:,,,/Resources/ayakaleaf/" + path);
        using var stream = Application.GetResourceStream(uri)?.Stream ?? throw new FileNotFoundException(path);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static string ZipScript()
    {
        string Asset(string file)
        {
            using var stream = typeof(BrowserGalleryBundle).Assembly.GetManifestResourceStream(
                "PCL.Core.Ayakaleaf.Assets." + file) ?? throw new FileNotFoundException(file);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        return "/*\n" + Asset("jszip.LICENSE.txt") + "\n*/\n" + Asset("jszip.min.js");
    }

    internal static void Write(Stream output)
    {
        using var tar = new TarWriter(output, TarEntryFormat.Ustar, leaveOpen: true);
        void Add(string path, byte[] data)
        {
            using var stream = new MemoryStream(data, writable: false);
            tar.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, path)
            {
                DataStream = stream,
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead
            });
        }

        Add("jszip.js", Encoding.UTF8.GetBytes(ZipScript()));
        var catalog = Read("gallery/catalog.js");
        Add("catalog.js", Encoding.UTF8.GetBytes(catalog));
        foreach (var name in new[] { "index.html", "gallery.css", "gallery.js" })
            Add(name, Encoding.UTF8.GetBytes(Read("gallery/" + name)));
        Add("gallery-nav.js", Encoding.UTF8.GetBytes(Read("gallery-nav.js").Replace("__AYAKA_ORIGINS__", "null")));

        using var json = JsonDocument.Parse(catalog[catalog.IndexOf('[')..(catalog.LastIndexOf(']') + 1)]);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in json.RootElement.EnumerateArray())
        foreach (var variant in row.GetProperty("options").EnumerateObject())
        {
            if (!variant.Value.TryGetProperty("id", out var key)) continue;
            var id = key.GetString() ?? throw new InvalidDataException("模板缺少标识");
            if (!ids.Add(id)) continue;
            var info = TemplateLibraryService.GetGalleryTemplate(id) ?? throw new FileNotFoundException(id);
            Add($"preview/{id}.png", TemplateLibraryService.LoadPreview(info) ?? throw new FileNotFoundException(id));
            if (!info.OnDemand) Add($"packages/{id}.zip", TemplateLibraryService.ExportProjectZip(info));
        }
    }
}
