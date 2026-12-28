using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Affix;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 传奇装备词缀的一个档位：T1（普通 / 未侵蚀）或 T0（侵蚀词缀）。
/// <para>
/// 同一位置的词缀在「传奇装备」页签是 T1 档（<see cref="NormalTier"/>），在「传奇装备已侵蚀」页签是 T0 档（<see cref="CorrodedTier"/>）。
/// 侵蚀后的文本通常会变强，也可能换一段文案（如 恶劫 的「额外 -25% 恶化持续时间」→「额外 -25% 恶化持续时间 / +(15-30)% 恶化伤害」）。
/// </para>
/// </summary>
public sealed class LegendaryAffixTier
{
    /// <summary>普通档（未侵蚀）：tlidb「传奇装备」页签的 <c>tier1</c>。</summary>
    public const string NormalTier = "1";

    /// <summary>侵蚀档（对应 T0）：tlidb「传奇装备已侵蚀」页签的 <c>tier0</c>。</summary>
    public const string CorrodedTier = "0";

    public LegendaryAffixTier(
        string tier,
        string modifierId,
        string template,
        string text,
        IReadOnlyList<EquipmentAffixRange>? ranges = null)
    {
        string trimmedTier = (tier ?? string.Empty).Trim();
        if (!string.Equals(trimmedTier, NormalTier, StringComparison.Ordinal)
            && !string.Equals(trimmedTier, CorrodedTier, StringComparison.Ordinal))
        {
            throw new ArgumentException($"传奇装备词缀的档位只能是 {CorrodedTier}（T0 侵蚀）或 {NormalTier}（T1 普通），实际「{tier}」。", nameof(tier));
        }

        if (string.IsNullOrWhiteSpace(modifierId))
        {
            throw new ArgumentException($"T{trimmedTier} 缺少 modifierId。", nameof(modifierId));
        }

        if (string.IsNullOrWhiteSpace(template))
        {
            throw new ArgumentException($"T{trimmedTier}（{modifierId}）缺少文本模板（template）。", nameof(template));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"T{trimmedTier}（{modifierId}）的文本不能为空。", nameof(text));
        }

        ranges ??= Array.Empty<EquipmentAffixRange>();
        if (ranges.Any(r => r is null))
        {
            throw new ArgumentException($"T{trimmedTier}（{modifierId}）的数值项不能包含 null。", nameof(ranges));
        }

        Tier = trimmedTier;
        ModifierId = modifierId;
        Template = template;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        Ranges = new ReadOnlyCollection<EquipmentAffixRange>(ranges.ToList());
    }

    /// <summary>档位：<c>1</c>（T1 普通）/ <c>0</c>（T0 侵蚀）。</summary>
    public string Tier { get; }

    /// <summary>档位徽标：T + <see cref="Tier"/>，如 <c>T1</c> / <c>T0</c>。</summary>
    public string TierLabel => "T" + Tier;

    /// <summary>是否是侵蚀档（T0，来自「传奇装备已侵蚀」页签）。</summary>
    public bool IsCorroded => string.Equals(Tier, CorrodedTier, StringComparison.Ordinal);

    /// <summary>tlidb 原始词条编号（<c>data-modifier-id</c>），全库唯一。</summary>
    public string ModifierId { get; }

    /// <summary>文本模板：把文本里的数值项替换为 <c>#</c>（百分比保留 <c>%</c>），多行用 <c> / </c> 连接。</summary>
    public string Template { get; }

    /// <summary>展示文本；多行词条用换行符 <c>\n</c> 连接（tlidb 的 <c>&lt;br/&gt;</c>）。</summary>
    public string Text { get; }

    /// <summary>按行拆分的展示文本（<see cref="Text"/> 以 <c>\n</c> 分行）。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>文本里的全部数值项（按出现顺序）；纯文本词条为空。</summary>
    public IReadOnlyList<EquipmentAffixRange> Ranges { get; }

    /// <summary>是否带数值（至少有一个 text-mod 数值项）。</summary>
    public bool HasNumeric => Ranges.Count > 0;

    /// <summary>是否含波动区间（任一数值项下限 ≠ 上限）。</summary>
    public bool HasRange => Ranges.Any(r => r.HasRange);

    private static readonly Regex ParenthesizedIntervalRegex = new(
        @"\(\s*([-+]?\d+(?:\.\d+)?)\s*[-~]\s*([-+]?\d+(?:\.\d+)?)\s*\)",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// 按各波动数值项的 roll 值渲染展示文本：把括号区间 <c>(min-max)</c>（含小数如 <c>(3.0-4.0)</c>、负区间如 <c>(-20--10)</c>）
    /// 依次替换为对应 roll 值并去掉括号，固定值与纯文本原样保留。未提供或缺位的 roll 值默认取上限（满值 <c>Max</c>）。
    /// </summary>
    public string TextForValues(IReadOnlyList<double>? rollValues)
    {
        if (!HasRange)
        {
            return Text;
        }

        var variableRanges = Ranges.Where(r => r.HasRange).ToList();
        int index = 0;
        return ParenthesizedIntervalRegex.Replace(Text, match =>
        {
            int i = index++;
            if (i >= variableRanges.Count)
            {
                return match.Value;
            }

            EquipmentAffixRange range = variableRanges[i];
            double value = rollValues is not null && i < rollValues.Count ? rollValues[i] : range.Max;
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                value = range.Max;
            }

            value = Math.Clamp(value, range.Min, range.Max);
            return EquipmentAffixRange.FormatNumber(value);
        });
    }

    public override string ToString() => $"{TierLabel} {Text.Replace('\n', ' ')}";
}

/// <summary>
/// 一条传奇装备词缀：同一位置的普通词缀（<see cref="T1"/>，T1 档）与对应的侵蚀词缀（<see cref="T0"/>，侵蚀词缀即对应的 T0 档）。
/// <para>
/// 传奇装备不可打造，词缀由装备本身固定携带；侵蚀（「传奇装备已侵蚀」页签）会把每条词缀替换为同位置的 T0 版本。
/// </para>
/// </summary>
public sealed class LegendaryAffixDefinition
{
    public LegendaryAffixDefinition(
        string id,
        string itemId,
        LegendaryAffixTier normal,
        LegendaryAffixTier corroded)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("传奇装备词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(itemId))
        {
            throw new ArgumentException($"传奇装备词缀 {id} 缺少所属装备 id。", nameof(itemId));
        }

        ArgumentNullException.ThrowIfNull(normal);
        ArgumentNullException.ThrowIfNull(corroded);
        if (normal.IsCorroded)
        {
            throw new ArgumentException($"传奇装备词缀 {id} 的普通档（normal）必须是 T1，实际 {normal.TierLabel}。", nameof(normal));
        }

        if (!corroded.IsCorroded)
        {
            throw new ArgumentException($"传奇装备词缀 {id} 的侵蚀档（corroded）必须是 T0，实际 {corroded.TierLabel}。", nameof(corroded));
        }

        Id = id;
        ItemId = itemId;
        T1 = normal;
        T0 = corroded;
        Tiers = new ReadOnlyCollection<LegendaryAffixTier>(new[] { corroded, normal });
    }

    /// <summary>全局唯一 id：<c>legendary.{装备 id}.{T1 modifierId}</c>（如 <c>legendary.imploration-dagger.51280411</c>）。</summary>
    public string Id { get; }

    /// <summary>所属传奇装备 id（<see cref="LegendaryEquipmentDefinition.Id"/>）。</summary>
    public string ItemId { get; }

    /// <summary>普通档（T1，未侵蚀，「传奇装备」页签的词缀）。</summary>
    public LegendaryAffixTier T1 { get; }

    /// <summary>侵蚀档（T0，侵蚀词缀，「传奇装备已侵蚀」页签同一位置的词缀）。</summary>
    public LegendaryAffixTier T0 { get; }

    /// <summary>普通档（同 <see cref="T1"/>）。</summary>
    public LegendaryAffixTier Normal => T1;

    /// <summary>侵蚀档（同 <see cref="T0"/>，即对应的 T0 词缀）。</summary>
    public LegendaryAffixTier Corroded => T0;

    /// <summary>最好档：侵蚀档 T0。</summary>
    public LegendaryAffixTier BestTier => T0;

    /// <summary>两个档位（由好到差：T0 侵蚀 → T1 普通）。</summary>
    public IReadOnlyList<LegendaryAffixTier> Tiers { get; }

    /// <summary>普通档的 tlidb 词条编号（<see cref="T1"/>.ModifierId）。</summary>
    public string ModifierId => T1.ModifierId;

    /// <summary>侵蚀档的 tlidb 词条编号（<see cref="T0"/>.ModifierId；通常只比普通档小 1）。</summary>
    public string CorrodedModifierId => T0.ModifierId;

    /// <summary>文本模板：取最好档（侵蚀 T0）的模板，如 <c>#% 该装备物理伤害</c>。</summary>
    public string Template => T0.Template;

    /// <summary>效果文本：取最好档（侵蚀 T0）的文本，如 <c>+(110-150)% 该装备物理伤害</c>。</summary>
    public string Text => T0.Text;

    /// <summary>
    /// 是否带「额外」词条写法（T0 或 T1 任一档文本含「额外 +N」「额外 N%」等，见 <see cref="AffixTextRules.HasExtraWording"/>）。
    /// </summary>
    public bool IsExtra => AffixTextRules.HasExtraWording(T0.Text) || AffixTextRules.HasExtraWording(T1.Text);

    /// <summary>侵蚀后的文案是否与普通档不同（文本模板不同，如侵蚀后多出一行「额外 +10% 伤害」或换了触发条件）。</summary>
    public bool WordingChanged => !string.Equals(T1.Template, T0.Template, StringComparison.Ordinal);

    /// <summary>按档位标签查找（<c>0</c> → T0 侵蚀，<c>1</c> → T1 普通）；其它返回 <c>null</c>。</summary>
    public LegendaryAffixTier? FindTier(string? tier)
    {
        if (string.IsNullOrEmpty(tier))
        {
            return null;
        }

        return tier switch
        {
            LegendaryAffixTier.CorrodedTier => T0,
            LegendaryAffixTier.NormalTier => T1,
            _ => null,
        };
    }

    /// <summary>是否匹配指定的 tlidb 词条编号（T1 或 T0 任一档）。</summary>
    public bool MatchesModifierId(string? modifierId)
        => !string.IsNullOrEmpty(modifierId)
           && (string.Equals(T1.ModifierId, modifierId, StringComparison.Ordinal)
               || string.Equals(T0.ModifierId, modifierId, StringComparison.Ordinal));

    public override string ToString() => $"{Template}（{Id}）";
}

/// <summary>
/// 传奇装备卡片上的一行：一条固定词缀（<see cref="Affix"/>，带 T1 普通与 T0 侵蚀两档），
/// 或一行占位文本（<see cref="Placeholder"/>，如「&lt;随机一条属性词缀&gt;」——tlidb 卡片页没有给出 modifierId，
/// 其真实数值从该传奇装备详情页底部候选词缀池抓取到 <see cref="ChoiceOptions"/>，可从中选择实际词缀）。
/// </summary>
public sealed class LegendaryEquipmentEntry
{
    /// <summary>创建一条真实词缀行。</summary>
    public LegendaryEquipmentEntry(LegendaryAffixDefinition affix)
    {
        ArgumentNullException.ThrowIfNull(affix);
        Affix = affix;
    }

    /// <summary>创建一行占位文本（如「&lt;随机一条属性词缀&gt;」）；可附带可选候选词缀池（如独行者之靴随机精密光环）。</summary>
    public LegendaryEquipmentEntry(string placeholder, IReadOnlyList<LegendaryAffixDefinition>? choiceOptions = null)
    {
        if (string.IsNullOrWhiteSpace(placeholder))
        {
            throw new ArgumentException("传奇装备的占位文本不能为空。", nameof(placeholder));
        }

        if (choiceOptions is { Count: > 0 } && choiceOptions.Any(c => c is null))
        {
            throw new ArgumentException("占位文本的候选词缀池不能包含 null。", nameof(choiceOptions));
        }

        Placeholder = placeholder;
        ChoiceOptions = new ReadOnlyCollection<LegendaryAffixDefinition>(
            choiceOptions is null ? new List<LegendaryAffixDefinition>() : choiceOptions.ToList());
    }

    /// <summary>真实词缀；占位文本行为 <c>null</c>。</summary>
    public LegendaryAffixDefinition? Affix { get; }

    /// <summary>占位文本（如「&lt;随机一条属性词缀&gt;」）；真实词缀行为 <c>null</c>。</summary>
    public string? Placeholder { get; }

    /// <summary>
    /// 占位文本可选择的候选词缀池（来自 tlidb 传奇装备详情页底部橙色标题的候选卡片，如五芒星盘的 5 组攻击或法术点伤、
    /// 独行者之靴 4 种 20 级精密光环）；不进入装备固定词缀 <see cref="LegendaryEquipmentDefinition.Affixes"/>，
    /// 但会作为候选词缀进入词缀库页与数据库查询。普通占位文本为空列表。
    /// </summary>
    public IReadOnlyList<LegendaryAffixDefinition> ChoiceOptions { get; } = Array.Empty<LegendaryAffixDefinition>();

    /// <summary>是否带可选候选词缀池。</summary>
    public bool HasChoiceOptions => ChoiceOptions.Count > 0;

    /// <summary>是否是占位文本行（自身没有固定 modifierId；带候选池时可选 <see cref="ChoiceOptions"/> 中的词缀）。</summary>
    public bool IsPlaceholder => Affix is null;

    public override string ToString() => Affix is not null ? Affix.ToString() : Placeholder!;
}

/// <summary>
/// 一件传奇装备（tlidb 装备类型详情页「传奇装备」页签的一张卡片），例如「求告匕首」（匕首 · 需求等级 30）。
/// 每件传奇装备的词缀固定：按页面顺序保存在 <see cref="Entries"/>（词缀与占位文本交错），
/// 每条词缀同时带普通档 T1 与对应的侵蚀档 T0（来自「传奇装备已侵蚀」页签同一位置的词缀）。
/// 同一页可能有多张同名卡片（如戒指「污秽祝祷」×3，分别对应灵动 / 聚能 / 坚韧祝福），它们是不同的装备（id 追加 -2 / -3）。
/// </summary>
public sealed class LegendaryEquipmentDefinition
{
    public LegendaryEquipmentDefinition(
        string id,
        string name,
        string slug,
        string typeId,
        string typeName,
        EquipmentCategory category,
        int requiredLevel,
        string iconUrl,
        string sourceUrl,
        IReadOnlyList<LegendaryEquipmentEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("传奇装备 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"传奇装备 {id} 的名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(typeId))
        {
            throw new ArgumentException($"传奇装备 {name} 的装备类型 id 不能为空。", nameof(typeId));
        }

        if (requiredLevel < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredLevel), requiredLevel, "传奇装备需求等级不能为负数。");
        }

        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
        {
            throw new ArgumentException($"传奇装备 {name} 至少需要一条词缀或占位文本。", nameof(entries));
        }

        if (entries.Any(e => e is null))
        {
            throw new ArgumentException($"传奇装备 {name} 的条目不能包含 null。", nameof(entries));
        }

        foreach (LegendaryEquipmentEntry entry in entries)
        {
            if (entry.Affix is not null && !string.Equals(entry.Affix.ItemId, id, StringComparison.Ordinal))
            {
                throw new ArgumentException($"词缀 {entry.Affix.Id} 属于传奇装备 {entry.Affix.ItemId}，不能放入 {id}。", nameof(entries));
            }

            foreach (LegendaryAffixDefinition choice in entry.ChoiceOptions)
            {
                if (!string.Equals(choice.ItemId, id, StringComparison.Ordinal))
                {
                    throw new ArgumentException($"候选词缀 {choice.Id} 属于传奇装备 {choice.ItemId}，不能放入 {id}。", nameof(entries));
                }
            }
        }

        Id = id;
        Name = name;
        Slug = slug ?? string.Empty;
        TypeId = typeId;
        TypeName = string.IsNullOrWhiteSpace(typeName) ? typeId : typeName;
        Category = category;
        RequiredLevel = requiredLevel;
        IconUrl = iconUrl ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
        Entries = new ReadOnlyCollection<LegendaryEquipmentEntry>(entries.ToList());
        Affixes = new ReadOnlyCollection<LegendaryAffixDefinition>(
            entries.Where(e => e.Affix is not null).Select(e => e.Affix!).ToList());
        Placeholders = new ReadOnlyCollection<string>(
            entries.Where(e => e.Placeholder is not null).Select(e => e.Placeholder!).ToList());
        // 候选词缀按装备内首次出现顺序去重（多行相同占位文本共享同一候选池，或如悼神两组池共享部分候选词缀）
        var choiceAffixes = new List<LegendaryAffixDefinition>();
        var seenChoiceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (LegendaryEquipmentEntry entry in entries)
        {
            foreach (LegendaryAffixDefinition choice in entry.ChoiceOptions)
            {
                if (seenChoiceIds.Add(choice.Id))
                {
                    choiceAffixes.Add(choice);
                }
            }
        }

        ChoiceAffixes = new ReadOnlyCollection<LegendaryAffixDefinition>(choiceAffixes);
    }

    /// <summary>唯一 id：英文 slug 的 kebab-case（如 <c>imploration-dagger</c>；同名多张卡片追加 <c>-2</c> / <c>-3</c>，如 <c>unholy-prayer-2</c>）。</summary>
    public string Id { get; }

    /// <summary>传奇装备中文名，如「求告匕首」「污秽祝祷」。</summary>
    public string Name { get; }

    /// <summary>tlidb 详情页英文 slug（卡片链接 href），如 <c>Imploration_Dagger</c>。</summary>
    public string Slug { get; }

    /// <summary>所属装备类型 id（对应 <see cref="EquipmentDefinition.Id"/>，如 <c>dagger</c>、<c>int-chest-armor</c>）。</summary>
    public string TypeId { get; }

    /// <summary>所属装备类型中文名（如「匕首」「智慧胸甲」）。</summary>
    public string TypeName { get; }

    /// <summary>所属装备大类（11 类之一，如单手 / 胸甲）。</summary>
    public EquipmentCategory Category { get; }

    public string CategoryName => Category.DisplayName();

    /// <summary>tlidb 标注的需求等级（如 30）。</summary>
    public int RequiredLevel { get; }

    public string RequiredLevelText => $"需求等级 {RequiredLevel}";

    /// <summary>tlidb CDN 图标地址。</summary>
    public string IconUrl { get; }

    /// <summary>本地图标文件名（Assets/Equipment/Legendary 下的 PNG，保持源图比例）。</summary>
    public string IconFileName => IconFileNaming.ToPngFileName(IconUrl);

    /// <summary>数据来源地址（装备类型详情页 + <c>#传奇装备</c>）。</summary>
    public string SourceUrl { get; }

    /// <summary>按页面顺序排列的全部条目（真实词缀与占位文本交错，保持 tlidb 卡片上的顺序）。</summary>
    public IReadOnlyList<LegendaryEquipmentEntry> Entries { get; }

    /// <summary>全部真实词缀（按页面顺序；每条带 T1 普通档与 T0 侵蚀档）。</summary>
    public IReadOnlyList<LegendaryAffixDefinition> Affixes { get; }

    /// <summary>全部占位文本（按页面顺序，如「&lt;随机一条属性词缀&gt;」；自身没有 modifierId，实际词缀在 <see cref="ChoiceAffixes"/> 候选池中）。</summary>
    public IReadOnlyList<string> Placeholders { get; }

    /// <summary>
    /// 该装备全部占位文本行的候选词缀池（按占位行顺序 → 候选顺序去重；多行相同占位文本共享的候选只算一次）。
    /// 属于真实传奇词缀（带 T1 / T0 两档），进入词缀库页与数据库查询，但不属于固定词缀 <see cref="Affixes"/>（不可用于缝合传奇词缀槽）。
    /// </summary>
    public IReadOnlyList<LegendaryAffixDefinition> ChoiceAffixes { get; }

    /// <summary>固定词缀条数。</summary>
    public int AffixCount => Affixes.Count;

    /// <summary>候选词缀条数（占位文本行可选池去重后的总数）。</summary>
    public int ChoiceAffixCount => ChoiceAffixes.Count;

    /// <summary>占位文本行数。</summary>
    public int PlaceholderCount => Placeholders.Count;

    /// <summary>按词缀 id 查找该装备上的词缀；找不到返回 <c>null</c>。</summary>
    public LegendaryAffixDefinition? FindAffix(string? affixId)
        => string.IsNullOrEmpty(affixId)
            ? null
            : Affixes.FirstOrDefault(a => string.Equals(a.Id, affixId, StringComparison.Ordinal));

    /// <summary>按 tlidb modifierId（T1 或 T0 任一档）查找该装备上的词缀；找不到返回 <c>null</c>。</summary>
    public LegendaryAffixDefinition? FindAffixByModifierId(string? modifierId)
        => string.IsNullOrEmpty(modifierId)
            ? null
            : Affixes.FirstOrDefault(a => a.MatchesModifierId(modifierId));

    public override string ToString() => $"{Name}（{TypeName} · Lv.{RequiredLevel}）";
}
