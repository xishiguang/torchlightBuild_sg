using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 一件异度棱镜 / 逆像物品的定义（来自 tlidb Item /31，不含材料）。
/// <para>
/// 异度棱镜与逆像各最多安装 1 个；安装在非核心天赋位置，覆盖该位置原本的效果。
/// 基础词缀固定不可校准；3 个随机词缀孔位通过校准获得。
/// </para>
/// </summary>
public sealed class PrismDefinition
{
    public PrismDefinition(
        string id,
        string name,
        string shortName,
        string slug,
        PrismItemKind kind,
        string icon,
        string iconUrl,
        string baseAffixId,
        string baseAffixKind,
        string baseEffectText,
        IReadOnlyList<string> baseEffectLines,
        IReadOnlyList<string> baseModifierIds,
        string description,
        string coreName,
        string coreSlug,
        string coreEffectText)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("棱镜 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"棱镜 {id} 缺少名称。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(shortName))
        {
            throw new ArgumentException($"棱镜 {id} 缺少简称。", nameof(shortName));
        }

        Id = id;
        Name = name;
        ShortName = shortName;
        Slug = slug ?? string.Empty;
        Kind = kind;
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        BaseAffixId = baseAffixId ?? string.Empty;
        BaseAffixKind = baseAffixKind ?? string.Empty;
        BaseEffectText = baseEffectText ?? string.Empty;
        BaseEffectLines = new ReadOnlyCollection<string>((baseEffectLines ?? Array.Empty<string>()).ToList());
        BaseModifierIds = new ReadOnlyCollection<string>((baseModifierIds ?? Array.Empty<string>()).ToList());
        Description = description ?? string.Empty;
        CoreName = coreName ?? string.Empty;
        CoreSlug = coreSlug ?? string.Empty;
        CoreEffectText = coreEffectText ?? string.Empty;
    }

    /// <summary>物品 id（如 <c>ethereal-prism-phantasmagoria</c>、<c>inverse-image</c>）。</summary>
    public string Id { get; }

    /// <summary>完整名称（如「异度棱镜：一荣俱荣」）。</summary>
    public string Name { get; }

    /// <summary>简称（如「一荣俱荣」「诡幻」「逆像」）。</summary>
    public string ShortName { get; }

    /// <summary>tlidb 页面 slug。</summary>
    public string Slug { get; }

    /// <summary>类别：基础棱镜 / 特殊棱镜 / 逆像。</summary>
    public PrismItemKind Kind { get; }

    /// <summary>类别显示名。</summary>
    public string KindName => Kind.DisplayName();

    /// <summary>是否为逆像（独立于异度棱镜，最多安装 1 个）。</summary>
    public bool IsInverse => Kind == PrismItemKind.Inverse;

    /// <summary>是否为特殊棱镜（诡幻或核心替换棱镜）。</summary>
    public bool IsSpecial => Kind == PrismItemKind.Special;

    /// <summary>程序包内图标文件名（Assets/Prisms 下）。</summary>
    public string Icon { get; }

    /// <summary>tlidb 原始图标地址。</summary>
    public string IconUrl { get; }

    /// <summary>基础词缀 id（无基础词缀为空串；逆像为 <c>inverse.mirror</c>）。</summary>
    public string BaseAffixId { get; }

    /// <summary>基础词缀种类：random-affix-bonus / core-replace / core-bonus / inverse。</summary>
    public string BaseAffixKind { get; }

    /// <summary>基础词缀效果文本（不含安装说明）。</summary>
    public string BaseEffectText { get; }

    /// <summary>基础词缀按行拆分。</summary>
    public IReadOnlyList<string> BaseEffectLines { get; }

    /// <summary>基础词缀在页面上的 modifierId（用于与基础词缀表对齐）。</summary>
    public IReadOnlyList<string> BaseModifierIds { get; }

    /// <summary>安装说明（含「异度棱镜与逆像各最多安装 1 个」等）。</summary>
    public string Description { get; }

    /// <summary>特殊核心名称（仅 22 个核心替换棱镜有值）。</summary>
    public string CoreName { get; }

    /// <summary>特殊核心页面 slug。</summary>
    public string CoreSlug { get; }

    /// <summary>特殊核心效果文本（来自核心页面）。</summary>
    public string CoreEffectText { get; }

    /// <summary>是否是核心替换特殊棱镜。</summary>
    public bool HasCoreReplacement => !string.IsNullOrWhiteSpace(CoreName);

    /// <summary>基础效果 + 核心效果 / 额外说明的完整展示文本。</summary>
    public string FullBaseEffectText
    {
        get
        {
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(BaseEffectText))
            {
                lines.Add(BaseEffectText);
            }

            if (!string.IsNullOrWhiteSpace(CoreName) && !string.IsNullOrWhiteSpace(CoreEffectText))
            {
                lines.Add($"[{CoreName}] {CoreEffectText}");
            }

            if (IsInverse && !string.IsNullOrWhiteSpace(Description) && Description.Contains("淬亮", StringComparison.Ordinal))
            {
                // 保留安装说明里的「随机 1-3 个词缀栏被淬亮」提示。
                foreach (string line in Description.Split('\n'))
                {
                    if (line.Contains("淬亮", StringComparison.Ordinal) && !lines.Contains(line))
                    {
                        lines.Add(line);
                    }
                }
            }

            return string.Join("\n", lines);
        }
    }

    public override string ToString() => Name;
}

/// <summary>棱镜校准 / 还原材料（页面的「Item /31」中除棱镜本体外的 6 件物品）。</summary>
public sealed class PrismMaterial
{
    public PrismMaterial(string id, string name, string slug, string iconUrl, string description)
    {
        Id = id;
        Name = name;
        Slug = slug ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        Description = description ?? string.Empty;
    }

    public string Id { get; }
    public string Name { get; }
    public string Slug { get; }
    public string IconUrl { get; }
    public string Description { get; }
    public override string ToString() => Name;
}

/// <summary>特殊核心效果与 3 种「异化核心」变体。</summary>
public sealed class PrismCoreEffect
{
    public PrismCoreEffect(
        string name,
        string slug,
        string effectText,
        string replaceText,
        IReadOnlyList<PrismCoreAlteredVariant> alteredVariants,
        string source)
    {
        Name = name;
        Slug = slug ?? string.Empty;
        EffectText = effectText ?? string.Empty;
        ReplaceText = replaceText ?? string.Empty;
        AlteredVariants = new ReadOnlyCollection<PrismCoreAlteredVariant>((alteredVariants ?? Array.Empty<PrismCoreAlteredVariant>()).ToList());
        Source = source ?? string.Empty;
    }

    public string Name { get; }
    public string Slug { get; }
    public string EffectText { get; }
    public string ReplaceText { get; }
    public IReadOnlyList<PrismCoreAlteredVariant> AlteredVariants { get; }
    public string Source { get; }
    public override string ToString() => Name;
}

/// <summary>一个「异化核心天赋」变体：不再替换原核心，而是附加核心效果并承受负面效果。</summary>
public sealed record PrismCoreAlteredVariant(string PenaltyText, string EffectText, string Text);

/// <summary>规则说明条目（来自帮助手册 / 页面）。</summary>
public sealed record PrismRule(string Id, string Text);
