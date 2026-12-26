using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TorchlightBuild.App.Services;

/// <summary>
/// 从程序集资源加载英雄头像 / 特性图标（PNG，位于 Assets/Heroes 下），带缓存。
/// 找不到资源时返回 <c>null</c>，界面自行降级显示占位底色。
/// </summary>
public static class AssetImages
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>英雄头像（文件名如 <c>anger.png</c>）。</summary>
    public static ImageSource? HeroPortrait(string? fileName) => Load("Heroes", fileName);

    /// <summary>特性图标（文件名如 <c>310001.png</c>）。</summary>
    public static ImageSource? TraitIcon(string? fileName) => Load("Heroes/Traits", fileName);

    /// <summary>追忆图标（文件名如 <c>memory_origin.png</c>，位于 Assets/Memories 下）。</summary>
    public static ImageSource? MemoryIcon(string? fileName) => Load("Memories", fileName);

    /// <summary>把图片包成圆形头像画刷；无图片时返回 <c>null</c>。</summary>
    public static ImageBrush? HeroPortraitBrush(string? fileName) => ToBrush(HeroPortrait(fileName));

    /// <summary>把特性图标包成画刷；无图片时返回 <c>null</c>。</summary>
    public static ImageBrush? TraitIconBrush(string? fileName) => ToBrush(TraitIcon(fileName));

    private static ImageBrush? ToBrush(ImageSource? source)
    {
        if (source is null)
        {
            return null;
        }

        var brush = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    private static ImageSource? Load(string folder, string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        string key = folder + "/" + fileName;
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }
        }

        ImageSource? result = null;
        try
        {
            var uri = new Uri(
                $"pack://application:,,,/TorchlightBuild.App;component/Assets/{folder}/{fileName}",
                UriKind.Absolute);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            result = bitmap;
        }
        catch (Exception)
        {
            result = null;
        }

        lock (Cache)
        {
            Cache[key] = result;
        }

        return result;
    }
}
