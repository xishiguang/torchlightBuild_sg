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
