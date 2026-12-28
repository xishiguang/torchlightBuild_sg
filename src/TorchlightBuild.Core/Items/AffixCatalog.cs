using System.Globalization;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Items;

/// <summary>词缀总览里一条词缀的单个档位：档位名（如 <c>至臻</c> / <c>T1</c> / <c>t0+</c>）与该档位的数值文本。</summary>
public sealed record AffixCatalogTier(string Label, string Text);

/// <summary>
/// 「词缀库」页词缀总览里的一条词缀（只读展示，不参与任何数值计算）。
/// 覆盖七个词缀库：追忆词缀库（<see cref="MemoryAffixLibrary"/>，234 条）、通用词条库（<see cref="AffixLibrary"/>，13 条占位示例）、
/// 天赋词缀库（<see cref="TalentAffixLibrary"/>，1014 条）、装备词缀库（<see cref="EquipmentAffixDatabase"/>，2534 条）、
/// 武器高塔序列词缀库（<see cref="TowerSequenceAffixDatabase"/>，111 条）、传奇装备库（<see cref="LegendaryEquipmentDatabase"/>，
/// 1437 条固定词缀 + 233 条占位文本候选词缀 = 1670 条）与追忆复苏词缀库（<see cref="MemoryRevivalDatabase"/>，83 条；只作用于英雄追忆，最多只生效一条）。
/// </summary>
public sealed record AffixCatalogEntry(
    string Id,
    string Name,
    string Library,
    string Category,
    bool IsExtra,
    string EffectText,
    string TierText,
    IReadOnlyList<string> Tags,
    IReadOnlyList<AffixCatalogTier> Tiers,
    string TierPanelTitle = AffixCatalogBuilder.DefaultTierPanelTitle)
{
    /// <summary>普通词条 / 额外词条。</summary>
    public string KindLabel => IsExtra ? "额外" : "普通";

    /// <summary>标签拼接文本（界面提示用）。</summary>
    public string TagsText => string.Join(" · ", Tags);

    /// <summary>悬停提示：ID / 词缀库 / 类型 / 标签 / 档位。</summary>
    public string ToolTipText => $"ID：{Id}\n词缀库：{Library}\n类型：{KindLabel}\n标签：{TagsText}\n档位：{TierText}";

    /// <summary>搜索用的拼接文本（名称 / ID / 来源 / 类型 / 效果 / 档位 / 标签）。</summary>
    public string SearchText => string.Join('\n', Id, Name, Library, Category, KindLabel, EffectText, TierText, TagsText);
}

/// <summary>
/// 词缀总览构建器：把「词缀库」页要展示的全部词缀（追忆词缀 + 通用词条库 + 天赋词缀 + 装备词缀 + 高塔序列词缀 + 传奇装备词缀 + 追忆复苏词缀）汇总为 <see cref="AffixCatalogEntry"/> 列表，
/// 并提供关键词搜索（只展示、不计算）。
/// </summary>
public static class AffixCatalogBuilder
{
    /// <summary>追忆词缀条目的词缀库名。</summary>
    public const string MemoryLibraryLabel = "追忆词缀";

    /// <summary>通用词条条目的词缀库名。</summary>
    public const string GeneralLibraryLabel = "通用词条";

    /// <summary>天赋词缀条目的词缀库名。</summary>
    public const string TalentLibraryLabel = "天赋词缀";

    /// <summary>装备词缀条目的词缀库名。</summary>
    public const string EquipmentLibraryLabel = "装备词缀";

    /// <summary>武器高塔序列词缀条目的词缀库名。</summary>
    public const string TowerSequenceLibraryLabel = "高塔序列";

    /// <summary>传奇装备词缀条目的词缀库名。</summary>
    public const string LegendaryLibraryLabel = "传奇装备";

    /// <summary>传奇装备占位文本候选词缀条目的标签（与固定词缀区分，后接占位文本如「&lt;随机一条属性词缀&gt;」）。</summary>
    public const string LegendaryChoicePoolTag = "随机词缀";

    /// <summary>追忆复苏词缀条目的词缀库名（只作用于英雄追忆，最多生效一条）。</summary>
    public const string MemoryRevivalLibraryLabel = "追忆复苏";

    /// <summary>传奇装备词缀展开面板里侵蚀档（T0）的档位标签。</summary>
    public const string LegendaryCorrodedTierLabel = "T0 侵蚀";

    /// <summary>传奇装备词缀展开面板里普通档（T1）的档位标签。</summary>
    public const string LegendaryNormalTierLabel = "T1";

    /// <summary>传奇装备词缀的档位文本：两个档位，T0（侵蚀词缀）最好。</summary>
    public const string LegendaryTierText = "2 档（T0 侵蚀最好）";

    /// <summary>追忆词缀 / 通用词条 / 装备词缀的展开面板标题：各档位数值（由好到差）。</summary>
    public const string DefaultTierPanelTitle = "档位数值（由好到差）";

    /// <summary>天赋词缀的展开面板标题：该天赋点包含的效果词条。</summary>
    public const string TalentTierPanelTitle = "效果词条";

    /// <summary>高塔序列词缀的展开面板标题：序列 / 芯片 / 适用武器。</summary>
    public const string TowerSequenceTierPanelTitle = "序列信息";

    /// <summary>
    /// 构建词缀总览：先列追忆词缀库（按追忆 本源 → 守己 → 奋进，词条位 基础 → 固有 → 随机），
    /// 再列通用词条库（按加入顺序），再列天赋词缀库（按天赋板顺序 → 板内天赋树节点（按列、行）→ 核心天赋），
    /// 再列装备词缀库（按 38 种装备类型顺序 → 每件装备的前缀 → 后缀 → 基础词缀 → 侵蚀基底），
    /// 再列武器高塔序列词缀库（按序列顺序（中阶序列 → 高阶序列）→ 序列内按 tlidb 页面顺序），
    /// 再列传奇装备词缀（先固定词缀：按 38 种装备类型顺序 → 页面内传奇装备卡片顺序 → 卡片上的词缀顺序；
    /// 再占位文本候选词缀：按装备顺序 → 候选词缀去重顺序，共 233 条），
    /// 最后列追忆复苏词缀（按 tlidb「追忆复苏 Affix /83」页面顺序；只作用于英雄追忆，最多只生效一条）。
    /// </summary>
    /// <param name="generalLibrary">通用词条库；为 <c>null</c> 时使用内置示例词条库。</param>
    /// <param name="memoryLibrary">追忆词缀库；为 <c>null</c> 时使用内嵌追忆数据。</param>
    /// <param name="talentLibrary">天赋词缀库；为 <c>null</c> 时使用内嵌天赋数据派生的天赋词缀库。</param>
    /// <param name="equipmentAffixLibrary">装备词缀库；为 <c>null</c> 时使用内嵌装备词缀库（equipment_affixes.json）。</param>
    /// <param name="towerSequenceLibrary">武器高塔序列词缀库；为 <c>null</c> 时使用内嵌高塔序列词缀库（tower_sequence_affixes.json）。</param>
    /// <param name="legendaryLibrary">传奇装备库；为 <c>null</c> 时使用内嵌传奇装备库（legendary_equipment.json）。</param>
    /// <param name="memoryRevivalLibrary">追忆复苏词缀库；为 <c>null</c> 时使用内嵌追忆复苏数据（memory_revival.json）。</param>
    public static IReadOnlyList<AffixCatalogEntry> Build(
        AffixLibrary? generalLibrary = null,
        MemoryAffixLibrary? memoryLibrary = null,
        TalentAffixLibrary? talentLibrary = null,
        EquipmentAffixDatabase? equipmentAffixLibrary = null,
        TowerSequenceAffixDatabase? towerSequenceLibrary = null,
        LegendaryEquipmentDatabase? legendaryLibrary = null,
        MemoryRevivalDatabase? memoryRevivalLibrary = null)
    {
        generalLibrary ??= AffixLibrary.CreateWithSeedData();
        memoryLibrary ??= MemoryDatabase.Default.Affixes;
        talentLibrary ??= TalentAffixLibrary.Default;
        equipmentAffixLibrary ??= EquipmentAffixDatabase.Default;
        towerSequenceLibrary ??= TowerSequenceAffixDatabase.Default;
        legendaryLibrary ??= LegendaryEquipmentDatabase.Default;
        memoryRevivalLibrary ??= MemoryRevivalDatabase.Default;

        var entries = new List<AffixCatalogEntry>(
            memoryLibrary.Count + generalLibrary.Count + talentLibrary.Count
            + equipmentAffixLibrary.AffixCount + towerSequenceLibrary.AffixCount
            + legendaryLibrary.AffixCount + legendaryLibrary.ChoiceAffixCount
            + memoryRevivalLibrary.Count);

        foreach (MemoryAffixDefinition definition in memoryLibrary.All)
        {
            entries.Add(FromMemoryAffix(definition));
        }

        foreach (AffixDefinition definition in generalLibrary.All)
        {
            entries.Add(FromGeneralAffix(definition));
        }

        foreach (TalentAffixDefinition definition in talentLibrary.All)
        {
            entries.Add(FromTalentAffix(definition));
        }

        foreach (EquipmentAffixSet set in equipmentAffixLibrary.Equipments)
        {
            foreach (EquipmentAffixDefinition definition in set.AllAffixes)
            {
                entries.Add(FromEquipmentAffix(set, definition));
            }
        }

        foreach (TowerSequenceAffixDefinition definition in towerSequenceLibrary.AllAffixes)
        {
            entries.Add(FromTowerSequenceAffix(definition));
        }

        foreach (LegendaryEquipmentDefinition item in legendaryLibrary.Items)
        {
            foreach (LegendaryAffixDefinition definition in item.Affixes)
            {
                entries.Add(FromLegendaryAffix(item, definition));
            }
        }

        foreach (LegendaryEquipmentDefinition item in legendaryLibrary.Items)
        {
            foreach (LegendaryAffixDefinition definition in item.ChoiceAffixes)
            {
                entries.Add(FromLegendaryChoiceAffix(item, definition));
            }
        }

        foreach (MemoryRevivalAffixDefinition definition in memoryRevivalLibrary.All)
        {
            entries.Add(FromMemoryRevivalAffix(definition));
        }

        return entries;
    }

    /// <summary>
    /// 按关键词过滤：不区分大小写；空格分隔多个关键词时要求全部命中
    /// （命中范围：名称 / ID / 词缀库 / 来源 / 类型 / 效果文本 / 档位 / 标签）。
    /// 关键词为空或全空白时返回全部条目。
    /// </summary>
    public static IReadOnlyList<AffixCatalogEntry> Filter(IEnumerable<AffixCatalogEntry> entries, string? query)
    {
        ArgumentNullException.ThrowIfNull(entries);

        List<AffixCatalogEntry> source = entries.ToList();
        if (string.IsNullOrWhiteSpace(query))
        {
            return source;
        }

        string[] tokens = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return source
            .Where(entry =>
            {
                // SearchText 是拼接出来的只读文本：每条词缀只拼一次，多个关键词复用同一份文本
                string searchText = entry.SearchText;
                return tokens.All(token => searchText.Contains(token, StringComparison.OrdinalIgnoreCase));
            })
            .ToList();
    }

    private static AffixCatalogEntry FromMemoryAffix(MemoryAffixDefinition definition)
    {
        // 追忆词缀的标签固定为 { 追忆, 追忆名, 词条位 }；来源列取「追忆名 · 词条位」。
        string category = definition.Tags.Count >= 3
            ? string.Join(" · ", definition.Tags.Skip(1))
            : string.Join(" · ", definition.Tags);

        var tiers = definition.Tiers
            .Select(t => new AffixCatalogTier(FormatMemoryTierLabel(definition.Slot, t.Label), t.Text))
            .ToList();

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Name,
            Library: MemoryLibraryLabel,
            Category: category,
            IsExtra: definition.Kind == AffixKind.Extra,
            EffectText: definition.TextAt(0),
            TierText: $"{definition.TierCount} 档（{definition.TierAt(0).Label} 最好）",
            Tags: definition.Tags,
            Tiers: tiers);
    }

    /// <summary>追忆档位显示名：基础词条保持「至臻 / 卓越 / 稀有」，固有（1~3）与随机（0~3）补上 T 前缀（T1~T3 / T0~T3）。</summary>
    private static string FormatMemoryTierLabel(MemoryAffixSlot slot, string rawLabel)
    {
        if (slot == MemoryAffixSlot.Base)
        {
            return rawLabel;
        }

        return rawLabel.Length > 0 && char.IsDigit(rawLabel[0]) ? "T" + rawLabel : rawLabel;
    }

    private static AffixCatalogEntry FromGeneralAffix(AffixDefinition definition)
    {
        var tiers = AffixTiers.All
            .Select(t => new AffixCatalogTier(t.DisplayName(), FormatGeneralEffect(definition, t)))
            .ToList();

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Name,
            Library: GeneralLibraryLabel,
            Category: string.Join(" · ", definition.Tags),
            IsExtra: definition.Kind == AffixKind.Extra,
            EffectText: FormatGeneralEffect(definition, AffixTier.T0Plus),
            TierText: $"{AffixTiers.All.Count} 阶（{AffixTiers.All[0].DisplayName()} 最好）",
            Tags: definition.Tags,
            Tiers: tiers);
    }

    /// <summary>
    /// 天赋词缀：一个天赋点（天赋树节点 / 核心天赋）一条。
    /// 效果文本取完整 description；展开面板列出去掉备注行后的效果词条（单条标「效果」，多条标「词条 1 / 词条 2 …」）。
    /// 档位列：天赋树节点为「上限 3 点 / 上限 1 点」，核心天赋为「12 点核心 / 24 点核心」。
    /// </summary>
    private static AffixCatalogEntry FromTalentAffix(TalentAffixDefinition definition)
    {
        IReadOnlyList<string> effectLines = definition.EffectLines.Count > 0 ? definition.EffectLines : definition.Lines;
        List<AffixCatalogTier> tiers = effectLines.Count == 1
            ? new List<AffixCatalogTier> { new("效果", effectLines[0]) }
            : effectLines.Select((line, index) => new AffixCatalogTier($"词条 {index + 1}", line)).ToList();

        string tierText = definition.Kind == TalentAffixKind.Core
            ? $"{definition.RequiredPoints} 点核心"
            : $"上限 {definition.MaxPoints} 点";

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Name,
            Library: TalentLibraryLabel,
            Category: definition.Category,
            IsExtra: definition.IsExtra,
            EffectText: definition.Text,
            TierText: tierText,
            Tags: definition.Tags,
            Tiers: tiers,
            TierPanelTitle: TalentTierPanelTitle);
    }

    /// <summary>
    /// 装备词缀：装备词缀库里的一条词缀（一个词缀族，含全部 T 阶）。
    /// 来源列 = 「{装备名} · {初阶前缀 / 进阶前缀 / 至臻前缀 / 初阶后缀 / 进阶后缀 / 至臻后缀 / 基础词缀 / 侵蚀基底}」；
    /// 词缀名取文本模板（如 <c># 最大生命</c>、<c>#% 火焰抗性</c>）；效果取最好档（首档）文本；档位为「N 档（T0+ 最好）」，
    /// 基础词缀 / 侵蚀基底为单档「单档（T2）/ 单档（T0）」；展开面板逐档列 T0+ ~ T7（基础词缀 / 侵蚀基底为单档）。
    /// 额外标记按最好档文本的「额外 +N / 额外 N%」写法判定（如「额外 +(45-50)% 创伤伤害」）。
    /// </summary>
    private static AffixCatalogEntry FromEquipmentAffix(EquipmentAffixSet set, EquipmentAffixDefinition definition)
    {
        List<AffixCatalogTier> tiers = definition.Tiers
            .Select(t => new AffixCatalogTier(t.TierLabel, t.Text))
            .ToList();

        string kindLabel = FormatEquipmentAffixKind(definition);
        string category = $"{set.Name} · {kindLabel}";
        string tierText = definition.HasLibrary
            ? $"{definition.TierCount} 档（{definition.BestTier.TierLabel} 最好）"
            : $"单档（{definition.BestTier.TierLabel}）";
        IReadOnlyList<string> tags = new[]
        {
            AffixTags.Equipment,
            set.Name,
            definition.Library?.DisplayName() ?? kindLabel,
        };

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Template,
            Library: EquipmentLibraryLabel,
            Category: category,
            IsExtra: AffixTextRules.HasExtraWording(definition.BestTier.Text),
            EffectText: definition.BestTier.Text,
            TierText: tierText,
            Tags: tags,
            Tiers: tiers);
    }

    /// <summary>
    /// 装备词缀的类型标签（与 tlidb Craft 页「类型」列命名一致）：
    /// 前缀 / 后缀按词缀库拼成「初阶前缀 / 进阶前缀 / 至臻前缀 / 初阶后缀 / 进阶后缀 / 至臻后缀」；基础词缀与侵蚀基底直接用类别名。
    /// </summary>
    private static string FormatEquipmentAffixKind(EquipmentAffixDefinition definition)
    {
        if (definition.Category == EquipmentAffixCategory.Prefix || definition.Category == EquipmentAffixCategory.Suffix)
        {
            string library = definition.Library switch
            {
                EquipmentAffixLibraryKind.Basic => "初阶",
                EquipmentAffixLibraryKind.Advanced => "进阶",
                EquipmentAffixLibraryKind.Pinnacle => "至臻",
                _ => string.Empty,
            };
            return library + (definition.Category == EquipmentAffixCategory.Prefix ? "前缀" : "后缀");
        }

        return definition.CategoryName;
    }

    /// <summary>
    /// 高塔序列词缀：武器高塔序列词缀库里的一条词缀（一个序列在某一组武器类型上的效果）。
    /// 来源列 = 适用武器类型（与 tlidb 高塔序列页「来源」列一致，如「爪 / 手杖 / 单手锤 / …」）；
    /// 词缀名取文本模板（如 <c>额外 #% 主手武器伤害</c>）；效果取完整效果文本（多行用 <c>\n</c>）；
    /// 档位列 = 序列名（如「中阶序列 1|2|6」「高阶序列 1|1|1|5」）；展开面板（标题「序列信息」）列 序列 / 芯片 / 适用武器。
    /// </summary>
    private static AffixCatalogEntry FromTowerSequenceAffix(TowerSequenceAffixDefinition definition)
    {
        var tiers = new List<AffixCatalogTier>
        {
            new("序列", definition.SequenceName),
            new("芯片", string.Join(" · ", definition.Chips)),
            new("适用武器", definition.SourceText),
        };
        IReadOnlyList<string> tags = new[] { TowerSequenceLibraryLabel, definition.SequenceName }
            .Concat(definition.Sources)
            .ToList();

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Template,
            Library: TowerSequenceLibraryLabel,
            Category: definition.SourceText,
            IsExtra: definition.IsExtra,
            EffectText: definition.Text,
            TierText: definition.SequenceName,
            Tags: tags,
            Tiers: tiers,
            TierPanelTitle: TowerSequenceTierPanelTitle);
    }

    /// <summary>
    /// 传奇装备词缀：传奇装备库里的一条词缀（一件传奇装备上的一个词缀位置，含普通档 T1 与侵蚀档 T0）。
    /// 来源列 = 「{装备类型} · {传奇装备名}」（如「匕首 · 求告匕首」）；词缀名取最好档（侵蚀 T0）的文本模板（如 <c>#% 该装备物理伤害</c>）；
    /// 效果取侵蚀档（T0）文本；档位为「2 档（T0 侵蚀最好）」；展开面板（标题「档位数值（由好到差）」）两档：T0 侵蚀（侵蚀词缀）→ T1（普通词缀）。
    /// 额外标记按 T0 / T1 任一档文本的「额外 +N / 额外 N%」写法判定。
    /// </summary>
    private static AffixCatalogEntry FromLegendaryAffix(LegendaryEquipmentDefinition item, LegendaryAffixDefinition definition)
    {
        var tiers = new List<AffixCatalogTier>
        {
            new(LegendaryCorrodedTierLabel, definition.T0.Text),
            new(LegendaryNormalTierLabel, definition.T1.Text),
        };
        IReadOnlyList<string> tags = new[] { LegendaryLibraryLabel, item.TypeName, item.Name };

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Template,
            Library: LegendaryLibraryLabel,
            Category: $"{item.TypeName} · {item.Name}",
            IsExtra: definition.IsExtra,
            EffectText: definition.T0.Text,
            TierText: LegendaryTierText,
            Tags: tags,
            Tiers: tiers);
    }

    /// <summary>
    /// 传奇装备占位文本的候选词缀：与固定词缀同样取模板 / 侵蚀档文本 / 两档，来源仍为「类型 · 装备名」；
    /// 标签额外带「随机词缀」与该候选所属的占位文本（如「&lt;随机一条属性词缀&gt;」，多行共享时全部列出）。
    /// </summary>
    private static AffixCatalogEntry FromLegendaryChoiceAffix(LegendaryEquipmentDefinition item, LegendaryAffixDefinition definition)
    {
        var tiers = new List<AffixCatalogTier>
        {
            new(LegendaryCorrodedTierLabel, definition.T0.Text),
            new(LegendaryNormalTierLabel, definition.T1.Text),
        };
        var tags = new List<string>
        {
            LegendaryLibraryLabel,
            item.TypeName,
            item.Name,
            LegendaryChoicePoolTag,
        };
        foreach (string placeholder in item.Entries
            .Where(e => e.HasChoiceOptions && e.ChoiceOptions.Any(c => string.Equals(c.Id, definition.Id, StringComparison.Ordinal)))
            .Select(e => e.Placeholder!)
            .Distinct(StringComparer.Ordinal))
        {
            tags.Add(placeholder);
        }

        return new AffixCatalogEntry(
            Id: definition.Id,
            Name: definition.Template,
            Library: LegendaryLibraryLabel,
            Category: $"{item.TypeName} · {item.Name}",
            IsExtra: definition.IsExtra,
            EffectText: definition.T0.Text,
            TierText: LegendaryTierText,
            Tags: tags,
            Tiers: tiers);
    }

    /// <summary>
    /// 追忆复苏词缀：tlidb「追忆复苏 Affix /83」里的一条词缀（只读展示，不参与计算）。
    /// 来源列 = 类型（+ 英雄特性限定，如「特殊随机词缀 · 药香师·赛琪|甘草前调」）；
    /// 词缀名取 <c>[...]</c> 内的名称或首行文本；效果为完整效果原文；档位为 T0 ~ T3；
    /// 展开面板（标题「效果词条」）逐条列效果并在末尾附「生效规则」：
    /// 通用规则为「仅作用于英雄追忆，最多只生效一条」，带「英雄特性限定」的词缀追加「仅限{英雄|基础特性}生效并使用」。
    /// </summary>
    private static AffixCatalogEntry FromMemoryRevivalAffix(MemoryRevivalAffixDefinition definition)
    {
        IReadOnlyList<string> effectLines = definition.EffectLines;

        var tiers = effectLines.Count == 1
            ? new List<AffixCatalogTier> { new("效果", effectLines[0]) }
            : effectLines.Select((line, index) => new AffixCatalogTier($"词条 {index + 1}", line)).ToList();
        tiers.Add(new AffixCatalogTier("生效规则", MemoryRevivalRules.RuleNoteFor(definition)));

        var tags = new List<string>
        {
            MemoryRevivalLibraryLabel,
            MemoryRevivalRules.TargetScope,
            MemoryRevivalRules.ScopeAndLimitNote,
            definition.Type,
        };
        if (definition.HeroLimitation.Length > 0)
        {
            tags.Add(MemoryRevivalRules.HeroLimitedNote);
            tags.Add(definition.HeroLimitation);
        }

        return new AffixCatalogEntry(
            Id: $"memory_revival.{definition.Id}",
            Name: definition.Name,
            Library: MemoryRevivalLibraryLabel,
            Category: definition.HeroLimitation.Length > 0
                ? $"{definition.Type} · {definition.HeroLimitation}"
                : definition.Type,
            IsExtra: definition.IsExtra,
            EffectText: definition.EffectText,
            TierText: definition.TierLabel,
            Tags: tags,
            Tiers: tiers,
            TierPanelTitle: TalentTierPanelTitle);
    }

    /// <summary>通用词条按指定 t 阶的区间生成效果文本，例如「+30-34 力量」「额外 +12-14% 伤害」。</summary>
    private static string FormatGeneralEffect(AffixDefinition definition, AffixTier tier)
    {
        AffixRange range = definition.RangeOf(tier);
        string value = FormatNumber(range.Min) == FormatNumber(range.Max)
            ? FormatNumber(range.Min)
            : $"{FormatNumber(range.Min)}-{FormatNumber(range.Max)}";
        string unit = definition.ValueType == AffixValueType.Percent ? "%" : string.Empty;
        string extra = definition.Kind == AffixKind.Extra ? "额外 " : string.Empty;
        return $"{extra}+{value}{unit} {definition.Stat}";
    }

    private static string FormatNumber(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
