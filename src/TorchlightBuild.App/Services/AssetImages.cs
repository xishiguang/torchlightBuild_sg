using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TorchlightBuild.Core.Equipment;

namespace TorchlightBuild.App.Services;

/// <summary>
/// 从程序集资源加载英雄头像 / 特性图标（PNG，位于 Assets/Heroes 下），带缓存。
/// 找不到资源时返回 <c>null</c>，界面自行降级显示占位底色。
/// </summary>
public static class AssetImages
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>具体装备基底图标（文件名如 <c>Icon_Equip_Weapon_Claw_Norm_001_112.png</c>，保持源图 7:10 比例）。</summary>
    public static ImageSource? EquipmentBaseIcon(string? fileName) => Load("Equipment/Bases", fileName);

    /// <summary>传奇装备图标（文件名如 <c>Icon_Equip_Weapon_Claw_Epic_101_112.png</c>）。</summary>
    public static ImageSource? LegendaryEquipmentIcon(string? fileName) => Load("Equipment/Legendary", fileName);

    /// <summary>渴瘾肢体图标（文件名如 <c>UI_S13_Equipment_02.png</c>）。</summary>
    public static ImageSource? VoraxLimbIcon(string? fileName) => Load("Equipment/Vorax", fileName);

    /// <summary>装备实例图标：传奇优先、渴瘾次之，否则使用基底图标。</summary>
    public static ImageSource? EquipmentIcon(EquipmentInstance? instance)
    {
        if (instance is null)
        {
            return null;
        }

        if (instance.Legendary is { } legendary)
        {
            return LegendaryEquipmentIcon(legendary.IconFileName);
        }

        if (instance.VoraxLimb is { } limb)
        {
            return VoraxLimbIcon(limb.IconFileName);
        }

        return EquipmentBaseIcon(instance.Base.IconFileName);
    }

    /// <summary>英雄头像（文件名如 <c>anger.png</c>）。</summary>
    public static ImageSource? HeroPortrait(string? fileName) => Load("Heroes", fileName);

    /// <summary>特性图标（文件名如 <c>310001.png</c>）。</summary>
    public static ImageSource? TraitIcon(string? fileName) => Load("Heroes/Traits", fileName);

    /// <summary>特性图标的灰度版本（未点亮的天赋节点使用，带缓存）。</summary>
    public static ImageSource? TraitIconGray(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        string key = "Heroes/Traits/gray/" + fileName;
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }
        }

        ImageSource? result = TraitIcon(fileName) is BitmapSource bitmap ? ToGray(bitmap) : null;
        lock (Cache)
        {
            Cache[key] = result;
        }

        return result;
    }

    /// <summary>追忆图标（文件名如 <c>memory_origin.png</c>，位于 Assets/Memories 下）。</summary>
    public static ImageSource? MemoryIcon(string? fileName) => Load("Memories", fileName);

    /// <summary>天赋板头像（文件名如 <c>talent_god_of_might.png</c>，位于 Assets/Talents 下）。</summary>
    public static ImageSource? TalentAvatar(string? fileName) => Load("Talents", fileName);

    /// <summary>天赋树节点图标（文件名如 <c>jl_atk.png</c>，位于 Assets/Talents/Nodes 下；黑色字形 PNG）。</summary>
    public static ImageSource? TalentNodeIcon(string? fileName) => Load("Talents/Nodes", fileName);

    /// <summary>核心天赋图标（文件名如 <c>taotai.png</c>，位于 Assets/Talents/Core 下）。</summary>
    public static ImageSource? TalentCoreIcon(string? fileName) => Load("Talents/Core", fileName);

    /// <summary>核心天赋图标的灰度版本（未选中的核心天赋置灰显示，带缓存）。</summary>
    public static ImageSource? TalentCoreIconGray(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        string key = "Talents/Core/gray/" + fileName;
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }
        }

        ImageSource? result = TalentCoreIcon(fileName) is BitmapSource bitmap ? ToGray(bitmap) : null;
        lock (Cache)
        {
            Cache[key] = result;
        }

        return result;
    }

    /// <summary>技能图标（文件名如 <c>Icon_Skill_Leapslam_128.png</c>，位于 Assets/Skills 下；个别 CDN 缺失的图标返回 null）。</summary>
    public static ImageSource? SkillIcon(string? fileName) => Load("Skills", fileName);

    /// <summary>冥王神格图标（文件名如 <c>divinity_judgment.png</c>，位于 Assets/Divinities 下）。</summary>
    public static ImageSource? DivinityIcon(string? fileName) => Load("Divinities", fileName);

    /// <summary>神格石板图标（文件名如 <c>slate_hunting_O1.png</c> / <c>legendary_sparks_of_moth_fire.png</c>，位于 Assets/DivinitySlates 下）。</summary>
    public static ImageSource? DivinitySlateIcon(string? fileName) => Load("DivinitySlates", fileName);

    /// <summary>
    /// 神格石板图标的彩色内容：裁掉四周透明留白，只保留占满 L / T 等形状的彩色部分
    /// （供棋盘上按石板占用的格子整块铺满显示；找不到资源返回 <c>null</c>）。
    /// </summary>
    public static ImageSource? DivinitySlateIconContent(string? fileName)
        => LoadContent("DivinitySlates", fileName, DivinitySlateIcon(fileName));

    /// <summary>冥王神格图标的彩色内容（裁掉四周透明留白）。</summary>
    public static ImageSource? DivinityIconContent(string? fileName)
        => LoadContent("Divinities", fileName, DivinityIcon(fileName));

    /// <summary>
    /// 冥王审判图标的 3 个方块内容图（按图标内位置顺序：左上、右上、右下；图标默认缺左下）。
    /// 图标按透明空白带切成独立方块，便于分别贴到该石板实际占用的 3 个角落格上。
    /// </summary>
    public static IReadOnlyList<ImageSource> DivinityJudgmentTileIcons(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Array.Empty<ImageSource>();
        }

        lock (TileCache)
        {
            if (TileCache.TryGetValue(fileName, out IReadOnlyList<ImageSource>? cached))
            {
                return cached;
            }
        }

        IReadOnlyList<ImageSource> result = Array.Empty<ImageSource>();
        if (DecodeBgra(DivinityIcon(fileName)) is { } data
            && TryContentBounds(data.Pixels, data.Width, data.Height, out Int32Rect content))
        {
            result = SplitOpaqueTiles(data.Source, data.Pixels, data.Width, data.Height, content);
        }

        lock (TileCache)
        {
            TileCache[fileName] = result;
        }

        return result;
    }

    /// <summary>异度棱镜 / 逆像图标（文件名如 <c>ethereal-prism-phantasmagoria.png</c>，位于 Assets/Prisms 下）。</summary>
    public static ImageSource? PrismIcon(string? fileName) => Load("Prisms", fileName);

    /// <summary>契灵立绘 / 图标（文件名如 <c>UI_Pet_SSR_ChiSan2_01_116.png</c>，位于 Assets/Pactspirits 下；保持 116×192 比例）。</summary>
    public static ImageSource? PactSpiritIcon(string? fileName) => Load("Pactspirits", fileName);

    /// <summary>命运图标（文件名如 <c>UI_S9Pet_SFate_1_128.png</c>，位于 Assets/Destinies 下；保持 128×128 比例）。</summary>
    public static ImageSource? DestinyIcon(string? fileName) => Load("Destinies", fileName);

    /// <summary>契约盘节点图标（文件名如 <c>UI_Contract_Small6_Icon_64.png</c>，位于 Assets/ContractNodes 下；保持 64×64 比例）。</summary>
    public static ImageSource? ContractNodeIcon(string? fileName) => Load("ContractNodes", fileName);

    /// <summary>把图片包成圆形头像画刷；无图片时返回 <c>null</c>。</summary>
    public static ImageBrush? HeroPortraitBrush(string? fileName) => ToBrush(HeroPortrait(fileName));

    /// <summary>把特性图标包成画刷；无图片时返回 <c>null</c>。</summary>
    public static ImageBrush? TraitIconBrush(string? fileName) => ToBrush(TraitIcon(fileName));

    /// <summary>把技能图标包成画刷（均匀缩放并裁切填满）；无图片时返回 <c>null</c>。</summary>
    public static ImageBrush? SkillIconBrush(string? fileName) => ToBrush(SkillIcon(fileName));

    private const byte ContentAlphaThreshold = 16;

    private static readonly Dictionary<string, ImageSource?> ContentCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, IReadOnlyList<ImageSource>> TileCache = new(StringComparer.OrdinalIgnoreCase);

    private static ImageSource? LoadContent(string folder, string? fileName, ImageSource? source)
    {
        if (string.IsNullOrWhiteSpace(fileName) || source is null)
        {
            return null;
        }

        string key = folder + "/" + fileName;
        lock (ContentCache)
        {
            if (ContentCache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }
        }

        ImageSource? result = null;
        if (DecodeBgra(source) is { } data && TryContentBounds(data.Pixels, data.Width, data.Height, out Int32Rect bounds))
        {
            var cropped = new CroppedBitmap(data.Source, bounds);
            cropped.Freeze();
            result = cropped;
        }

        lock (ContentCache)
        {
            ContentCache[key] = result;
        }

        return result;
    }

    private static (BitmapSource Source, byte[] Pixels, int Width, int Height)? DecodeBgra(ImageSource? source)
    {
        if (source is not BitmapSource bitmap || bitmap.PixelWidth == 0 || bitmap.PixelHeight == 0)
        {
            return null;
        }

        BitmapSource bgra = bitmap.Format == PixelFormats.Bgra32
            ? bitmap
            : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        int width = bgra.PixelWidth;
        int height = bgra.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        bgra.CopyPixels(pixels, stride, 0);
        return (bgra, pixels, width, height);
    }

    /// <summary>扫描整张图非透明像素（alpha 超过阈值，忽略极淡边缘）的包围盒；全透明返回 false。</summary>
    private static bool TryContentBounds(byte[] pixels, int width, int height, out Int32Rect bounds)
        => TryRegionBounds(pixels, width, height, new Int32Rect(0, 0, width, height), out bounds);

    private static bool TryRegionBounds(byte[] pixels, int width, int height, Int32Rect region, out Int32Rect bounds)
    {
        int minX = region.X + region.Width;
        int minY = region.Y + region.Height;
        int maxX = -1;
        int maxY = -1;
        for (int y = region.Y; y < region.Y + region.Height; y++)
        {
            int row = y * width * 4;
            for (int x = region.X; x < region.X + region.Width; x++)
            {
                if (pixels[row + x * 4 + 3] > ContentAlphaThreshold)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
        {
            bounds = default;
            return false;
        }

        bounds = new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        return true;
    }

    /// <summary>按透明空白带把彩色内容切成方块并逐个裁紧，按行优先返回（左上 → 右上 → …）。</summary>
    private static IReadOnlyList<ImageSource> SplitOpaqueTiles(
        BitmapSource source, byte[] pixels, int width, int height, Int32Rect content)
    {
        var columnInk = new bool[content.Width];
        var rowInk = new bool[content.Height];
        for (int y = 0; y < content.Height; y++)
        {
            int rowStart = (content.Y + y) * width * 4;
            for (int x = 0; x < content.Width; x++)
            {
                if (pixels[rowStart + (content.X + x) * 4 + 3] > ContentAlphaThreshold)
                {
                    columnInk[x] = true;
                    rowInk[y] = true;
                }
            }
        }

        var tiles = new List<ImageSource>();
        foreach ((int rowStart, int rowEnd) in InkRuns(rowInk))
        {
            foreach ((int columnStart, int columnEnd) in InkRuns(columnInk))
            {
                var region = new Int32Rect(
                    content.X + columnStart,
                    content.Y + rowStart,
                    columnEnd - columnStart + 1,
                    rowEnd - rowStart + 1);
                if (TryRegionBounds(pixels, width, height, region, out Int32Rect cell))
                {
                    var tile = new CroppedBitmap(source, cell);
                    tile.Freeze();
                    tiles.Add(tile);
                }
            }
        }

        return tiles;
    }

    private static List<(int Start, int End)> InkRuns(bool[] ink)
    {
        var runs = new List<(int Start, int End)>();
        int start = -1;
        for (int i = 0; i < ink.Length; i++)
        {
            if (ink[i])
            {
                if (start < 0)
                {
                    start = i;
                }
            }
            else if (start >= 0)
            {
                runs.Add((start, i - 1));
                start = -1;
            }
        }

        if (start >= 0)
        {
            runs.Add((start, ink.Length - 1));
        }

        return runs;
    }

    private static ImageSource? ToGray(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int width = converted.PixelWidth;
        int height = converted.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte luminance = (byte)Math.Min(255, (int)(0.299 * pixels[i + 2] + 0.587 * pixels[i + 1] + 0.114 * pixels[i]) + 28);
            pixels[i] = luminance;
            pixels[i + 1] = luminance;
            pixels[i + 2] = luminance;
        }

        BitmapSource gray = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        gray.Freeze();
        return gray;
    }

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
