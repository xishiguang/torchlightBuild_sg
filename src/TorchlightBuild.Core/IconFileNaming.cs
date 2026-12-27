namespace TorchlightBuild.Core;

/// <summary>从编年史图标 URL 推导本地 PNG 文件名（取最后一段，扩展名改为 .png）。</summary>
public static class IconFileNaming
{
    public static string ToPngFileName(string? iconUrl)
    {
        if (string.IsNullOrWhiteSpace(iconUrl))
        {
            return string.Empty;
        }

        string file = iconUrl;
        int query = file.IndexOfAny(new[] { '?', '#' });
        if (query >= 0)
        {
            file = file[..query];
        }

        int slash = file.LastIndexOf('/');
        if (slash >= 0)
        {
            file = file[(slash + 1)..];
        }

        int dot = file.LastIndexOf('.');
        if (dot >= 0)
        {
            file = file[..dot];
        }

        return file.Length == 0 ? string.Empty : file + ".png";
    }
}
