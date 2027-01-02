using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 异度棱镜数据库：读取内嵌资源 <c>Data/ethereal_prism.json</c>
/// （由 <c>tools/fetch_tlidb_ethereal_prism.py</c> 从 tlidb 异度棱镜页、范围形状页、
/// 校准帮助手册与 22 个特殊核心页抓取生成）。
/// </summary>
public sealed class PrismDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.ethereal_prism.json";

    private static readonly Lazy<PrismDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, PrismDefinition> _prismsById;
    private readonly Dictionary<string, PrismRangeShape> _shapesById;
    private readonly Dictionary<string, PrismAffixDefinition> _affixesById;
    private readonly Dictionary<string, PrismAffixDefinition> _phantasmByNormalId;

    private PrismDatabase(
        IReadOnlyList<PrismDefinition> prisms,
        IReadOnlyList<PrismMaterial> materials,
        IReadOnlyList<PrismRangeShape> shapes,
        IReadOnlyList<PrismAffixDefinition> baseAffixes,
        IReadOnlyList<PrismAffixDefinition> rangeAffixes,
        IReadOnlyList<PrismAffixDefinition> rareAffixes,
        IReadOnlyList<PrismAffixDefinition> legendaryAffixes,
        IReadOnlyList<PrismAffixDefinition> alteredCoreAffixes,
        IReadOnlyList<PrismCoreEffect> coreEffects,
        IReadOnlyList<PrismRule> rules,
        int maxEtherealPrism,
        int maxInverseImage,
        int defaultAffixSlotCount,
        string source,
        string fetchedAt,
        string note)
    {
        Prisms = prisms;
        Materials = materials;
        Shapes = shapes;
        BaseAffixes = baseAffixes;
        RangeAffixes = rangeAffixes;
        RareAffixes = rareAffixes;
        LegendaryAffixes = legendaryAffixes;
        AlteredCoreAffixes = alteredCoreAffixes;
        CoreEffects = coreEffects;
        Rules = rules;
        MaxEtherealPrisms = maxEtherealPrism;
        MaxInverseImages = maxInverseImage;
        DefaultAffixSlotCount = defaultAffixSlotCount;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _prismsById = new Dictionary<string, PrismDefinition>(StringComparer.Ordinal);
        foreach (PrismDefinition prism in prisms)
        {
            if (!_prismsById.TryAdd(prism.Id, prism))
            {
                throw new ArgumentException($"棱镜 id 重复：{prism.Id}", nameof(prisms));
            }
        }

        _shapesById = new Dictionary<string, PrismRangeShape>(StringComparer.Ordinal);
        foreach (PrismRangeShape shape in shapes)
        {
            if (!_shapesById.TryAdd(shape.Id, shape))
            {
                throw new ArgumentException($"范围形状 id 重复：{shape.Id}", nameof(shapes));
            }
        }

        if (!_shapesById.ContainsKey("1x1"))
        {
            throw new InvalidDataException("异度棱镜数据缺少默认 1x1 范围形状。");
        }

        _affixesById = new Dictionary<string, PrismAffixDefinition>(StringComparer.Ordinal);
        foreach (PrismAffixDefinition affix in baseAffixes
                     .Concat(rangeAffixes)
                     .Concat(rareAffixes)
                     .Concat(legendaryAffixes)
                     .Concat(alteredCoreAffixes))
        {
            if (!_affixesById.TryAdd(affix.Id, affix))
            {
                throw new ArgumentException($"棱镜词缀 id 重复：{affix.Id}");
            }
        }

        EtherealPrisms = prisms.Where(p => !p.IsInverse).ToList();
        InverseImage = prisms.FirstOrDefault(p => p.IsInverse)
            ?? throw new InvalidDataException("异度棱镜数据缺少逆像定义。");
        DefaultShape = shapes.FirstOrDefault(s => s.IsDefault) ?? _shapesById["1x1"];

        // 诡幻版词缀（modifierId 前缀 122，数值为诡幻专用高值版）按「数字掩码文本」与普通版配对：
        // 校准池只暴露普通版（id 非 122 开头），诡幻棱镜的效果按配对表解析为诡幻版；
        // 切换棱镜类型时实例保留同一普通版词缀，由 EffectiveAffix 决定当前棱镜下的生效数值。
        var phantomByKey = new Dictionary<string, PrismAffixDefinition>(StringComparer.Ordinal);
        foreach (PrismAffixDefinition affix in rareAffixes.Concat(legendaryAffixes))
        {
            if (IsPhantasmAffix(affix))
            {
                phantomByKey.TryAdd(PhantasmPairKey(affix), affix);
            }
        }

        _phantasmByNormalId = new Dictionary<string, PrismAffixDefinition>(StringComparer.Ordinal);
        foreach (PrismAffixDefinition affix in rareAffixes.Concat(legendaryAffixes))
        {
            if (!IsPhantasmAffix(affix) && phantomByKey.TryGetValue(PhantasmPairKey(affix), out PrismAffixDefinition? phantom))
            {
                _phantasmByNormalId[affix.Id] = phantom;
            }
        }
    }

    /// <summary>默认数据库（程序集内嵌资源，只加载一次）。</summary>
    public static PrismDatabase Default => LazyDefault.Value;

    /// <summary>全部棱镜与逆像（24 件：23 件异度棱镜 + 1 件逆像；朦胧已从可选棱镜中删除）。</summary>
    public IReadOnlyList<PrismDefinition> Prisms { get; }

    /// <summary>全部异度棱镜（不含逆像，23 件：诡幻 + 22 件核心替换）。</summary>
    public IReadOnlyList<PrismDefinition> EtherealPrisms { get; }

    /// <summary>逆像（1 件）。</summary>
    public PrismDefinition InverseImage { get; }

    /// <summary>6 件校准 / 还原材料。</summary>
    public IReadOnlyList<PrismMaterial> Materials { get; }

    /// <summary>范围形状（含默认 1x1，共 8 种）。</summary>
    public IReadOnlyList<PrismRangeShape> Shapes { get; }

    /// <summary>未校准时使用的默认 1x1 范围。</summary>
    public PrismRangeShape DefaultShape { get; }

    /// <summary>基础词缀 33 条（含 10 条核心附加、22 条核心替换、1 条随机词缀加成）。</summary>
    public IReadOnlyList<PrismAffixDefinition> BaseAffixes { get; }

    /// <summary>范围词缀 7 条（去重后）。</summary>
    public IReadOnlyList<PrismAffixDefinition> RangeAffixes { get; }

    /// <summary>稀有附加效果词缀 132 条（去重后）。</summary>
    public IReadOnlyList<PrismAffixDefinition> RareAffixes { get; }

    /// <summary>传奇机制词缀 42 条（去重后）。</summary>
    public IReadOnlyList<PrismAffixDefinition> LegendaryAffixes { get; }

    /// <summary>异化核心天赋词缀 66 条（22 核心 × 3 负面效果）。</summary>
    public IReadOnlyList<PrismAffixDefinition> AlteredCoreAffixes { get; }

    /// <summary>22 个特殊核心效果与异化变体。</summary>
    public IReadOnlyList<PrismCoreEffect> CoreEffects { get; }

    /// <summary>规则说明（来自帮助手册与页面）。</summary>
    public IReadOnlyList<PrismRule> Rules { get; }

    /// <summary>每名角色最多安装的异度棱镜数量（1）。</summary>
    public int MaxEtherealPrisms { get; }

    /// <summary>每名角色最多安装的逆像数量（1）。</summary>
    public int MaxInverseImages { get; }

    /// <summary>每个棱镜的随机词缀孔位数（3）。</summary>
    public int DefaultAffixSlotCount { get; }

    public string Source { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    public int PrismCount => Prisms.Count;

    public int ShapeCount => Shapes.Count;

    /// <summary>帮助手册与页面说明拼接文本。</summary>
    public string RulesText => string.Join("\n", Rules.Select(r => r.Text));

    /// <summary>按 id 查找棱镜 / 逆像。</summary>
    public PrismDefinition? FindPrism(string? id)
        => !string.IsNullOrEmpty(id) && _prismsById.TryGetValue(id, out PrismDefinition? prism) ? prism : null;

    /// <summary>按 id 查找范围形状。</summary>
    public PrismRangeShape? FindShape(string? id)
        => !string.IsNullOrEmpty(id) && _shapesById.TryGetValue(id, out PrismRangeShape? shape) ? shape : null;

    /// <summary>按 id 查找任意词缀（含基础 / 异化核心）。</summary>
    public PrismAffixDefinition? FindAffix(string? id)
        => !string.IsNullOrEmpty(id) && _affixesById.TryGetValue(id, out PrismAffixDefinition? affix) ? affix : null;

    /// <summary>按孔位取校准词缀池（原始数据，含普通版与诡幻高值版）。</summary>
    public IReadOnlyList<PrismAffixDefinition> AffixPool(PrismAffixSlot slot) => slot switch
    {
        PrismAffixSlot.Range => RangeAffixes,
        PrismAffixSlot.Rare => RareAffixes,
        PrismAffixSlot.Legendary => LegendaryAffixes,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "未知的异度棱镜词缀孔位。"),
    };

    /// <summary>
    /// 校准可选词缀池（符合条件）：只含普通版词缀（排除诡幻专用 122 高值重复版）。
    /// 范围 7 条 / 稀有 66 条 / 传奇 26 条；诡幻棱镜的 +75% 效果由 <see cref="EffectiveAffix"/> 解析为诡幻版数值。
    /// </summary>
    public IReadOnlyList<PrismAffixDefinition> CalibrationPool(PrismAffixSlot slot)
        => AffixPool(slot).Where(a => !IsPhantasmAffix(a)).ToList();

    /// <summary>该棱镜基础词缀是否为「+75% 该棱镜上的随机词缀的效果」（诡幻）。</summary>
    public static bool HasRandomAffixBonus(PrismDefinition? prism)
        => prism is not null && string.Equals(prism.BaseAffixKind, "random-affix-bonus", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 指定词汇在当前棱镜下的生效版本：诡幻（基础词缀 +75% 随机词缀效果）返回配对的诡幻高值版，
    /// 无配对或非诡幻时返回原词缀；<paramref name="affix"/> 为 <c>null</c> 返回 <c>null</c>。
    /// </summary>
    public PrismAffixDefinition? EffectiveAffix(PrismDefinition? prism, PrismAffixDefinition? affix)
    {
        if (affix is null)
        {
            return null;
        }

        if (HasRandomAffixBonus(prism) && !IsPhantasmAffix(affix)
            && _phantasmByNormalId.TryGetValue(affix.Id, out PrismAffixDefinition? phantom))
        {
            return phantom;
        }

        return affix;
    }

    private static bool IsPhantasmAffix(PrismAffixDefinition affix)
        => affix.Id.StartsWith("122", StringComparison.Ordinal);

    private static string PhantasmPairKey(PrismAffixDefinition affix)
        => affix.Kind + "|" + Regex.Replace(affix.Text, @"[+\-−]?\d+(?:\.\d+)?", "N");

    /// <summary>从 JSON 文本构造数据库（便于测试）。</summary>
    public static PrismDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Prisms is null || payload.Prisms.Count == 0)
        {
            throw new InvalidDataException("异度棱镜数据格式不正确：缺少 prisms 数组。");
        }

        var shapes = new List<PrismRangeShape>();
        if (payload.Shapes is not null)
        {
            foreach (ShapeDto dto in payload.Shapes)
            {
                if (string.IsNullOrWhiteSpace(dto.Id))
                {
                    throw new InvalidDataException("异度棱镜范围形状缺少 id。");
                }

                shapes.Add(new PrismRangeShape(
                    dto.Id,
                    dto.Name ?? dto.Id,
                    dto.ShortName ?? dto.Name ?? dto.Id,
                    dto.Width,
                    dto.Height,
                    dto.AnchorRow,
                    dto.AnchorColumn,
                    dto.Text ?? string.Empty,
                    dto.Rule ?? string.Empty,
                    dto.Source ?? string.Empty,
                    dto.IsDefault));
            }
        }

        if (shapes.All(s => s.Id != "1x1"))
        {
            shapes.Insert(0, PrismRangeShape.Default);
        }

        var shapeById = shapes.ToDictionary(s => s.Id, StringComparer.Ordinal);

        var prisms = new List<PrismDefinition>();
        foreach (PrismDto dto in payload.Prisms)
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException("异度棱镜数据格式不正确：棱镜缺少 id 或名称。");
            }

            PrismItemKind kind = ParsePrismKind(dto.Kind, dto.IsInverse);
            prisms.Add(new PrismDefinition(
                dto.Id,
                dto.Name,
                dto.ShortName ?? dto.Name,
                dto.Slug ?? string.Empty,
                kind,
                dto.Icon ?? string.Empty,
                dto.IconUrl ?? string.Empty,
                dto.BaseAffixId ?? string.Empty,
                dto.BaseAffixKind ?? string.Empty,
                dto.BaseEffectText ?? string.Empty,
                dto.BaseEffectLines ?? new List<string>(),
                dto.BaseModifierIds ?? new List<string>(),
                dto.Description ?? string.Empty,
                dto.CoreName ?? string.Empty,
                dto.CoreSlug ?? string.Empty,
                dto.CoreEffectText ?? string.Empty));
        }

        var materials = new List<PrismMaterial>();
        if (payload.Materials is not null)
        {
            foreach (MaterialDto dto in payload.Materials)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Name))
                {
                    continue;
                }

                materials.Add(new PrismMaterial(
                    dto.Id, dto.Name, dto.Slug ?? string.Empty, dto.IconUrl ?? string.Empty, dto.Description ?? string.Empty));
            }
        }

        var baseAffixes = new List<PrismAffixDefinition>();
        if (payload.BaseAffixes is not null)
        {
            foreach (BaseAffixDto dto in payload.BaseAffixes)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Text))
                {
                    throw new InvalidDataException("异度棱镜基础词缀缺少 id 或文本。");
                }

                baseAffixes.Add(new PrismAffixDefinition(
                    dto.Id,
                    PrismAffixKind.Base,
                    dto.Text,
                    dto.Lines,
                    dto.ModifierIds,
                    weight: 1,
                    coreName: dto.CoreName,
                    coreEffectText: dto.CoreEffectText,
                    baseKind: dto.Kind));
            }
        }

        var rangeAffixes = new List<PrismAffixDefinition>();
        if (payload.RangeAffixes is not null)
        {
            foreach (RangeAffixDto dto in payload.RangeAffixes)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Text) || string.IsNullOrWhiteSpace(dto.ShapeId))
                {
                    throw new InvalidDataException("异度棱镜范围词缀缺少 id / 文本 / shapeId。");
                }

                if (!shapeById.TryGetValue(dto.ShapeId, out PrismRangeShape? shape))
                {
                    throw new InvalidDataException($"异度棱镜范围词缀 {dto.Id} 引用了不存在的形状：{dto.ShapeId}");
                }

                rangeAffixes.Add(new PrismAffixDefinition(
                    dto.Id,
                    PrismAffixKind.Range,
                    dto.Text,
                    dto.Lines,
                    dto.ModifierIds,
                    dto.Weight > 0 ? dto.Weight : 1,
                    shape: shape));
            }
        }

        var rareAffixes = new List<PrismAffixDefinition>();
        if (payload.RareAffixes is not null)
        {
            foreach (RareAffixDto dto in payload.RareAffixes)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Text))
                {
                    throw new InvalidDataException("异度棱镜稀有词缀缺少 id 或文本。");
                }

                TalentNodeKind target = TalentTreeRules.ParseKind(dto.TargetKind);
                rareAffixes.Add(new PrismAffixDefinition(
                    dto.Id,
                    PrismAffixKind.Rare,
                    dto.Text,
                    dto.Lines,
                    dto.ModifierIds,
                    dto.Weight > 0 ? dto.Weight : 1,
                    targetKind: target,
                    effectText: dto.EffectText));
            }
        }

        var legendaryAffixes = new List<PrismAffixDefinition>();
        if (payload.LegendaryAffixes is not null)
        {
            foreach (LegendaryAffixDto dto in payload.LegendaryAffixes)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Text))
                {
                    throw new InvalidDataException("异度棱镜传奇词缀缺少 id 或文本。");
                }

                var extraBonuses = new List<PrismExtraPointBonus>();
                if (dto.ExtraPoints is not null)
                {
                    foreach (ExtraPointDto bonus in dto.ExtraPoints)
                    {
                        extraBonuses.Add(new PrismExtraPointBonus(TalentTreeRules.ParseKind(bonus.Kind), bonus.Points));
                    }
                }

                var ignoreKinds = new List<TalentNodeKind>();
                if (dto.IgnorePrerequisiteKinds is not null)
                {
                    foreach (string? kind in dto.IgnorePrerequisiteKinds)
                    {
                        if (!string.IsNullOrWhiteSpace(kind))
                        {
                            ignoreKinds.Add(TalentTreeRules.ParseKind(kind));
                        }
                    }
                }

                legendaryAffixes.Add(new PrismAffixDefinition(
                    dto.Id,
                    PrismAffixKind.Legendary,
                    dto.Text,
                    dto.Lines,
                    dto.ModifierIds,
                    dto.Weight > 0 ? dto.Weight : 1,
                    targetKind: null,
                    effectText: dto.EffectText,
                    extraPointBonuses: extraBonuses,
                    ignorePrerequisiteKinds: ignoreKinds,
                    requiresTwoLegendaryInRange: dto.RequiresTwoLegendaryInRange));
            }
        }

        var alteredAffixes = new List<PrismAffixDefinition>();
        if (payload.AlteredCoreAffixes is not null)
        {
            foreach (AlteredAffixDto dto in payload.AlteredCoreAffixes)
            {
                if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.Text))
                {
                    throw new InvalidDataException("异度棱镜异化核心词缀缺少 id 或文本。");
                }

                alteredAffixes.Add(new PrismAffixDefinition(
                    dto.Id,
                    PrismAffixKind.AlteredCore,
                    dto.Text,
                    dto.Lines,
                    dto.ModifierIds,
                    weight: 1,
                    effectText: dto.EffectText,
                    penaltyText: dto.PenaltyText,
                    coreName: dto.CoreName));
            }
        }

        var coreEffects = new List<PrismCoreEffect>();
        if (payload.CoreEffects is not null)
        {
            foreach (CoreEffectDto dto in payload.CoreEffects)
            {
                if (string.IsNullOrWhiteSpace(dto.Name))
                {
                    continue;
                }

                var variants = new List<PrismCoreAlteredVariant>();
                if (dto.AlteredVariants is not null)
                {
                    foreach (AlteredVariantDto variant in dto.AlteredVariants)
                    {
                        variants.Add(new PrismCoreAlteredVariant(
                            variant.PenaltyText ?? string.Empty,
                            variant.EffectText ?? string.Empty,
                            variant.Text ?? string.Empty));
                    }
                }

                coreEffects.Add(new PrismCoreEffect(
                    dto.Name,
                    dto.Slug ?? string.Empty,
                    dto.EffectText ?? string.Empty,
                    dto.ReplaceText ?? string.Empty,
                    variants,
                    dto.Source ?? string.Empty));
            }
        }

        var rules = new List<PrismRule>();
        if (payload.Rules is not null)
        {
            foreach (RuleDto dto in payload.Rules)
            {
                if (!string.IsNullOrWhiteSpace(dto.Text))
                {
                    rules.Add(new PrismRule(dto.Id ?? string.Empty, dto.Text));
                }
            }
        }

        return new PrismDatabase(
            prisms,
            materials,
            shapes,
            baseAffixes,
            rangeAffixes,
            rareAffixes,
            legendaryAffixes,
            alteredAffixes,
            coreEffects,
            rules,
            payload.MaxEtherealPrism > 0 ? payload.MaxEtherealPrism : 1,
            payload.MaxInverseImage > 0 ? payload.MaxInverseImage : 1,
            payload.DefaultAffixSlotCount > 0 ? payload.DefaultAffixSlotCount : 3,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    private static PrismItemKind ParsePrismKind(string? kind, bool isInverse)
    {
        if (isInverse || string.Equals(kind, "inverse", StringComparison.OrdinalIgnoreCase))
        {
            return PrismItemKind.Inverse;
        }

        return string.Equals(kind, "special", StringComparison.OrdinalIgnoreCase)
            ? PrismItemKind.Special
            : PrismItemKind.Normal;
    }

    private static string ReadResource(Assembly assembly, string resourceName)
    {
        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"找不到内嵌资源：{resourceName}");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static PrismDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(PrismDatabase).Assembly;
        return FromJson(ReadResource(assembly, EmbeddedResourceName));
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public string? Note { get; set; }
        public int MaxEtherealPrism { get; set; }
        public int MaxInverseImage { get; set; }
        public int DefaultAffixSlotCount { get; set; }
        public List<ShapeDto>? Shapes { get; set; }
        public List<PrismDto>? Prisms { get; set; }
        public List<MaterialDto>? Materials { get; set; }
        public List<BaseAffixDto>? BaseAffixes { get; set; }
        public List<RangeAffixDto>? RangeAffixes { get; set; }
        public List<RareAffixDto>? RareAffixes { get; set; }
        public List<LegendaryAffixDto>? LegendaryAffixes { get; set; }
        public List<AlteredAffixDto>? AlteredCoreAffixes { get; set; }
        public List<CoreEffectDto>? CoreEffects { get; set; }
        public List<RuleDto>? Rules { get; set; }
    }

    private sealed class ShapeDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int AnchorRow { get; set; }
        public int AnchorColumn { get; set; }
        public string? Text { get; set; }
        public string? Rule { get; set; }
        public string? Source { get; set; }
        public bool IsDefault { get; set; }
    }

    private sealed class PrismDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? ShortName { get; set; }
        public string? Slug { get; set; }
        public string? Kind { get; set; }
        public bool IsInverse { get; set; }
        public string? Icon { get; set; }
        public string? IconUrl { get; set; }
        public string? BaseAffixId { get; set; }
        public string? BaseAffixKind { get; set; }
        public string? BaseEffectText { get; set; }
        public List<string>? BaseEffectLines { get; set; }
        public List<string>? BaseModifierIds { get; set; }
        public string? Description { get; set; }
        public string? CoreName { get; set; }
        public string? CoreSlug { get; set; }
        public string? CoreEffectText { get; set; }
    }

    private sealed class MaterialDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? IconUrl { get; set; }
        public string? Description { get; set; }
    }

    private sealed class BaseAffixDto
    {
        public string? Id { get; set; }
        public string? Text { get; set; }
        public List<string>? Lines { get; set; }
        public string? Kind { get; set; }
        public List<string>? ModifierIds { get; set; }
        public string? CoreName { get; set; }
        public string? CoreSlug { get; set; }
        public string? CoreEffectText { get; set; }
    }

    private sealed class RangeAffixDto
    {
        public string? Id { get; set; }
        public string? Text { get; set; }
        public List<string>? Lines { get; set; }
        public int Weight { get; set; }
        public List<string>? ModifierIds { get; set; }
        public string? ShapeId { get; set; }
    }

    private sealed class RareAffixDto
    {
        public string? Id { get; set; }
        public string? TargetKind { get; set; }
        public string? EffectText { get; set; }
        public string? Text { get; set; }
        public List<string>? Lines { get; set; }
        public int Weight { get; set; }
        public List<string>? ModifierIds { get; set; }
    }

    private sealed class LegendaryAffixDto
    {
        public string? Id { get; set; }
        public string? Text { get; set; }
        public List<string>? Lines { get; set; }
        public string? EffectText { get; set; }
        public List<ExtraPointDto>? ExtraPoints { get; set; }
        public List<string>? IgnorePrerequisiteKinds { get; set; }
        public bool RequiresTwoLegendaryInRange { get; set; }
        public int Weight { get; set; }
        public List<string>? ModifierIds { get; set; }
    }

    private sealed class ExtraPointDto
    {
        public string? Kind { get; set; }
        public int Points { get; set; }
    }

    private sealed class AlteredAffixDto
    {
        public string? Id { get; set; }
        public string? CoreName { get; set; }
        public string? PenaltyText { get; set; }
        public string? EffectText { get; set; }
        public string? Text { get; set; }
        public List<string>? Lines { get; set; }
        public List<string>? ModifierIds { get; set; }
    }

    private sealed class CoreEffectDto
    {
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? EffectText { get; set; }
        public string? ReplaceText { get; set; }
        public string? Source { get; set; }
        public List<AlteredVariantDto>? AlteredVariants { get; set; }
    }

    private sealed class AlteredVariantDto
    {
        public string? PenaltyText { get; set; }
        public string? EffectText { get; set; }
        public string? Text { get; set; }
    }

    private sealed class RuleDto
    {
        public string? Id { get; set; }
        public string? Text { get; set; }
    }
}
