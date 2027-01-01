using System.Linq;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 伤害幸运的最终生效状态（纯值，可跨线程传递）。
/// 伤害幸运 = 伤害随机值 roll 两次取较高值（对均匀分布区间 [下限, 上限]：期望 = 下限 + 2/3 × (上限 − 下限)）；
/// 伤害特别幸运 = roll 三次取最高值（期望 = 下限 + 3/4 × (上限 − 下限)）。
/// 来源分三类：配置项勾选、英雄特性（惩戒预言等）、词缀文本（装备 / 天赋 / 技能激发光环 / 神格 / 契灵 / 宿命 / 异度棱镜 / 追忆，
/// 以及当前所选主动技能与其挂载辅助技能文本）；外部来源授予时配置页对应复选框锁定勾选。
/// </summary>
public sealed class DamageLuckState
{
    private static readonly int[] NoRolls = { 1, 1, 1, 1, 1 };
    private static readonly IReadOnlyList<string> NoSources = Array.Empty<string>();

    public static DamageLuckState None { get; } = new(NoRolls, false, false, false, false, NoSources, NoSources, NoSources, NoSources);

    public DamageLuckState(
        IReadOnlyList<int> elementRolls,
        bool critLucky,
        bool isLuckyLocked,
        bool isSuperLuckyLocked,
        bool conditionalSuperLuckyActive,
        IReadOnlyList<string> luckySources,
        IReadOnlyList<string> superLuckySources,
        IReadOnlyList<string> conditionalSuperLuckySources,
        IReadOnlyList<string> critLuckySources)
    {
        ElementRolls = elementRolls;
        CritLucky = critLucky;
        IsLuckyLocked = isLuckyLocked;
        IsSuperLuckyLocked = isSuperLuckyLocked;
        ConditionalSuperLuckyActive = conditionalSuperLuckyActive;
        LuckySources = luckySources;
        SuperLuckySources = superLuckySources;
        ConditionalSuperLuckySources = conditionalSuperLuckySources;
        CritLuckySources = critLuckySources;
    }

    /// <summary>五个基础点伤元素各自的 roll 次数（1 = 均值，2 = 伤害幸运，3 = 伤害特别幸运），索引同 <see cref="BasicFlatElements"/>。</summary>
    public IReadOnlyList<int> ElementRolls { get; }

    /// <summary>是否存在「暴击幸运」：暴击率按两次判定取高 1 − (1 − p)^2 折算。</summary>
    public bool CritLucky { get; }

    /// <summary>外部来源（特性 / 词缀 / 技能文本）是否授予伤害幸运（配置页「伤害幸运」锁定勾选）。</summary>
    public bool IsLuckyLocked { get; }

    /// <summary>外部来源是否授予伤害特别幸运（配置页「伤害特别幸运」锁定勾选；含「拥有伤害幸运时使击中伤害非常幸运」在满足条件时生效）。</summary>
    public bool IsSuperLuckyLocked { get; }

    /// <summary>条件型特别幸运（如「拥有伤害幸运时…使击中伤害非常幸运」）当前是否已满足「拥有伤害幸运」并生效。</summary>
    public bool ConditionalSuperLuckyActive { get; }

    public IReadOnlyList<string> LuckySources { get; }

    public IReadOnlyList<string> SuperLuckySources { get; }

    public IReadOnlyList<string> ConditionalSuperLuckySources { get; }

    public IReadOnlyList<string> CritLuckySources { get; }

    public int RollsFor(int element)
        => element >= 0 && element < ElementRolls.Count ? ElementRolls[element] : 1;

    /// <summary>各元素中最大的 roll 次数（1 / 2 / 3）。</summary>
    public int MaxRolls
    {
        get
        {
            int max = 1;
            for (int i = 0; i < ElementRolls.Count; i++)
            {
                if (ElementRolls[i] > max)
                {
                    max = ElementRolls[i];
                }
            }

            return max;
        }
    }

    /// <summary>是否至少有一个元素按幸运口径（roll ≥ 2）计算。</summary>
    public bool HasAnyLucky => MaxRolls >= 2;

    /// <summary>是否至少有一个元素按特别幸运口径（roll = 3）计算。</summary>
    public bool HasSuperLucky => MaxRolls >= 3;

    /// <summary>各元素 roll 次数文本（如「物理 1 / 火焰 1 / 冰霜 1 / 闪电 2 / 腐蚀 1」）。</summary>
    public string DescribeRolls()
    {
        var parts = new List<string>(BasicFlatElements.Count);
        for (int i = 0; i < BasicFlatElements.Count && i < ElementRolls.Count; i++)
        {
            parts.Add($"{BasicFlatElements.Names[i]} {ElementRolls[i]} 次");
        }

        return string.Join(" / ", parts);
    }
}

/// <summary>
/// 伤害幸运 / 伤害特别幸运 / 暴击幸运的来源解析器：扫描英雄特性与词缀列表文本，并叠加配置项勾选，得到
/// <see cref="DamageLuckState"/>。识别规则：
/// <list type="bullet">
///   <item>伤害幸运：含「伤害幸运」的文本（「闪电伤害幸运」等元素前缀仅作用于对应元素；「你与召唤物伤害幸运」对自身生效；
///     纯「召唤物…」归属不生效）；含「非常幸运 / 特别幸运 / 超级幸运」的文本为 roll 3 次（特别幸运）。</item>
///   <item>「拥有伤害幸运时…使击中伤害非常幸运」为条件型特别幸运：仅在已拥有伤害幸运（配置勾选或任意幸运来源）时生效。</item>
///   <item>暴击幸运：含「暴击幸运」的文本（按 / ， ； 分句，纯召唤物 / 魔灵归属句跳过）→ 暴击率按 roll 2 次取高折算；「格挡幸运」暂不建模。</item>
///   <item>排除说明 / 受击 / 随机 / 共享类文本：「受到…」「影响」（如「也会影响被辅助技能…」「受伤害幸运影响」）「随机触发…」「友军…」不视为授予。</item>
/// </list>
/// </summary>
public static class DamageLuckResolver
{
    private const string CritLuckyKeyword = "暴击幸运";
    private const string BlockLuckyKeyword = "格挡幸运";
    private const string DamageLuckyKeyword = "伤害幸运";
    private const string ConditionHasLuckyKeyword = "拥有伤害幸运";

    /// <summary>伤害随机区间 [lo, hi] roll <paramref name="rolls"/> 次取最高值的期望（均匀分布）：lo + (hi − lo) × rolls / (rolls + 1)；rolls = 1 时即均值。</summary>
    public static double ExpectedMax(double lo, double hi, int rolls)
    {
        if (hi < lo)
        {
            (lo, hi) = (hi, lo);
        }

        int n = Math.Max(1, rolls);
        return lo + (hi - lo) * n / (n + 1.0);
    }

    /// <summary>暴击幸运折算：暴击率 p（小数）roll 两次取较高值后的等效暴击率 1 − (1 − p)^2；p 以百分点（0 ~ 100）返回。</summary>
    public static double ApplyCritLuckyPercent(double critChancePercent)
    {
        double p = Math.Clamp(critChancePercent / 100.0, 0.0, 1.0);
        double q = 1.0 - p;
        double lucky = 1.0 - q * q;
        return Math.Clamp(lucky * 100.0, 0.0, 100.0);
    }

    /// <summary>解析幸运状态（不读取 BuildState；供纯函数计算链使用）。</summary>
    /// <param name="list">词缀列表（英雄特性分组会被跳过，特性由 <paramref name="traits"/> 精确解析）。</param>
    /// <param name="traits">英雄特性解析结果（是否授予伤害幸运 / 特别幸运）。</param>
    /// <param name="configLucky">配置项「伤害幸运」是否勾选。</param>
    /// <param name="configSuperLucky">配置项「伤害特别幸运」是否勾选。</param>
    /// <param name="extraTextLines">额外扫描的文本（如当前所选主动技能与挂载辅助技能的效果文本）。</param>
    public static DamageLuckState Resolve(
        BuildAffixList? list,
        HeroTraitEffects? traits,
        bool configLucky,
        bool configSuperLucky,
        IEnumerable<string>? extraTextLines = null)
    {
        var builder = new GrantsBuilder();

        if (traits is { GrantsDamageLucky: true })
        {
            builder.AddLuckyAll(traits.DamageLuckySource ?? "英雄特性：伤害幸运");
        }

        if (traits is { GrantsDamageSuperLucky: true })
        {
            builder.AddSuperAll(traits.DamageSuperLuckySource ?? "英雄特性：伤害特别幸运");
        }

        if (list is not null)
        {
            foreach (BuildAffixGroup group in list.Groups)
            {
                if (BuildAffixListBuilder.IsHeroTraitGroup(group))
                {
                    continue;
                }

                string owner = string.IsNullOrWhiteSpace(group.ItemTitle) ? group.SourceTab : group.ItemTitle;
                foreach (BuildAffixLine line in group.Lines)
                {
                    if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                    {
                        continue;
                    }

                    if (line.EffectiveCalculationText.Contains("随机触发", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (string rawLine in line.EffectiveCalculationText.Split('\n'))
                    {
                        builder.ScanLine(rawLine, owner);
                    }
                }
            }
        }

        if (extraTextLines is not null)
        {
            foreach (string text in extraTextLines)
            {
                if (string.IsNullOrWhiteSpace(text) || text.Contains("随机触发", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (string rawLine in text.Split('\n'))
                {
                    builder.ScanLine(rawLine, "当前技能");
                }
            }
        }

        return builder.Build(configLucky, configSuperLucky);
    }

    /// <summary>从配置项与当前构建收集幸运状态（含当前所选主动技能及其挂载辅助技能文本）。</summary>
    public static DamageLuckState ResolveForState(BuildState state, BuildAffixList list, HeroTraitEffects? traits)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(list);
        return Resolve(
            list,
            traits,
            state.IsDamageLuckyEnabled,
            state.IsDamageSuperLuckyEnabled,
            CollectExtraTextLines(state, list));
    }

    /// <summary>
    /// 收集当前计算所选主动技能与挂载辅助技能在当前实际等级（面板等级 + 词缀「+N XX技能等级」加成）下的效果文本（供幸运来源识别）。
    /// 未传入词缀列表时按面板等级取文本。
    /// </summary>
    public static IReadOnlyList<string> CollectExtraTextLines(BuildState state, BuildAffixList? list = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.SelectedCalculatorSkillId is not { } skillId || state.SelectedCalculatorSkillRow < 0)
        {
            return Array.Empty<string>();
        }

        if (SkillDatabase.Default.Find(skillId) is not { } skill)
        {
            return Array.Empty<string>();
        }

        IReadOnlyList<SkillLevelBonusSource> sources = SkillLevelResolver.CollectSources(list);
        var texts = new List<string>();
        int row = state.SelectedCalculatorSkillRow;
        bool isPassive = state.SelectedCalculatorSkillIsPassive;
        int level = SkillLevelResolver.Resolve(skill, state.Skills.GetSkillLevel(isPassive, row), allSources: sources, isCoreSkill: !isPassive && row == 0).EffectiveLevel;
        texts.Add(skill.TextAt(level));
        var pageSupports = new List<(Skill Support, int Level)>();
        for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
        {
            string? supportId = state.Skills.GetSupport(isPassive, row, slot);
            if (supportId is not null && SkillDatabase.Default.Find(supportId) is { } support)
            {
                int supportLevel = SkillLevelResolver.Resolve(
                    support, state.Skills.GetSupportLevel(isPassive, row, slot), allSources: sources).EffectiveLevel;
                pageSupports.Add((support, supportLevel));
            }
        }

        // 有效辅助视图（技能页辅助 ∪ 词缀授予辅助，同名取等级高者）
        foreach (EffectiveSupport entry in EffectiveSupportResolver.ResolveForSkill(list, pageSupports, skill, row, isPassive))
        {
            texts.Add(entry.Support.TextAt(Math.Max(1, entry.Level)));
        }

        return texts;
    }

    private static int ScopedElement(string text)
    {
        if (text.Contains("物理伤害幸运", StringComparison.Ordinal)) return BasicFlatElements.Physical;
        if (text.Contains("火焰伤害幸运", StringComparison.Ordinal)) return BasicFlatElements.Fire;
        if (text.Contains("冰冷伤害幸运", StringComparison.Ordinal) || text.Contains("冰霜伤害幸运", StringComparison.Ordinal)) return BasicFlatElements.Cold;
        if (text.Contains("闪电伤害幸运", StringComparison.Ordinal)) return BasicFlatElements.Lightning;
        if (text.Contains("腐蚀伤害幸运", StringComparison.Ordinal)) return BasicFlatElements.Erosion;
        return -1;
    }

    private sealed class GrantsBuilder
    {
        private readonly int[] _rolls = { 1, 1, 1, 1, 1 };
        private readonly List<string> _luckySources = new();
        private readonly List<string> _superSources = new();
        private readonly List<string> _conditionalSuperSources = new();
        private readonly List<string> _critSources = new();

        public void AddLuckyAll(string source)
        {
            for (int i = 0; i < _rolls.Length; i++)
            {
                if (_rolls[i] < 2)
                {
                    _rolls[i] = 2;
                }
            }

            _luckySources.Add(source);
        }

        public void AddSuperAll(string source)
        {
            for (int i = 0; i < _rolls.Length; i++)
            {
                _rolls[i] = 3;
            }

            _superSources.Add(source);
        }

        public void ScanLine(string rawLine, string owner)
        {
            string text = rawLine.Trim();
            if (text.Length == 0 || !text.Contains("幸运", StringComparison.Ordinal))
            {
                return;
            }

            // 受到的伤害幸运加成 / 交互说明（「…也会影响…」「受伤害幸运影响」）/ 随机触发 / 友军共享 不视为自身伤害幸运来源
            if (text.Contains("受到", StringComparison.Ordinal)
                || text.Contains("影响", StringComparison.Ordinal)
                || text.Contains("随机触发", StringComparison.Ordinal)
                || text.Contains("友军", StringComparison.Ordinal))
            {
                return;
            }

            string label = $"{owner}：{Shorten(text)}";

            if (text.Contains(CritLuckyKeyword, StringComparison.Ordinal) && !text.Contains(DamageLuckyKeyword, StringComparison.Ordinal))
            {
                if (GrantsSelfCritLucky(text))
                {
                    _critSources.Add(label);
                }

                return;
            }

            if (text.Contains(BlockLuckyKeyword, StringComparison.Ordinal) && !text.Contains(DamageLuckyKeyword, StringComparison.Ordinal))
            {
                return;
            }

            bool isConditionalSuper = text.Contains(ConditionHasLuckyKeyword, StringComparison.Ordinal);
            bool isSuper = text.Contains("非常幸运", StringComparison.Ordinal)
                || text.Contains("特别幸运", StringComparison.Ordinal)
                || text.Contains("超级幸运", StringComparison.Ordinal);

            if (isSuper)
            {
                if (IsMinionOnly(text))
                {
                    return;
                }

                if (isConditionalSuper)
                {
                    _conditionalSuperSources.Add(label);
                }
                else
                {
                    AddSuperAll(label);
                }

                return;
            }

            if (!text.Contains(DamageLuckyKeyword, StringComparison.Ordinal))
            {
                return;
            }

            // 「拥有伤害幸运时…」是条件说明，本身不是授予；纯召唤物归属不作用于自身
            if (isConditionalSuper || IsMinionOnly(text))
            {
                return;
            }

            int elem = ScopedElement(text);
            if (elem >= 0)
            {
                if (_rolls[elem] < 2)
                {
                    _rolls[elem] = 2;
                }

                _luckySources.Add($"{label}（仅{BasicFlatElements.Names[elem]}）");
            }
            else
            {
                AddLuckyAll(label);
            }
        }

        public DamageLuckState Build(bool configLucky, bool configSuperLucky)
        {
            bool directSuper = _superSources.Count > 0;
            bool anyGrantLucky = false;
            for (int i = 0; i < _rolls.Length; i++)
            {
                if (_rolls[i] >= 2)
                {
                    anyGrantLucky = true;
                }
            }

            // 条件型特别幸运：需已拥有伤害幸运（配置勾选普通 / 特别幸运，或任意外部幸运来源）
            bool conditionalActive = _conditionalSuperSources.Count > 0
                && (configLucky || configSuperLucky || anyGrantLucky);

            var effective = new int[BasicFlatElements.Count];
            for (int i = 0; i < effective.Length; i++)
            {
                int rolls = i < _rolls.Length ? _rolls[i] : 1;
                if (configLucky && rolls < 2)
                {
                    rolls = 2;
                }

                if (configSuperLucky)
                {
                    rolls = Math.Max(rolls, 3);
                }

                if (conditionalActive)
                {
                    rolls = 3;
                }

                effective[i] = Math.Clamp(rolls, 1, 3);
            }

            var superSources = new List<string>(_superSources);
            if (conditionalActive)
            {
                superSources.AddRange(_conditionalSuperSources);
            }

            bool luckyLocked = _luckySources.Count > 0;
            bool superLocked = directSuper || conditionalActive;

            return new DamageLuckState(
                effective,
                critLucky: _critSources.Count > 0,
                isLuckyLocked: luckyLocked,
                isSuperLuckyLocked: superLocked,
                conditionalSuperLuckyActive: conditionalActive,
                _luckySources,
                superSources,
                _conditionalSuperSources,
                _critSources);
        }

        private static bool IsMinionOnly(string text)
            => text.Contains("召唤物", StringComparison.Ordinal) && !text.Contains("你与", StringComparison.Ordinal);

        /// <summary>
        /// 判断文本是否授予自身「暴击幸运」：按 / ， ； 分句后逐句检查，跳过纯召唤物（魔灵）归属的句子
        /// （如复合行「暴击幸运 / 召唤物暴击幸运 / #% 暴击值 / #% 召唤物暴击值」中自身暴击幸运仍应生效）。
        /// </summary>
        private static bool GrantsSelfCritLucky(string text)
        {
            foreach (string rawToken in text.Split('/', '，', ',', '；', ';'))
            {
                string token = rawToken.Trim();
                if (token.Length == 0
                    || !token.Contains(CritLuckyKeyword, StringComparison.Ordinal)
                    || token.Contains(DamageLuckyKeyword, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!token.Contains("召唤物", StringComparison.Ordinal) && !token.Contains("魔灵", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string Shorten(string text)
            => text.Length <= 48 ? text : text[..48] + "…";
    }
}
