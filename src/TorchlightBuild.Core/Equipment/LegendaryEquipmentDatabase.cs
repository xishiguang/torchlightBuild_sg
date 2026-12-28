using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 传奇装备库数据库：读取内嵌资源 <c>Data/legendary_equipment.json</c>
/// （由 <c>tools/fetch_tlidb_legendary_equipment.py</c> 从 tlidb 38 个装备类型详情页的「传奇装备」「传奇装备已侵蚀」页签
/// 及含占位文本的 24 件传奇装备详情页的候选词缀池抓取生成）。
/// 只读；提供 338 件传奇装备（35 个装备类型，灵杖 / 武杖 / 火炮没有传奇装备）、1437 条固定传奇词缀
/// （每条含普通档 T1 与侵蚀档 T0，共 2874 个 modifierId）、47 行占位文本与全部占位文本的候选词缀池
/// （233 条候选传奇词缀，每条含 T1 / T0 两档，共 466 个 modifierId），按装备 id / 名称 / slug / 类型 / 大类 / 词缀 id / modifierId 查询。
/// 固定词缀与候选词缀都登记到词缀查询表（<see cref="FindAffix"/> / <see cref="FindAffixByModifierId"/>）。
/// </summary>
public sealed class LegendaryEquipmentDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.legendary_equipment.json";

    private static readonly Lazy<LegendaryEquipmentDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, LegendaryEquipmentDefinition> _byId;
    private readonly Dictionary<string, LegendaryAffixDefinition> _affixById;
    private readonly Dictionary<string, LegendaryAffixDefinition> _affixByModifierId;

    // 固定词缀 / 候选词缀分开存放；候选词缀同样登记到 _affixById / _affixByModifierId 供词缀库与查询使用。

    private LegendaryEquipmentDatabase(
        IReadOnlyList<LegendaryEquipmentDefinition> items,
        string source,
        string fetchedAt,
        string note)
    {
        Items = items;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _byId = new Dictionary<string, LegendaryEquipmentDefinition>(StringComparer.Ordinal);
        _affixById = new Dictionary<string, LegendaryAffixDefinition>(StringComparer.Ordinal);
        _affixByModifierId = new Dictionary<string, LegendaryAffixDefinition>(StringComparer.Ordinal);
        var allAffixes = new List<LegendaryAffixDefinition>();
        var allChoiceAffixes = new List<LegendaryAffixDefinition>();

        foreach (LegendaryEquipmentDefinition item in items)
        {
            if (!_byId.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"传奇装备 id 重复：{item.Id}", nameof(items));
            }

            foreach (LegendaryAffixDefinition affix in item.Affixes)
            {
                RegisterAffix(affix, "传奇装备词缀", items);
                allAffixes.Add(affix);
            }

            foreach (LegendaryAffixDefinition choice in item.ChoiceAffixes)
            {
                RegisterAffix(choice, "传奇装备候选词缀", items);
                allChoiceAffixes.Add(choice);
            }
        }

        AllAffixes = allAffixes;
        AllChoiceAffixes = allChoiceAffixes;
    }

    private void RegisterAffix(LegendaryAffixDefinition affix, string label, IReadOnlyList<LegendaryEquipmentDefinition> items)
    {
        if (!_affixById.TryAdd(affix.Id, affix))
        {
            throw new ArgumentException($"{label} id 重复：{affix.Id}", nameof(items));
        }

        foreach (LegendaryAffixTier tier in affix.Tiers)
        {
            if (!_affixByModifierId.TryAdd(tier.ModifierId, affix))
            {
                throw new ArgumentException($"{label} modifierId 重复：{tier.ModifierId}（{affix.Id}）", nameof(items));
            }
        }
    }

    /// <summary>默认数据库（加载程序集内嵌的 legendary_equipment.json，只加载一次）。</summary>
    public static LegendaryEquipmentDatabase Default => LazyDefault.Value;

    /// <summary>全部传奇装备（顺序：38 个装备类型顺序 → 页面内卡片顺序，共 338 件）。</summary>
    public IReadOnlyList<LegendaryEquipmentDefinition> Items { get; }

    /// <summary>全部固定传奇词缀（按装备顺序拼接，装备内保持页面顺序，共 1437 条）。</summary>
    public IReadOnlyList<LegendaryAffixDefinition> AllAffixes { get; }

    /// <summary>
    /// 全部候选传奇词缀（占位文本行的可选池，按装备顺序拼接，装备内按 <see cref="LegendaryEquipmentDefinition.ChoiceAffixes"/> 去重顺序，共 233 条）；
    /// 与固定词缀 <see cref="AllAffixes"/> 互不重叠，均登记在词缀查询表中。
    /// </summary>
    public IReadOnlyList<LegendaryAffixDefinition> AllChoiceAffixes { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>传奇装备数量（338）。</summary>
    public int Count => Items.Count;

    /// <summary>有传奇装备的装备类型数量（35；灵杖 / 武杖 / 火炮 没有传奇装备）。</summary>
    public int TypeCount => Items.Select(i => i.TypeId).Distinct(StringComparer.Ordinal).Count();

    /// <summary>固定传奇词缀条数（1437；每条含 T1 普通与 T0 侵蚀两档）。</summary>
    public int AffixCount => AllAffixes.Count;

    /// <summary>候选传奇词缀条数（233；占位文本行的可选池，去重后每条含 T1 普通与 T0 侵蚀两档）。</summary>
    public int ChoiceAffixCount => AllChoiceAffixes.Count;

    /// <summary>占位文本行数（47；如「&lt;随机一条属性词缀&gt;」，每行都带候选词缀池 <see cref="LegendaryEquipmentEntry.ChoiceOptions"/>）。</summary>
    public int PlaceholderCount => Items.Sum(i => i.PlaceholderCount);

    /// <summary>按装备 id 查找（如 <c>imploration-dagger</c>、<c>unholy-prayer-2</c>）；找不到返回 <c>null</c>。</summary>
    public LegendaryEquipmentDefinition? Find(string? id)
        => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out LegendaryEquipmentDefinition? item) ? item : null;

    /// <summary>按中文名查找第一个匹配的传奇装备（同名多张卡片如「污秽祝祷」只返回第一张，优先用 <see cref="Find"/> 按 id 查）。</summary>
    public LegendaryEquipmentDefinition? FindByName(string? name)
        => string.IsNullOrWhiteSpace(name)
            ? null
            : Items.FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.Ordinal));

    /// <summary>按 tlidb 英文 slug 查找第一个匹配的传奇装备（如 <c>Unholy_Prayer</c> 只返回第一张）。</summary>
    public LegendaryEquipmentDefinition? FindBySlug(string? slug)
        => string.IsNullOrWhiteSpace(slug)
            ? null
            : Items.FirstOrDefault(i => string.Equals(i.Slug, slug, StringComparison.Ordinal));

    /// <summary>取某装备类型（<see cref="EquipmentDefinition.Id"/>，如 <c>dagger</c>）下的全部传奇装备（保持页面顺序；没有则返回空列表）。</summary>
    public IReadOnlyList<LegendaryEquipmentDefinition> ByTypeId(string? typeId)
        => string.IsNullOrEmpty(typeId)
            ? Array.Empty<LegendaryEquipmentDefinition>()
            : Items.Where(i => string.Equals(i.TypeId, typeId, StringComparison.Ordinal)).ToList();

    /// <summary>取某 11 大类（单手 / 头部 等）下的全部传奇装备。</summary>
    public IReadOnlyList<LegendaryEquipmentDefinition> ByCategory(EquipmentCategory category)
        => Items.Where(i => i.Category == category).ToList();

    /// <summary>按词缀 id 查找（固定词缀与候选词缀均可，如 <c>legendary.imploration-dagger.51280411</c>、<c>legendary.pentagram-astrolabe.51521401</c>）；找不到返回 <c>null</c>。</summary>
    public LegendaryAffixDefinition? FindAffix(string? affixId)
        => !string.IsNullOrEmpty(affixId) && _affixById.TryGetValue(affixId, out LegendaryAffixDefinition? affix) ? affix : null;

    /// <summary>按 tlidb modifierId 查找词缀（固定词缀与候选词缀均可，T1 普通档或 T0 侵蚀档的编号都可以，如 <c>51280411</c> 或 <c>51280410</c>）；找不到返回 <c>null</c>。</summary>
    public LegendaryAffixDefinition? FindAffixByModifierId(string? modifierId)
        => !string.IsNullOrEmpty(modifierId) && _affixByModifierId.TryGetValue(modifierId, out LegendaryAffixDefinition? affix) ? affix : null;

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static LegendaryEquipmentDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Items is null || payload.Items.Count == 0)
        {
            throw new InvalidDataException("传奇装备库数据格式不正确：缺少 items 数组。");
        }

        var items = new List<LegendaryEquipmentDefinition>(payload.Items.Count);
        var choiceCache = new Dictionary<string, LegendaryAffixDefinition>(StringComparer.Ordinal);
        foreach (ItemDto dto in payload.Items)
        {
            items.Add(BuildItem(dto, choiceCache));
        }

        return new LegendaryEquipmentDatabase(
            items,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 legendary_equipment.json。</summary>
    public static LegendaryEquipmentDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(LegendaryEquipmentDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/legendary_equipment.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private static LegendaryEquipmentDefinition BuildItem(ItemDto dto, Dictionary<string, LegendaryAffixDefinition> choiceCache)
    {
        if (string.IsNullOrWhiteSpace(dto.Id))
        {
            throw new InvalidDataException("传奇装备库数据格式不正确：装备缺少 id。");
        }

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new InvalidDataException($"传奇装备 {dto.Id} 缺少名称。");
        }

        if (string.IsNullOrWhiteSpace(dto.TypeId))
        {
            throw new InvalidDataException($"传奇装备 {dto.Id} 缺少装备类型 id（typeId）。");
        }

        if (!EquipmentCategories.TryParse(dto.Category, out EquipmentCategory category))
        {
            throw new InvalidDataException($"传奇装备 {dto.Id} 的分类「{dto.Category}」未知。");
        }

        if (dto.RequiredLevel is null || dto.RequiredLevel < 0)
        {
            throw new InvalidDataException($"传奇装备 {dto.Id} 的需求等级（requiredLevel）不合法。");
        }

        if (dto.Entries is null || dto.Entries.Count == 0)
        {
            throw new InvalidDataException($"传奇装备 {dto.Id} 缺少词缀条目（entries）。");
        }

        var entries = new List<LegendaryEquipmentEntry>(dto.Entries.Count);
        foreach (EntryDto entryDto in dto.Entries)
        {
            if (!string.IsNullOrWhiteSpace(entryDto.Placeholder))
            {
                var choices = new List<LegendaryAffixDefinition>();
                foreach (ChoiceOptionDto choiceDto in entryDto.Choices ?? new List<ChoiceOptionDto>())
                {
                    if (string.IsNullOrWhiteSpace(choiceDto.Id))
                    {
                        throw new InvalidDataException($"传奇装备 {dto.Id} 占位文本「{entryDto.Placeholder}」的候选词缀缺少 id。");
                    }

                    string choiceId = choiceDto.Id;
                    LegendaryAffixTier cT1 = BuildTier(choiceId, choiceDto.T1, LegendaryAffixTier.NormalTier, "choices.t1（普通档）");
                    LegendaryAffixTier cT0 = BuildTier(choiceId, choiceDto.T0, LegendaryAffixTier.CorrodedTier, "choices.t0（侵蚀档）");
                    if (choiceCache.TryGetValue(choiceId, out LegendaryAffixDefinition? shared))
                    {
                        // 相同 id 的候选词缀在多行占位文本 / 多个候选池中重复出现时复用同一条定义（内容必须完全一致）
                        if (!string.Equals(shared.ItemId, dto.Id, StringComparison.Ordinal)
                            || !SameTier(shared.T1, cT1)
                            || !SameTier(shared.T0, cT0))
                        {
                            throw new InvalidDataException(
                                $"传奇装备 {dto.Id} 的候选词缀 {choiceId} 重复定义且内容不一致。");
                        }

                        choices.Add(shared);
                    }
                    else
                    {
                        var definition = new LegendaryAffixDefinition(choiceId, dto.Id, cT1, cT0);
                        choiceCache[choiceId] = definition;
                        choices.Add(definition);
                    }
                }

                entries.Add(new LegendaryEquipmentEntry(entryDto.Placeholder, choices));
                continue;
            }

            if (string.IsNullOrWhiteSpace(entryDto.Id))
            {
                throw new InvalidDataException($"传奇装备 {dto.Id} 的词缀条目缺少 id。");
            }

            LegendaryAffixTier t1 = BuildTier(entryDto.Id, entryDto.T1, LegendaryAffixTier.NormalTier, "t1（普通档）");
            LegendaryAffixTier t0 = BuildTier(entryDto.Id, entryDto.T0, LegendaryAffixTier.CorrodedTier, "t0（侵蚀档）");
            entries.Add(new LegendaryEquipmentEntry(new LegendaryAffixDefinition(entryDto.Id, dto.Id, t1, t0)));
        }

        return new LegendaryEquipmentDefinition(
            dto.Id,
            dto.Name,
            dto.Slug ?? string.Empty,
            dto.TypeId,
            dto.TypeName ?? string.Empty,
            category,
            dto.RequiredLevel.Value,
            dto.IconUrl ?? string.Empty,
            dto.SourceUrl ?? string.Empty,
            entries);
    }

    private static bool SameTier(LegendaryAffixTier left, LegendaryAffixTier right)
    {
        if (!string.Equals(left.ModifierId, right.ModifierId, StringComparison.Ordinal)
            || !string.Equals(left.Template, right.Template, StringComparison.Ordinal)
            || !string.Equals(left.Text, right.Text, StringComparison.Ordinal)
            || left.Ranges.Count != right.Ranges.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Ranges.Count; i++)
        {
            if (left.Ranges[i].Min != right.Ranges[i].Min
                || left.Ranges[i].Max != right.Ranges[i].Max
                || left.Ranges[i].Percent != right.Ranges[i].Percent)
            {
                return false;
            }
        }

        return true;
    }

    private static LegendaryAffixTier BuildTier(string affixId, TierDto? dto, string tier, string tierName)
    {
        if (dto is null)
        {
            throw new InvalidDataException($"传奇装备词缀 {affixId} 缺少 {tierName}。");
        }

        if (string.IsNullOrWhiteSpace(dto.ModifierId))
        {
            throw new InvalidDataException($"传奇装备词缀 {affixId} 的 {tierName} 缺少 modifierId。");
        }

        if (string.IsNullOrWhiteSpace(dto.Template))
        {
            throw new InvalidDataException($"传奇装备词缀 {affixId} 的 {tierName} 缺少文本模板（template）。");
        }

        if (string.IsNullOrWhiteSpace(dto.Text))
        {
            throw new InvalidDataException($"传奇装备词缀 {affixId} 的 {tierName} 缺少文本（text）。");
        }

        var ranges = new List<EquipmentAffixRange>();
        foreach (RangeDto range in dto.Ranges ?? new List<RangeDto>())
        {
            if (range.Min is null || range.Max is null || range.Min > range.Max)
            {
                throw new InvalidDataException($"传奇装备词缀 {affixId} 的 {tierName} 数值区间不合法。");
            }

            ranges.Add(new EquipmentAffixRange(range.Min.Value, range.Max.Value, range.Percent));
        }

        return new LegendaryAffixTier(tier, dto.ModifierId, dto.Template, dto.Text, ranges);
    }

    // ---------- JSON DTO（字段与 legendary_equipment.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<ItemDto>? Items { get; set; }
    }

    private sealed class ItemDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Slug { get; set; }

        public string? TypeId { get; set; }

        public string? TypeName { get; set; }

        public string? Category { get; set; }

        public int? RequiredLevel { get; set; }

        public string? IconUrl { get; set; }

        public string? SourceUrl { get; set; }

        public List<EntryDto>? Entries { get; set; }
    }

    private sealed class EntryDto
    {
        public string? Id { get; set; }

        public string? Placeholder { get; set; }

        public TierDto? T1 { get; set; }

        public TierDto? T0 { get; set; }

        public List<ChoiceOptionDto>? Choices { get; set; }
    }

    private sealed class ChoiceOptionDto
    {
        public string? Id { get; set; }

        public TierDto? T1 { get; set; }

        public TierDto? T0 { get; set; }
    }

    private sealed class TierDto
    {
        public string? ModifierId { get; set; }

        public string? Template { get; set; }

        public string? Text { get; set; }

        public List<RangeDto>? Ranges { get; set; }
    }

    private sealed class RangeDto
    {
        public double? Min { get; set; }

        public double? Max { get; set; }

        public bool Percent { get; set; }
    }
}
