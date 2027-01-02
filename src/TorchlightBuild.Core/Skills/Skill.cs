using System.Text.RegularExpressions;

namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 技能卡片上的一行基础数值（如「主属性：力量」「魔力消耗 2」「施法速度 1」「伤害倍率 228%」「冷却时间 6 秒」
/// 「魔力消耗倍率 110.0%」「魔力封印 50%」），按页面顺序保留原始文本。
/// </summary>
public sealed class SkillStat
{
    public SkillStat(string label, string value)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            throw new ArgumentException("技能数值行的名称不能为空。", nameof(label));
        }

        Label = label.Trim();
        Value = value?.Trim() ?? string.Empty;
    }

    /// <summary>数值名称（如「主属性」「魔力消耗」「施法速度」「伤害倍率」「冷却时间」「魔力消耗倍率」「魔力封印」）。</summary>
    public string Label { get; }

    /// <summary>数值文本（如「力量, 智慧」「228%」「6 秒」）。</summary>
    public string Value { get; }
}

/// <summary>
/// 专属辅助（华贵 / 崇高，或触媒）的一个 Tier 档位效果文本。
/// Tier 0 数值最好（如华贵辅助 Tier 0 / 1 / 2 三档），与 <see cref="Skill.TierTexts"/> 一一对应。
/// </summary>
public sealed class SkillTierText
{
    public SkillTierText(int tier, string text)
    {
        if (tier < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tier), tier, "Tier 档位不能为负数。");
        }

        Tier = tier;
        Text = text?.Trim() ?? string.Empty;
    }

    /// <summary>Tier 档位（0 最好）。</summary>
    public int Tier { get; }

    /// <summary>该档位的效果文本（纯文本，换行符为 \n）。</summary>
    public string Text { get; }
}

/// <summary>技能在某一级的数据：该等级的完整描述文本 + 可选的伤害倍率摘要。</summary>
public sealed class SkillLevel
{
    public SkillLevel(int level, string text, string? damageSummary = null)
    {
        if (level < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "技能等级必须大于等于 1。");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"技能 {level} 级的描述不能为空。", nameof(text));
        }

        Level = level;
        Text = text;
        DamageSummary = string.IsNullOrWhiteSpace(damageSummary) ? null : damageSummary.Trim();
    }

    /// <summary>技能等级（从 1 开始）。</summary>
    public int Level { get; }

    /// <summary>该等级的技能描述（纯文本，换行符为 \n；段落之间以空行分隔）。</summary>
    public string Text { get; }

    /// <summary>tlidb「damage_effective」栏位文本（如「伤害倍率 130%」）；没有该栏位时为 null。</summary>
    public string? DamageSummary { get; }

    /// <summary>是否有伤害倍率摘要。</summary>
    public bool HasDamageSummary => DamageSummary is not null;
}

/// <summary>
/// 一个技能（主动 / 辅助 / 被动），数据来自 tlidb 三个技能列表页与各技能详情页
/// （由 <c>tools/fetch_tlidb_skills.py</c> 生成 <c>Data/skills.json</c>）。
/// <para>
/// 标签（<see cref="Tags"/>）= 页面原文原生标签（保持页面顺序）+ 类型标签（主动 / 辅助 / 被动，见 <see cref="SkillRules.TagName"/>），
/// 每个技能必定带有自己的类型标签且只出现一次。
/// </para>
/// <para>
/// 等级数据（<see cref="Levels"/>）：主动技能 1 ~ 21 级，辅助 / 被动技能 1 ~ 40 级，连续无缺级；
/// 页面上没有「成长」表的固定描述技能（主动 11 个、普通辅助 3 个以及全部 313 个华贵 / 崇高专属辅助）的
/// <see cref="Levels"/> 为空，说明保存在 <see cref="SimpleText"/> / <see cref="DetailsText"/> 中。
/// 辅助技能还可带 TLI 实测的兼容规则（<see cref="GameTags"/> / <see cref="SupportNeeds"/> /
/// <see cref="SupportExcludes"/>），由 <see cref="SkillSupportRules"/> 判断可辅助的主动 / 被动技能。
/// </para>
/// </summary>
public sealed class Skill
{
    private readonly Dictionary<int, SkillLevel> _levelsByNumber;

    private static readonly TimeSpan SpecialTextRegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>专属辅助基础文本里的「被辅助技能（召唤的召唤物）额外 +N% 伤害」行：数值按等级 × 4% 重写。</summary>
    private static readonly Regex SpecialBaseDamageLineRegex = new(
        @"^(?<prefix>被辅助技能(?:召唤的召唤物)?额外)\s*[+-]?\d+(?:\.\d+)?\s*%\s*伤害$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        SpecialTextRegexTimeout);

    public Skill(
        string id,
        string name,
        SkillKind kind,
        IReadOnlyList<string> tags,
        string simpleText,
        string detailsText,
        string iconUrl = "",
        IReadOnlyList<SkillStat>? stats = null,
        IReadOnlyList<SkillLevel>? levels = null,
        string weaponRestriction = "",
        IReadOnlyList<string>? minionSkills = null,
        SkillSupportType supportType = SkillSupportType.Normal,
        IReadOnlyList<int>? gameTags = null,
        IReadOnlyList<IReadOnlyList<int>>? supportNeeds = null,
        IReadOnlyList<IReadOnlyList<int>>? supportExcludes = null,
        string boundSkillId = "",
        IReadOnlyList<SkillTierText>? tierTexts = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("技能 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("技能名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(simpleText))
        {
            throw new ArgumentException($"技能 {id} 缺少 Simple 描述。", nameof(simpleText));
        }

        string kindTag = SkillRules.TagName(kind);
        if (tags is null || tags.Count == 0)
        {
            throw new ArgumentException($"技能 {id} 必须至少包含类型标签「{kindTag}」。", nameof(tags));
        }

        var seenTags = new HashSet<string>(StringComparer.Ordinal);
        foreach (string tag in tags)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw new ArgumentException($"技能 {id} 的标签不能为空。", nameof(tags));
            }

            if (!seenTags.Add(tag))
            {
                throw new ArgumentException($"技能 {id} 的标签重复：{tag}", nameof(tags));
            }
        }

        if (!seenTags.Contains(kindTag))
        {
            throw new ArgumentException($"技能 {id} 的标签缺少类型标签「{kindTag}」。", nameof(tags));
        }

        var levelList = levels ?? Array.Empty<SkillLevel>();
        _levelsByNumber = new Dictionary<int, SkillLevel>(levelList.Count);
        int maxLevel = SkillRules.MaxLevel(kind);
        if (levelList.Count > 0)
        {
            if (levelList.Count != maxLevel)
            {
                throw new ArgumentException(
                    $"{kindTag}技能 {id} 的等级数据应为 1 ~ {maxLevel} 级共 {maxLevel} 条（或没有成长表时为空），实际 {levelList.Count} 条。",
                    nameof(levels));
            }

            for (int i = 0; i < levelList.Count; i++)
            {
                SkillLevel level = levelList[i] ?? throw new ArgumentException($"技能 {id} 的等级数据不能包含 null。", nameof(levels));
                if (level.Level != i + 1)
                {
                    throw new ArgumentException($"技能 {id} 的等级数据必须从 1 开始连续递增：第 {i + 1} 条为 {level.Level} 级。", nameof(levels));
                }

                _levelsByNumber.Add(level.Level, level);
            }
        }

        Id = id;
        Name = name;
        Kind = kind;
        Tags = tags;
        SimpleText = simpleText;
        DetailsText = detailsText ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        Stats = stats ?? Array.Empty<SkillStat>();
        Levels = levelList;
        WeaponRestriction = weaponRestriction ?? string.Empty;
        MinionSkills = minionSkills ?? Array.Empty<string>();
        if (supportType != SkillSupportType.Normal && kind != SkillKind.Support)
        {
            throw new ArgumentException($"只有辅助技能可以设置专属辅助类型（华贵 / 崇高），{id} 为{kindTag}技能。", nameof(supportType));
        }

        SupportType = supportType;
        GameTags = gameTags is null ? Array.Empty<int>() : gameTags.Distinct().ToList();
        SupportNeeds = CopyTagGroups(supportNeeds);
        SupportExcludes = CopyTagGroups(supportExcludes);
        BoundSkillId = boundSkillId ?? string.Empty;
        PrimaryAttributes = ParsePrimaryAttributes(Stats);
        var tiers = new List<SkillTierText>();
        if (tierTexts is not null)
        {
            foreach (SkillTierText tier in tierTexts)
            {
                if (tier is null || tier.Text.Length == 0)
                {
                    continue;
                }

                tiers.Add(tier);
            }
        }

        tiers.Sort((a, b) => a.Tier.CompareTo(b.Tier));
        TierTexts = tiers;
    }

    /// <summary>tlidb 页面 slug（如 <c>Leap_Attack</c>），三类技能之间全局唯一。</summary>
    public string Id { get; }

    /// <summary>技能名称（如「跃击」「散射」「狂猛」）。</summary>
    public string Name { get; }

    /// <summary>技能大类：主动 / 辅助 / 被动。</summary>
    public SkillKind Kind { get; }

    /// <summary>类型标签：主动 / 辅助 / 被动（每个技能的 <see cref="Tags"/> 都包含它）。</summary>
    public string KindTag => SkillRules.TagName(Kind);

    /// <summary>收录的等级上限：主动 21，普通辅助 / 被动 40；专属辅助（华贵 / 崇高）只有 Lv.1 ~ Lv.5。</summary>
    public int MaxLevel => IsSpecialSupport ? SkillRules.SpecialSupportMaxLevel : SkillRules.MaxLevel(Kind);

    /// <summary>页面上的原生标签（保持页面顺序）+ 类型标签（主动 / 辅助 / 被动）。</summary>
    public IReadOnlyList<string> Tags { get; }

    /// <summary>图标地址（tlidb CDN 的 128px 图标）。</summary>
    public string IconUrl { get; }

    /// <summary>
    /// 本地图标文件名（<c>Assets/Skills/</c> 下的 PNG，如 <c>Icon_Skill_Leapslam_128.png</c>）：
    /// 取 <see cref="IconUrl"/> 最后一段并把扩展名换成 <c>.png</c>；个别在 CDN 上缺失（403）的图标没有对应 PNG。
    /// </summary>
    public string IconFileName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(IconUrl))
            {
                return string.Empty;
            }

            string file = IconUrl;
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

    /// <summary>卡片「Simple」描述（满级数值的简写版；固定描述技能即其完整说明）。</summary>
    public string SimpleText { get; }

    /// <summary>卡片「Details」描述（结构化逐条说明；辅助技能页面没有 Details，为空字符串）。</summary>
    public string DetailsText { get; }

    /// <summary>卡片基础数值（按页面顺序：主属性 / 魔力消耗 / 施法速度 / 伤害倍率 / 冷却时间 / 魔力消耗倍率 / 魔力封印）。</summary>
    public IReadOnlyList<SkillStat> Stats { get; }

    /// <summary>主属性列表（由 <see cref="Stats"/> 的「主属性」行拆分，如「力量, 智慧」→ [力量, 智慧]）；没有该行时为空。</summary>
    public IReadOnlyList<string> PrimaryAttributes { get; }

    /// <summary>逐级数据：主动 1 ~ 21 级、辅助 / 被动 1 ~ 40 级；固定描述技能为空。</summary>
    public IReadOnlyList<SkillLevel> Levels { get; }

    /// <summary>是否有逐级成长数据（页面存在「成长」表）。</summary>
    public bool HasLevels => Levels.Count > 0;

    /// <summary>
    /// 专属辅助（华贵 / 崇高 / 触媒）的 Tier 档位效果文本（按 Tier 升序，0 最好）；普通技能为空。
    /// 这些技能页面「成长 /3」为 Tier / name 档位表，不映射 1 ~ 40 级。
    /// </summary>
    public IReadOnlyList<SkillTierText> TierTexts { get; }

    /// <summary>是否有 Tier 档位效果文本（华贵 / 崇高专属辅助与触媒）。</summary>
    public bool HasTierTexts => TierTexts.Count > 0;

    /// <summary>最低档（最差）Tier 号；没有档位文本时返回 0。</summary>
    public int MaxTier => TierTexts.Count > 0 ? TierTexts[^1].Tier : 0;

    /// <summary>默认档位（Tier 0，最好档）；没有档位文本时返回 0。</summary>
    public int DefaultTier => HasTierTexts ? TierTexts[0].Tier : 0;

    /// <summary>
    /// 取指定 Tier 档位的效果文本；没有该档位时回退到最接近的档位（夹到已有序号范围），无档位文本时返回 null。
    /// <paramref name="rollRatios"/> 为各数值区间的 roll 比例（0 = 下限，1 = 上限），为空时返回原文（含区间）。
    /// </summary>
    public string? TierTextAt(int tier, IReadOnlyList<double>? rollRatios = null)
    {
        if (TierTexts.Count == 0)
        {
            return null;
        }

        SkillTierText selected = TierTexts[0];
        foreach (SkillTierText item in TierTexts)
        {
            if (item.Tier == tier)
            {
                selected = item;
                break;
            }
        }

        if (selected.Tier != tier)
        {
            int clamped = Math.Clamp(tier, TierTexts[0].Tier, TierTexts[^1].Tier);
            int bestDistance = int.MaxValue;
            foreach (SkillTierText item in TierTexts)
            {
                int distance = Math.Abs(item.Tier - clamped);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    selected = item;
                }
            }
        }

        return rollRatios is { Count: > 0 } ? SkillTierRoll.Materialize(selected.Text, rollRatios) : selected.Text;
    }

    /// <summary>
    /// 组合文本：普通技能等同 <see cref="TextAt"/>；带 Tier 档位文本的专属辅助返回「基础描述 + 所选档位效果行」，
    /// 供辅助解析器按档位折算（华贵 / 崇高 / 触媒）；<paramref name="rollRatios"/> 按 roll 比例替换档位文本里的数值区间。
    /// </summary>
    public string EffectTextAt(int level, int tier, IReadOnlyList<double>? rollRatios = null)
    {
        string baseText = TextAt(level);
        string? tierText = TierTextAt(tier, rollRatios);
        if (string.IsNullOrEmpty(tierText) || baseText.Contains(tierText, StringComparison.Ordinal))
        {
            return baseText;
        }

        return baseText + "\n" + tierText;
    }

    /// <summary>武器限定说明（如「限定空手、剑、斧、锤、武杖、锡杖」）；没有时为空字符串。</summary>
    public string WeaponRestriction { get; }

    /// <summary>辅助技能类型：普通 / 华贵 / 崇高（非辅助技能固定为 Normal）。</summary>
    public SkillSupportType SupportType { get; }

    public bool IsMagnificentSupport => Kind == SkillKind.Support && SupportType == SkillSupportType.Magnificent;

    public bool IsNobleSupport => Kind == SkillKind.Support && SupportType == SkillSupportType.Noble;

    public bool IsSpecialSupport => IsMagnificentSupport || IsNobleSupport;

    /// <summary>TLI 游戏数值标签；用于辅助兼容规则。主动 / 被动技能有值，辅助可为空。</summary>
    public IReadOnlyList<int> GameTags { get; }

    /// <summary>
    /// 辅助可连接的需求标签组（OR 组，组内 AND；来自 TLI 实测数据）。
    /// 至少有一组全部标签被目标技能包含。</summary>
    public IReadOnlyList<IReadOnlyList<int>> SupportNeeds { get; }

    /// <summary>辅助连接的排除标签组（OR 组，组内 AND）：任一组全部命中则不可辅助。</summary>
    public IReadOnlyList<IReadOnlyList<int>> SupportExcludes { get; }

    /// <summary>
    /// 专属辅助（华贵 / 崇高）按名称前缀绑定的唯一目标技能 id；为空时使用标签需求组判断。
    /// 目标可能是主动技能，也可能是被动召唤技能（如「召唤雷霆之灵：辟雷（华贵）」绑定被动「召唤雷霆之灵」）。
    /// </summary>
    public string BoundSkillId { get; }

    public bool HasBoundSkill => BoundSkillId.Length > 0;

    /// <summary>召唤物技能名称（主动 / 被动召唤技能卡片上的「召唤物技能: A, B」）；没有时为空。</summary>
    public IReadOnlyList<string> MinionSkills { get; }

    /// <summary>是否带有某个标签（精确匹配，区分大小写）。</summary>
    public bool HasTag(string tag) => tag is not null && Tags.Contains(tag, StringComparer.Ordinal);

    /// <summary>是否带「法术」标签；法术技能永远没有武器类别限制（再次出现判定为官方失误）。</summary>
    public bool IsSpellSkill => HasTag("法术");

    private static IReadOnlyList<IReadOnlyList<int>> CopyTagGroups(IReadOnlyList<IReadOnlyList<int>>? groups)
    {
        if (groups is null || groups.Count == 0)
        {
            return Array.Empty<IReadOnlyList<int>>();
        }

        return groups
            .Where(g => g is not null && g.Count > 0)
            .Select(g => (IReadOnlyList<int>)g.Distinct().ToList())
            .ToList();
    }

    /// <summary>按名称取卡片数值（如 <c>Stat("伤害倍率")</c> → <c>228%</c>）；不存在时返回 null。</summary>
    public string? Stat(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        foreach (SkillStat stat in Stats)
        {
            if (string.Equals(stat.Label, label, StringComparison.Ordinal))
            {
                return stat.Value;
            }
        }

        return null;
    }

    /// <summary>取某一级的逐级数据（精确等级）；没有成长表或越界时返回 null。</summary>
    public SkillLevel? LevelAt(int level) => _levelsByNumber.TryGetValue(level, out SkillLevel? item) ? item : null;

    /// <summary>
    /// 取某一级的描述文本：有成长表时按等级取（越界自动夹到 1 ~ <see cref="MaxLevel"/>）；
    /// 没有成长表的固定描述技能直接返回 <see cref="DetailsText"/>（为空时回退 <see cref="SimpleText"/>）。
    /// </summary>
    public string TextAt(int level)
    {
        if (IsSpecialSupport)
        {
            return SpecialSupportTextAt(level);
        }

        if (!HasLevels)
        {
            return string.IsNullOrWhiteSpace(DetailsText) ? SimpleText : DetailsText;
        }

        int clamped = Math.Clamp(level, 1, MaxLevel);
        return _levelsByNumber[clamped].Text;
    }

    /// <summary>
    /// 专属辅助（华贵 / 崇高）基础文本：只有 Lv.1 ~ Lv.5，每级使「被辅助技能（召唤的召唤物）额外 +N% 伤害」行的数值 +4%
    /// （Lv.5 = +20%，与页面满级文本一致）；无该行的专属辅助（如寒冰传送：履冰）保持原文。
    /// </summary>
    private string SpecialSupportTextAt(int level)
    {
        string baseText = string.IsNullOrWhiteSpace(DetailsText) ? SimpleText : DetailsText;
        int clamped = Math.Clamp(level, SkillRules.SpecialSupportMinLevel, SkillRules.SpecialSupportMaxLevel);
        int percent = clamped * SkillRules.SpecialSupportExtraDamagePerLevel;
        string[] lines = baseText.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();
            Match match = SpecialBaseDamageLineRegex.Match(trimmed);
            if (match.Success)
            {
                lines[i] = $"{match.Groups["prefix"].Value} +{percent}% 伤害";
            }
        }

        return string.Join('\n', lines);
    }

    /// <summary>取某一级的伤害倍率摘要（如「伤害倍率 130%」）；没有成长表或该级没有摘要时返回 null。</summary>
    public string? DamageSummaryAt(int level)
    {
        if (!HasLevels)
        {
            return null;
        }

        int clamped = Math.Clamp(level, 1, MaxLevel);
        if (_levelsByNumber[clamped].DamageSummary is { } summary)
        {
            return summary;
        }

        // 主动技能 21 级在 tlidb 页面上没有 damage_effective 栏，伤害倍率与 20 级一致，向上回退最近的倍率摘要。
        for (int lv = clamped - 1; lv >= 1; lv--)
        {
            if (_levelsByNumber[lv].DamageSummary is { } fallback)
            {
                return fallback;
            }
        }

        return null;
    }

    private static IReadOnlyList<string> ParsePrimaryAttributes(IReadOnlyList<SkillStat> stats)
    {
        foreach (SkillStat stat in stats)
        {
            if (!string.Equals(stat.Label, "主属性", StringComparison.Ordinal))
            {
                continue;
            }

            return stat.Value
                .Split(new[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(s => s.Length > 0)
                .ToList();
        }

        return Array.Empty<string>();
    }
}
