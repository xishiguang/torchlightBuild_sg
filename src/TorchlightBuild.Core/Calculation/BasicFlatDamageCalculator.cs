using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>基础点伤五元素索引（与计算页「基础物理/火焰/冰霜/闪电/腐蚀点伤」5 行一一对应）。</summary>
public static class BasicFlatElements
{
    public const int Physical = 0;
    public const int Fire = 1;
    public const int Cold = 2;
    public const int Lightning = 3;
    public const int Erosion = 4;

    public const int Count = 5;

    public static readonly string[] Names = { "物理", "火焰", "冰霜", "闪电", "腐蚀" };
    public static readonly string[] RowNames = { "基础物理伤害", "基础火焰伤害", "基础冰霜伤害", "基础闪电伤害", "基础腐蚀伤害" };
    public static readonly string[] AccentHexes = { "#C9D4E6", "#FF7A45", "#58C6FF", "#E8C34A", "#C478F2" };

    public static int FromLabel(string label)
    {
        if (label.Contains("物理", StringComparison.Ordinal)) return Physical;
        if (label.Contains("火焰", StringComparison.Ordinal)) return Fire;
        if (label.Contains("冰冷", StringComparison.Ordinal) || label.Contains("冰霜", StringComparison.Ordinal)) return Cold;
        if (label.Contains("闪电", StringComparison.Ordinal)) return Lightning;
        if (label.Contains("腐蚀", StringComparison.Ordinal)) return Erosion;
        return -1;
    }
}

/// <summary>基础点伤明细中非词缀列表来源（技能描述 / 武器局部词缀）的展示行。</summary>
public sealed record BasicFlatSourceRow(
    string SourceTab,
    string ItemTitle,
    string SlotLabel,
    string KindLabel,
    string Text,
    string RightText);

/// <summary>五类基础点伤中单个元素的计算与明细结果。</summary>
public sealed record BasicFlatElementResult(
    int Index,
    string Name,
    string RowName,
    string AccentHex,
    double PanelOrWeaponBase,
    double AddedFlatMean,
    double PreConversionValue,
    double ConversionIn,
    double ConversionOut,
    double FinalValue,
    double FromPhysicalConverted,
    double ElementIncreasePercent,
    double BonusAppliedReferenceValue,
    IReadOnlyList<string> IncomingBonusNotes,
    IReadOnlyList<BasicFlatSourceRow> SourceRows,
    IReadOnlyList<StatAffixContribution> Contributions)
{
    /// <summary>行显示值非 0（结果不为 0 才显示该行；勾选显示无关属性也不强制显示 0 点伤行）。</summary>
    public bool HasValue => Math.Abs(FinalValue) > 1e-9;
}

/// <summary>
/// 五类基础点伤结果：法术取「技能面板基础点伤 + 法术附加点伤 × 伤害倍率」；
/// 攻击取「（武器基础伤害 + 攻击附加点伤）× 技能面板伤害倍率」；再做一次输出伤害转化（不含「受到」）。
/// 召唤物技能（「造成 N% 基础伤害的 X 伤害」，如烈焰挥舞 / 压制重击）以召唤物基础伤害（Minion 表 damage）替换武器基础 / 面板区间：
/// 攻击 =（召唤物基础伤害 + 攻击附加点伤）× 倍率，法术 = 召唤物基础伤害 × 倍率 + 法术附加点伤 × 倍率。
/// </summary>
public sealed record BasicFlatDamageResult(
    bool? IsAttackSkill,
    string? SkillName,
    int SkillLevel,
    double Multiplier,
    string PanelSourceLine,
    string WeaponName,
    IReadOnlyList<BasicFlatElementResult> Elements,
    DamageLuckState? Luck = null,
    string? ModeNote = null,
    bool UsesSummonBase = false,
    string? SummonBaseNote = null)
{
    public IReadOnlyList<BasicFlatElementResult> VisibleElements => Elements.Where(e => e.HasValue).ToList();
}

/// <summary>
/// 「计算」页输出分类「基础点伤」5 行计算器（纯基础点伤均值，不乘普通增伤%）。
/// <para>口径：</para>
/// <list type="bullet">
///   <item>法术技能（标签不含「攻击」）：技能面板基础点伤取当前等级技能描述首条固定数值击中区间（如 <c>造成 498-831 法术物理伤害</c>）的均值，归入对应元素；法术附加点伤 = 非局部、非召唤的「法术附加」+「攻击和法术附加」词缀均值合计；最终 = 面板基础点伤 + 附加点伤 × 面板伤害倍率。</item>
///   <item>攻击技能（标签含「攻击」）：武器取武器1（为武器类装备），武器1无武器时回退武器2；武器基础伤害 =（基底固有物理伤害 + 武器「该装备附加」局部物理均值）× max(0, 1 + 局部该装备物理%合计) + 武器「该装备附加」局部非物理均值；攻击附加点伤 = 「攻击附加」+「攻击和法术附加」均值合计；各元素 =（武器该元素基础伤害 + 攻击附加该元素点伤）× 伤害倍率。</item>
///   <item>伤害倍率优先取 <see cref="Skill.DamageSummaryAt"/>（随技能等级变化，含 21 级回退），缺失回退 <c>Stat("伤害倍率")</c>，再缺失取描述行「造成 N% 基础伤害」的 N%，再缺失为 100%。</item>
///   <item>召唤物技能（描述含「造成 N% 基础伤害的（攻击|法术）X 伤害」，魔灵 / 模组召唤物技能，2027-01-01 第八批）：攻击类以召唤物基础伤害（Minion 表 damage 列）替换武器基础伤害，法术类以「召唤物基础伤害 × N%」作为技能面板基础点伤，见 <see cref="SummonSkillDamageResolver"/>。</item>
///   <item>输出转化只统计词缀列表中不含「受到」的「X% 物理/元素伤害转化为…伤害」及所选技能描述自身的转换行（「该技能…」「全部…」）；排除召唤物/魔灵/智械/宠物/哨卫与被辅助技能归属；同一源元素比例相加、超过 100% 等比缩放，只转换一次不连锁。</item>
///   <item>转换后点伤同时享受来源元素与本元素普通伤害加成：明细提供参考加成后点伤 = Σ贡献份额 × (1 + (来源增伤% + 目标增伤% 或 本元素增伤%)/100)，增伤排除「受到」「转化」与「额外」词缀。</item>
/// </list>
/// </summary>
public static class BasicFlatDamageCalculator
{
    private const string NumToken = @"(?:\d+(?:\.\d+)?|\(\s*\d+(?:\.\d+)?\s*[-–~]\s*\d+(?:\.\d+)?\s*\))";
    private const string SignedNumToken = @"(?:[+-]?\d+(?:\.\d+)?|[+-]?\s*\(\s*[+-]?\d+(?:\.\d+)?\s*[-–~]\s*[+-]?\d+(?:\.\d+)?\s*\))";
    private const string ElemAlternation = @"(?:物理|火焰|冰冷|冰霜|闪电|腐蚀)";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>「附加 N% 副手武器伤害至主手武器最终伤害」（含传奇「合力」词条）。</summary>
    private static readonly Regex OffhandToMainWeaponRegex = new(
        @"附加\s*(?<pct>" + NumToken + @")\s*%\s*副手武器伤害至主手武器最终伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AffixFlatPattern = new(
        @"(?<scope>攻击和法术附加|攻击与法术附加|法术附加|攻击附加)\s*(?<r1>" + NumToken + @")\s*[-–~]\s*(?<r2>" + NumToken + @")\s*点?\s*(?<elem>" + ElemAlternation + @")伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>扩展附加点伤：主手武器附加 / 属性阈值或每 N 点属性附加 / 多元素「法术附加」。</summary>
    private static readonly Regex ExtendedFlatPattern = new(
        @"(?:(?<every>每\s*(?<step>\d+(?:\.\d+)?)\s*点(?<attr1>力量|敏捷|智慧|智力)[，,]\s*)|(?<atleast>至少有\s*(?<threshold>\d+(?:\.\d+)?)\s*点(?<attr2>力量|敏捷|智慧|智力)时[，,]?\s*))?" +
        @"(?<![\u4e00-\u9fff])(?<scope>主手武器附加|攻击和法术附加|攻击与法术附加|攻击附加|法术附加|附加)\s*(?<r1>" + NumToken + @")\s*[-–~]\s*(?<r2>" + NumToken + @")\s*点\s*(?<elems>" + ElemAlternation + @"(?:[，,、\s和]+(?:物理|火焰|冰冷|冰霜|闪电|腐蚀))*)\s*伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>属性条件前缀（「至少有 N 点智慧时，」「每 N 点力量，」）：位于附加点伤之前，用于区分「通用附加」与「属性阈值附加」。</summary>
    private static readonly Regex AttributeConditionPrefixRegex = new(
        @"(?:至少有\s*\d+(?:\.\d+)?\s*点(?:力量|敏捷|智慧|智力)时|每\s*\d+(?:\.\d+)?\s*点(?:力量|敏捷|智慧|智力))[，,]?\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex InherentWeaponPhysicalPattern = new(
        @"^\s*(?<lo>\d+(?:\.\d+)?)\s*[-–~]\s*(?<hi>\d+(?:\.\d+)?)\s*物理伤害\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LocalWeaponFlatPattern = new(
        @"该装备附加\s*(?<r1>" + NumToken + @")\s*[-–~]\s*(?<r2>" + NumToken + @")\s*点\s*(?<elem>" + ElemAlternation + @")伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LocalWeaponPhysPercentPattern = new(
        @"(?<num>" + SignedNumToken + @")\s*%\s*该装备物理伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LocalWeaponElementPercentPattern = new(
        @"(?<num>" + SignedNumToken + @")\s*%\s*该装备元素伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LocalWeaponElementFlatPattern = new(
        @"该装备附加\s*(?<r1>" + NumToken + @")\s*[-–~]\s*(?<r2>" + NumToken + @")\s*点\s*元素伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex SkillPanelFlatPattern = new(
        @"造成\s*(?<lo>\d+(?:\.\d+)?)\s*[-–~]\s*(?<hi>\d+(?:\.\d+)?)\s*点?\s*(?:法术)?(?<elem>" + ElemAlternation + @")伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MultiplierPercentPattern = new(
        @"([+-]?\d+(?:\.\d+)?)\s*%", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「造成 N% 基础伤害的…」：召唤物技能（魔灵 / 模组召唤物）的伤害倍率行（如烈焰暴燃无「伤害倍率」栏）。</summary>
    private static readonly Regex BaseDamagePercentPattern = new(
        @"造成\s*(?<pct>\d+(?:\.\d+)?)\s*%\s*基础伤害", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ConversionPattern = new(
        @"(?<pct>" + SignedNumToken + @")\s*%\s*(?:的)?\s*(?<src>" + ElemAlternation + @")伤害\s*转化为\s*(?<dst>" + ElemAlternation + @")伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AllConversionPattern = new(
        @"全部\s*(?:的)?\s*(?<src>" + ElemAlternation + @")伤害\s*转化为\s*(?<dst>" + ElemAlternation + @")伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ElementBonusPattern = new(
        @"(?:(?<sign>[+-])\s*)?(?<num>" + NumToken + @")\s*%\s*(?<label>法术(?:物理|火焰|冰冷|冰霜|闪电|腐蚀|元素)伤害|物理伤害|火焰伤害|(?:冰冷|冰霜)伤害|闪电伤害|腐蚀伤害|元素伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly char[] ClauseSeparators = { '，', ',', '；', ';', '：', ':', '\n', '、' };

    private sealed record ConversionEntry(
        int Src, int Dst, double PctPerPoint, double Points, StatAffixContribution Contribution);

    private sealed record AddedPercentDamageEntry(
        int Src, int Dst, double Pct, int Points, BuildAffixGroup? Group, BuildAffixLine? Line, string Text, bool AppliesAttack, bool AppliesSpell);

    private static readonly Regex AddedPercentOfDamageRegex = new(
        @"附加\s*(?<pct>" + NumToken + @")\s*%\s*(?<src>物理|火焰|冰冷|冰霜|闪电|腐蚀|元素)伤害的(?<dst>(?:物理|火焰|冰冷|冰霜|闪电|腐蚀|元素)(?:[，,、和与](?:物理|火焰|冰冷|冰霜|闪电|腐蚀|元素))*?)伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static BasicFlatDamageResult Calculate(BuildState state, BuildAffixList list, Skill? selectedSkill, int skillLevel)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(list);

        AttackWeaponSnapshot? snapshot = AttackWeaponSnapshot.Capture(SelectAttackWeapon(state));
        BlessingSnapshot blessings = BlessingSnapshot.Capture(state);
        HeroTraitEffects traits = HeroTraitEffectBuilder.Build(HeroTraitSnapshot.Capture(state), list, blessings);
        DamageLuckState luck = DamageLuckResolver.ResolveForState(state, list, traits);
        return Calculate(list, selectedSkill, skillLevel, snapshot, luck, blessings: blessings, traitEffects: traits);
    }

    /// <summary>
    /// 不依赖可变 <see cref="BuildState"/> / <see cref="EquipmentInstance"/> 的纯函数重载，可在后台线程安全执行。
    /// <paramref name="luck"/> 为伤害幸运状态：为 <c>null</c> 或元素 roll 次数为 1 时区间取均值；roll 2 / 3 次时按取高期望计算。
    /// <paramref name="blessings"/> 为祝福快照：「每有 1 层 X 祝福，…」类附加点伤 / 元素伤害% / 转化按当前层数放大（带上限时取 min(层数, 上限)），
    /// 层数为 0 或阈值不满足的分段整段跳过；未勾选对应祝福时按原文本常驻计一次。
    /// </summary>
    public static BasicFlatDamageResult Calculate(
        BuildAffixList list, Skill? selectedSkill, int skillLevel, AttackWeaponSnapshot? weaponSnapshot,
        DamageLuckState? luck = null, AttackWeaponSnapshot? offhandWeaponSnapshot = null,
        BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null,
        double focusConvertedPhysicalFlat = 0,
        double strength = 0, double dexterity = 0, double intelligence = 0,
        bool? forceIsAttack = null,
        double modeMultiplier = 1.0, string? modeNote = null,
        double[]? supportAddedFlat = null,
        IReadOnlyList<IReadOnlyList<StatAffixContribution>>? supportAddedContributions = null,
        IReadOnlyList<SupportConversionEntry>? supportConversions = null)
    {
        ArgumentNullException.ThrowIfNull(list);

        BlessingCaps? blessingCaps = BlessingSegmentEvaluator.ResolveCaps(list, blessings, traitEffects);
        int RollsFor(int element) => luck?.RollsFor(element) ?? 1;

        bool? isAttack = forceIsAttack ?? (selectedSkill is not null ? OutputRowVisibility.IsAttackSkill(selectedSkill) : null);
        int level = selectedSkill is null ? Math.Max(1, skillLevel) : Math.Clamp(skillLevel, 1, selectedSkill.MaxLevel);
        // 技能模式倍率（2027-01-01）：连携平均 / 终结、破击模式等的等效倍率因子，直接乘入技能面板伤害倍率。
        double multiplier = selectedSkill is null ? 0.0 : ParseMultiplier(selectedSkill, level) * Math.Max(0.0, modeMultiplier);
        // 第八批（2027-01-01，用户口径）：召唤物技能（「造成 N% 基础伤害的 X 伤害」，魔灵 / 模组召唤物）
        // 的基础伤害取召唤物伤害表（Lv.20/21 = 300）× N%，而非武器基础伤害 / 法术面板固定区间。
        SummonSkillDamageInfo? summonInfo = selectedSkill is null
            ? null
            : SummonSkillDamageResolver.Resolve(
                selectedSkill, level,
                isAttack == true ? SummonSkillDamageResolver.AttackKind : SummonSkillDamageResolver.SpellKind);

        double[] addedAttack = new double[BasicFlatElements.Count];
        double[] addedSpell = new double[BasicFlatElements.Count];
        var addedContribsAttack = new List<StatAffixContribution>[BasicFlatElements.Count];
        var addedContribsSpell = new List<StatAffixContribution>[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            addedContribsAttack[i] = new List<StatAffixContribution>();
            addedContribsSpell[i] = new List<StatAffixContribution>();
        }

        if (focusConvertedPhysicalFlat > 0)
        {
            // 核心天赋「聚气凝神」：聚能祝福基础效果转换为攻击和法术附加物理点伤（每层 1% 最大魔力）。
            addedAttack[BasicFlatElements.Physical] += focusConvertedPhysicalFlat;
            addedSpell[BasicFlatElements.Physical] += focusConvertedPhysicalFlat;
            var c = new StatAffixContribution(
                "配置项", "核心天赋 · 聚气凝神", "核心天赋", "聚能祝福", $"{blessings?.FocusStacks ?? 0} 层",
                "聚气凝神", $"攻击和法术附加等同于每层 1% 最大魔力的物理伤害（{FormatNum(focusConvertedPhysicalFlat)} 点）",
                StatAffixContributionKind.BaseDamage, focusConvertedPhysicalFlat, 1, "聚气凝神");
            addedContribsAttack[BasicFlatElements.Physical].Add(c);
            addedContribsSpell[BasicFlatElements.Physical].Add(c);
        }

        var conversions = new List<ConversionEntry>();
        var addedPercentDamage = new List<AddedPercentDamageEntry>();
        // 冰焰特性：输出转化（焚冰继火 99% 冰冷→火焰、甜痛 99% 火焰→腐蚀）与附加百分比伤害（刺骨灼心 附加冰冷伤害 N% 的火焰伤害）。
        if (traitEffects?.Gemma is { } gemmaTrait)
        {
            foreach (GemmaConversion conv in gemmaTrait.Conversions)
            {
                if (conv.SourceElement < 0 || conv.TargetElement < 0 || conv.SourceElement == conv.TargetElement || conv.Percent <= 0) continue;
                conversions.Add(new ConversionEntry(conv.SourceElement, conv.TargetElement, 1.0, conv.Percent, conv.Contribution));
            }
            foreach (GemmaAddedPercentDamage added in gemmaTrait.AddedPercentDamages)
            {
                if (added.SourceElement < 0 || added.TargetElement < 0 || added.Percent <= 0) continue;
                addedPercentDamage.Add(new AddedPercentDamageEntry(
                    added.SourceElement, added.TargetElement, added.Percent, 1, null, null, added.Text,
                    AppliesAttack: true, AppliesSpell: true));
            }
        }
        var bonusContribs = new List<StatAffixContribution>[BasicFlatElements.Count];
        double[] elementIncPercent = new double[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            bonusContribs[i] = new List<StatAffixContribution>();
        }

        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group))
            {
                continue;
            }

            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                int points = PointsMultiplier(line.TierBadge);
                foreach (string rawLine in line.EffectiveCalculationText.Split('\n'))
                {
                    string text = rawLine.Trim();
                    if (text.Length == 0)
                    {
                        continue;
                    }

                    // 祝福层数条件：勾选对应祝福时，「每有 1 层 X 祝福」按当前层数放大（带上限取 min(层数, 上限)），0 层 / 阈值不满足整段跳过
                    int stackScale = 1;
                    if (blessingCaps is not null
                        && !BlessingSegmentEvaluator.TryEvaluate(text, blessings!, blessingCaps, out stackScale))
                    {
                        continue;
                    }

                    // 1) 附加点伤（法术附加 / 攻击附加 / 攻击和法术附加；不含「该装备」局部与「基础点燃」异常点伤）
                    foreach (Match m in AffixFlatPattern.Matches(text))
                    {
                        if (!IsCleanClause(text, m, checkThisSkillPrefix: false))
                        {
                            continue;
                        }

                        // 「至少有 N 点智慧时，附加 … 点冰冷伤害」「每 N 点属性，附加 …」统一交给 ExtendedFlatPattern 按属性阈值 / 每点属性折算，
                        // 避免同描述词缀（法术附加 / 通用附加）口径不一致（原先通用「附加」绕过阈值直接生效）。
                        if (AttributeConditionPrefixRegex.IsMatch(text[..m.Index]))
                        {
                            continue;
                        }

                        string scope = m.Groups["scope"].Value;
                        int elem = BasicFlatElements.FromLabel(m.Groups["elem"].Value);
                        if (elem < 0)
                        {
                            continue;
                        }

                        double mean = DamageLuckResolver.ExpectedMax(
                            ParseEndpointMean(m.Groups["r1"].Value), ParseEndpointMean(m.Groups["r2"].Value), RollsFor(elem)) * stackScale;
                        bool isSpellScope = scope == "法术附加";
                        bool isBothScope = scope is "攻击和法术附加" or "攻击与法术附加";
                        bool appliesSpell = isSpellScope || isBothScope;
                        bool appliesAttack = !isSpellScope;

                        if (appliesSpell)
                        {
                            addedSpell[elem] += mean * points;
                            addedContribsSpell[elem].Add(CreateContribution(
                                group, line, m.Groups["scope"].Value, text, StatAffixContributionKind.BaseDamage, mean, points));
                        }
                        if (appliesAttack)
                        {
                            addedAttack[elem] += mean * points;
                            addedContribsAttack[elem].Add(CreateContribution(
                                group, line, scope, text, StatAffixContributionKind.BaseDamage, mean, points));
                        }
                    }

                    // 1.5) 扩展附加点伤（主手武器附加 / 属性阈值与每 N 点属性附加 / 多元素法术附加）
                    foreach (Match m in ExtendedFlatPattern.Matches(text))
                    {
                        if (!IsCleanClause(text, m, checkThisSkillPrefix: false)) continue;
                        string scope = m.Groups["scope"].Value;
                        var elems = m.Groups["elems"].Value.Split(
                            new[] { '，', ',', '、', ' ', '和' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        bool hasAttrCondition = m.Groups["every"].Success || m.Groups["atleast"].Success;
                        if (!hasAttrCondition && elems.Length == 1
                            && scope is "法术附加" or "攻击附加" or "攻击和法术附加" or "攻击与法术附加")
                        {
                            continue; // 无属性条件的单元素附加已由 AffixFlatPattern 处理
                        }
                        double condScale = 1.0;
                        if (m.Groups["every"].Success)
                        {
                            double attr = AttributeValue(m.Groups["attr1"].Value, strength, dexterity, intelligence);
                            double step = ParseEndpointMean(m.Groups["step"].Value);
                            if (step <= 0) continue;
                            condScale = Math.Floor(Math.Max(0, attr) / step);
                        }
                        else if (m.Groups["atleast"].Success)
                        {
                            double attr = AttributeValue(m.Groups["attr2"].Value, strength, dexterity, intelligence);
                            double threshold = ParseEndpointMean(m.Groups["threshold"].Value);
                            if (attr < threshold) continue;
                        }
                        if (condScale <= 0) continue;
                        bool appliesSpell = scope is "法术附加" or "攻击和法术附加" or "攻击与法术附加" or "附加";
                        bool appliesAttack = scope is "主手武器附加" or "攻击附加" or "攻击和法术附加" or "攻击与法术附加" or "附加";
                        foreach (string elemToken in elems)
                        {
                            int elem = BasicFlatElements.FromLabel(elemToken);
                            if (elem < 0) continue;
                            double elemMean = DamageLuckResolver.ExpectedMax(
                                ParseEndpointMean(m.Groups["r1"].Value), ParseEndpointMean(m.Groups["r2"].Value), RollsFor(elem)) * stackScale * points * condScale;
                            if (appliesSpell)
                            {
                                addedSpell[elem] += elemMean;
                                addedContribsSpell[elem].Add(CreateContribution(
                                    group, line, scope, text, StatAffixContributionKind.BaseDamage, elemMean, 1));
                            }
                            if (appliesAttack)
                            {
                                addedAttack[elem] += elemMean;
                                addedContribsAttack[elem].Add(CreateContribution(
                                    group, line, scope, text, StatAffixContributionKind.BaseDamage, elemMean, 1));
                            }
                        }
                    }

                    // 2) 输出伤害转换（不含「受到」）
                    CollectConversions(group, line, text, points, allowThisSkillPrefix: false, conversions, stackScale);

                    // 2.5) 「附加 #% A伤害的B伤害」：根据 A 基础点伤生成 B 点伤（同时享受 A 与 B 增伤），召唤物归属跳过。
                    if (text.Contains("伤害的", StringComparison.Ordinal) && !ClauseBefore(text, 0).Contains("召唤物", StringComparison.Ordinal)
                        && !text.Contains("召唤物", StringComparison.Ordinal) && !text.Contains("魔灵", StringComparison.Ordinal))
                    {
                        foreach (Match m in AddedPercentOfDamageRegex.Matches(text))
                        {
                            double pct = ParseEndpointMean(m.Groups["pct"].Value) * stackScale;
                            if (pct == 0) continue;
                            string srcLabel = m.Groups["src"].Value;
                            bool srcIsAllElement = srcLabel == "元素";
                            int srcElem = srcIsAllElement ? -1 : BasicFlatElements.FromLabel(srcLabel);
                            if (!srcIsAllElement && srcElem < 0) continue;
                            foreach (string dstToken in m.Groups["dst"].Value.Split(new[] { '，', ',', '、', '和', '与' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                            {
                                int dstElem = BasicFlatElements.FromLabel(dstToken);
                                if (dstElem < 0) continue;
                                addedPercentDamage.Add(new AddedPercentDamageEntry(
                                    srcElem, dstElem, pct, points, group, line, text,
                                    AppliesAttack: true, AppliesSpell: true));
                            }
                        }
                    }

                    // 3) 元素普通伤害加成（供转换后双加成参考值）；「元素伤害」作用于火 / 冰 / 电
                    foreach (Match m in ElementBonusPattern.Matches(text))
                    {
                        if (!IsCleanClause(text, m, checkThisSkillPrefix: false)
                            || ExtraKeywordMatcher.IsExtra(text, m)
                            || ClauseBefore(text, m.Index).Contains("持续", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        double value = ParseSignedMean(m.Groups["num"].Value, m.Groups["sign"].Value) * stackScale;
                        if (value == 0)
                        {
                            continue;
                        }

                        string label = m.Groups["label"].Value;
                        if (label.StartsWith("法术", StringComparison.Ordinal))
                        {
                            if (isAttack == true) continue;
                            label = label[2..];
                        }
                        if (label == "元素伤害")
                        {
                            foreach (int elementIndex in new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning })
                            {
                                elementIncPercent[elementIndex] += value * points;
                                bonusContribs[elementIndex].Add(CreateContribution(
                                    group, line, "元素伤害加成",
                                    text, StatAffixContributionKind.Percent, value, points));
                            }

                            continue;
                        }

                        int elem = BasicFlatElements.FromLabel(label);
                        if (elem < 0)
                        {
                            continue;
                        }

                        elementIncPercent[elem] += value * points;
                        bonusContribs[elem].Add(CreateContribution(
                            group, line, elem == BasicFlatElements.Cold ? "冰冷伤害加成" : $"{BasicFlatElements.Names[elem]}伤害加成",
                            text, StatAffixContributionKind.Percent, value, points));
                    }
                }
            }
        }

        // 法术技能自身的转换（如「该技能 100% 物理伤害转化为冰冷伤害」「该技能全部物理伤害转化为火焰伤害」）
        double[] panelBase = new double[BasicFlatElements.Count];
        string panelSourceLine = string.Empty;
        int panelSourceElem = -1;
        double panelRangeLo = 0, panelRangeHi = 0;
        int panelRolls = 1;

        var summonBaseRows = new List<BasicFlatSourceRow>[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            summonBaseRows[i] = new List<BasicFlatSourceRow>();
        }

        if (selectedSkill is not null)
        {
            if (isAttack == false && summonInfo is not null)
            {
                // 第八批（2027-01-01）：召唤物法术技能面板基础点伤 = 召唤物基础伤害 × N%（「造成 N% 基础伤害的法术X伤害」）。
                panelBase[summonInfo.Element] = summonInfo.Value;
                panelSourceElem = summonInfo.Element;
                panelSourceLine = summonInfo.Line;
                summonBaseRows[summonInfo.Element].Add(new BasicFlatSourceRow(
                    "技能", $"{selectedSkill.Name} Lv.{level}", "技能描述", "召唤物基础伤害", summonInfo.Line,
                    $"召唤物基础 {FormatNum(summonInfo.BaseDamage)} × {FormatNum(summonInfo.Percent)}% = {FormatNum(summonInfo.Value)}"));
            }

            string skillText = selectedSkill.TextAt(level);
            foreach (string rawLine in skillText.Split('\n'))
            {
                string lineText = rawLine.Trim();
                if (lineText.Length == 0)
                {
                    continue;
                }

                if (isAttack == false && panelSourceElem < 0)
                {
                    Match pm = SkillPanelFlatPattern.Match(lineText);
                    if (pm.Success)
                    {
                        double lo = double.Parse(pm.Groups["lo"].Value, CultureInfo.InvariantCulture);
                        double hi = double.Parse(pm.Groups["hi"].Value, CultureInfo.InvariantCulture);
                        int elem = BasicFlatElements.FromLabel(pm.Groups["elem"].Value);
                        if (elem >= 0)
                        {
                            int rolls = RollsFor(elem);
                            panelBase[elem] = DamageLuckResolver.ExpectedMax(lo, hi, rolls);
                            panelSourceElem = elem;
                            panelSourceLine = lineText;
                            panelRangeLo = lo;
                            panelRangeHi = hi;
                            panelRolls = rolls;
                        }
                    }
                }

                CollectConversionsFromSkillText(selectedSkill, level, lineText, conversions);
            }
        }

        double[] weaponBase = new double[BasicFlatElements.Count];
        string weaponName = string.Empty;
        var weaponBaseRows = new List<BasicFlatSourceRow>[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            weaponBaseRows[i] = new List<BasicFlatSourceRow>();
        }

        if (isAttack == true && summonInfo is not null)
        {
            // 第八批（2027-01-01，用户口径「攻击类也改召唤物基础」）：召唤物攻击技能不再使用武器基础伤害，
            // 基础点伤 = 召唤物基础伤害（Minion 表 damage 列）；攻击附加点伤仍按既有口径乘倍率加入。
            weaponBase[summonInfo.Element] = summonInfo.BaseDamage;
            weaponName = summonInfo.SummonName;
            summonBaseRows[summonInfo.Element].Add(new BasicFlatSourceRow(
                "技能", $"{selectedSkill!.Name} Lv.{level}", "技能描述", "召唤物基础伤害", summonInfo.Line,
                $"召唤物基础 {FormatNum(summonInfo.BaseDamage)} × {FormatNum(summonInfo.Percent)}% = {FormatNum(summonInfo.Value)}"));
        }
        else if (isAttack == true && weaponSnapshot is not null)
        {
            ComputeWeaponBase(weaponSnapshot, weaponBase, weaponBaseRows, luck, out weaponName);
            if (offhandWeaponSnapshot is not null)
            {
                var offhandBase = new double[BasicFlatElements.Count];
                var offhandRows = new List<BasicFlatSourceRow>[BasicFlatElements.Count];
                for (int i = 0; i < BasicFlatElements.Count; i++)
                {
                    offhandRows[i] = new List<BasicFlatSourceRow>();
                }

                ComputeWeaponBase(offhandWeaponSnapshot, offhandBase, offhandRows, luck, out string offhandName);
                double offhandToMainPct = CollectOffhandToMainWeaponPercent(list);
                bool hasHeli = CoreTalentRules.HasCoreTalent(list, "合力");
                if (offhandToMainPct > 0 || hasHeli)
                {
                    // 核心天赋「合力」/ 传奇「附加 N% 副手武器伤害至主手武器最终伤害」：
                    // 双持时副手不参与攻击，主手最终点伤 + 副手基础伤害 × N%（默认 60%）；
                    // 该附加在主手局部「该装备」加成之后，不再被主手局部词缀放大。
                    double pct = offhandToMainPct > 0 ? offhandToMainPct : 60.0;
                    double ratio = pct / 100.0;
                    for (int i = 0; i < BasicFlatElements.Count; i++)
                    {
                        double bonus = offhandBase[i] * ratio;
                        if (bonus > 0)
                        {
                            weaponBase[i] += bonus;
                            weaponBaseRows[i].Add(new BasicFlatSourceRow(
                                hasHeli ? "核心天赋" : "传奇装备", hasHeli ? "合力" : "副手附加",
                                hasHeli ? "核心天赋" : "传奇词缀", "副手武器",
                                $"{offhandName} 基础伤害 × {FormatNum(pct)}%",
                                $"副手基础 {FormatNum(offhandBase[i])} × {FormatNum(pct)}% = {FormatNum(bonus)}"));
                        }
                    }

                    weaponName = $"{weaponName} + {offhandName}（副手 {FormatNum(pct)}%）";
                }
                else
                {
                    for (int i = 0; i < BasicFlatElements.Count; i++)
                    {
                        weaponBase[i] = (weaponBase[i] + offhandBase[i]) / 2.0;
                        weaponBaseRows[i].AddRange(offhandRows[i]);
                    }

                    // 双持轮流攻击：主副手各承担 50% 命中次数，每次命中基础点伤取两把武器平均值；
                    // 攻击频率由 AffixStatCalculator 按两把武器自身基础攻速的调和平均 × 2 修正（见 DualWieldAttackRules）。
                    weaponName = $"{weaponName} + {offhandName}（双持轮流平均）";
                }
            }
        }

        // 普通辅助技能的附加基础点伤（如「附加火焰伤害」「附加物理伤害」，区间取均值）与输出转化
        // （如「100% 物理伤害转化为火焰伤害」「附加 35% 物理伤害的火焰伤害」），仅作用于当前所选主技能。
        if (supportAddedFlat is not null)
        {
            for (int i = 0; i < BasicFlatElements.Count && i < supportAddedFlat.Length; i++)
            {
                double flat = supportAddedFlat[i];
                if (Math.Abs(flat) < 1e-9) continue;
                addedAttack[i] += flat;
                addedSpell[i] += flat;
                IReadOnlyList<StatAffixContribution>? srcContribs = supportAddedContributions is not null && i < supportAddedContributions.Count
                    ? supportAddedContributions[i] : null;
                if (srcContribs is not null)
                {
                    addedContribsAttack[i].AddRange(srcContribs);
                    addedContribsSpell[i].AddRange(srcContribs);
                }
            }
        }
        if (supportConversions is not null)
        {
            foreach (SupportConversionEntry entry in supportConversions)
            {
                if (entry.SourceElement < 0)
                {
                    int src = -1 - entry.SourceElement;
                    addedPercentDamage.Add(new AddedPercentDamageEntry(
                        src, entry.TargetElement, entry.Percent, 1, null, null, entry.Contribution.Text,
                        AppliesAttack: true, AppliesSpell: true));
                }
                else if (entry.SourceElement != entry.TargetElement && entry.Percent > 0)
                {
                    conversions.Add(new ConversionEntry(entry.SourceElement, entry.TargetElement, 1.0, entry.Percent, entry.Contribution));
                }
            }
        }

        var preConversion = new double[BasicFlatElements.Count];
        var addedMeans = new double[BasicFlatElements.Count];
        var baseParts = new double[BasicFlatElements.Count];
        var baseContribsUsed = new List<StatAffixContribution>[BasicFlatElements.Count];
        for (int i = 0; i < BasicFlatElements.Count; i++)
        {
            if (isAttack == true)
            {
                baseParts[i] = weaponBase[i];
                addedMeans[i] = addedAttack[i];
                preConversion[i] = (weaponBase[i] + addedAttack[i]) * multiplier;
                baseContribsUsed[i] = addedContribsAttack[i];
            }
            else
            {
                baseParts[i] = panelBase[i];
                addedMeans[i] = addedSpell[i];
                preConversion[i] = panelBase[i] + addedSpell[i] * multiplier;
                baseContribsUsed[i] = addedContribsSpell[i];
            }
            if (preConversion[i] < 0) preConversion[i] = 0;
        }

        // 「附加 #% A伤害的B伤害」：按 A 基础点伤 × 百分比生成 B 点伤，并记录额外享受 A 增伤的部分。
        double[] generatedBonusExtra = new double[BasicFlatElements.Count];
        foreach (AddedPercentDamageEntry entry in addedPercentDamage)
        {
            double srcBase;
            double srcInc;
            if (entry.Src >= 0)
            {
                srcBase = preConversion[entry.Src];
                srcInc = elementIncPercent[entry.Src];
            }
            else
            {
                int[] elems = { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning };
                srcBase = elems.Sum(e => preConversion[e]);
                srcInc = srcBase > 1e-12 ? elems.Sum(e => preConversion[e] * elementIncPercent[e]) / srcBase : 0;
            }
            double generated = srcBase * entry.Pct / 100.0;
            if (generated == 0) continue;
            preConversion[entry.Dst] += generated;
            generatedBonusExtra[entry.Dst] += generated * srcInc / 100.0;
            bonusContribs[entry.Dst].Add(entry.Group is not null && entry.Line is not null
                ? CreateContribution(entry.Group, entry.Line, "附加百分比伤害", entry.Text, StatAffixContributionKind.BaseDamage, generated, 1)
                : new StatAffixContribution("技能", "辅助技能", "辅助", "辅助效果", "辅助", "附加百分比伤害",
                    entry.Text, StatAffixContributionKind.BaseDamage, generated, 1));
        }

        // 转换比例矩阵（行和恒为 1，只转换一次）
        var ratios = new double[BasicFlatElements.Count, BasicFlatElements.Count];
        for (int s = 0; s < BasicFlatElements.Count; s++)
        {
            double sumOutPct = conversions.Where(c => c.Src == s).Sum(c => c.PctPerPoint * c.Points);
            double scale = sumOutPct > 100.0 ? 100.0 / sumOutPct : 1.0;
            ratios[s, s] = Math.Max(0.0, 1.0 - sumOutPct * scale / 100.0);
            foreach (ConversionEntry c in conversions.Where(c => c.Src == s))
            {
                ratios[c.Src, c.Dst] += c.PctPerPoint * c.Points * scale / 100.0;
            }
        }

        var contributed = new double[BasicFlatElements.Count, BasicFlatElements.Count];
        var finalValues = new double[BasicFlatElements.Count];
        for (int s = 0; s < BasicFlatElements.Count; s++)
        {
            for (int d = 0; d < BasicFlatElements.Count; d++)
            {
                contributed[s, d] = preConversion[s] * ratios[s, d];
                finalValues[d] += contributed[s, d];
            }
        }

        var elements = new List<BasicFlatElementResult>(BasicFlatElements.Count);
        for (int d = 0; d < BasicFlatElements.Count; d++)
        {
            double convIn = 0;
            for (int s = 0; s < BasicFlatElements.Count; s++)
            {
                if (s != d) convIn += contributed[s, d];
            }

            double convOut = preConversion[d] * (1.0 - ratios[d, d]);
            double refBonusDamage = generatedBonusExtra[d];
            var incomingNotes = new List<string>();
            for (int s = 0; s < BasicFlatElements.Count; s++)
            {
                double share = contributed[s, d];
                double inc = s == d
                    ? elementIncPercent[d]
                    : elementIncPercent[s] + elementIncPercent[d];
                refBonusDamage += share * Math.Max(0.0, 1.0 + inc / 100.0);
                if (s != d && share > 1e-9)
                {
                    incomingNotes.Add(
                        $"由{BasicFlatElements.Names[s]}转化的 {FormatNum(share)} 点同时享受{BasicFlatElements.Names[s]}伤害加成（{FormatNum(elementIncPercent[s])}%）与{BasicFlatElements.Names[d]}伤害加成（{FormatNum(elementIncPercent[d])}%）");
                }
            }

            var contribs = new List<StatAffixContribution>(baseContribsUsed[d]);
            foreach (ConversionEntry c in conversions)
            {
                if (c.Src == d || c.Dst == d)
                {
                    contribs.Add(c.Contribution);
                }
            }

            foreach (StatAffixContribution b in bonusContribs[d])
            {
                contribs.Add(b);
            }
            // 物理转化的目标元素在明细中也列出物理伤害加成来源，体现「同时享受物理与目标伤害加成」
            if (d != BasicFlatElements.Physical && contributed[BasicFlatElements.Physical, d] > 1e-9)
            {
                foreach (StatAffixContribution b in bonusContribs[BasicFlatElements.Physical])
                {
                    contribs.Add(b with { CustomLabel = "物理伤害加成（转化共享）" });
                }
            }

            var sourceRows = new List<BasicFlatSourceRow>(weaponBaseRows[d]);
            if (summonBaseRows[d].Count > 0)
            {
                sourceRows.InsertRange(0, summonBaseRows[d]);
            }
            else if (isAttack != true && panelSourceElem == d && panelSourceLine.Length > 0)
            {
                string rightText = panelRolls > 1
                    ? $"{FormatNum(panelRangeLo)}-{FormatNum(panelRangeHi)} {panelRolls} 次幸运期望 = {FormatNum(panelBase[d])}"
                    : $"{FormatNum(panelRangeLo)}-{FormatNum(panelRangeHi)} 均值 = {FormatNum(panelBase[d])}";
                sourceRows.Insert(0, new BasicFlatSourceRow(
                    "技能", $"{selectedSkill!.Name} Lv.{level}", "技能描述", "面板点伤", panelSourceLine,
                    rightText));
            }

            elements.Add(new BasicFlatElementResult(
                d,
                BasicFlatElements.Names[d],
                BasicFlatElements.RowNames[d],
                BasicFlatElements.AccentHexes[d],
                baseParts[d],
                addedMeans[d],
                preConversion[d],
                convIn,
                convOut,
                finalValues[d],
                d == BasicFlatElements.Physical ? 0 : contributed[BasicFlatElements.Physical, d],
                elementIncPercent[d],
                refBonusDamage,
                incomingNotes,
                sourceRows,
                contribs));
        }

        string? summonNote = summonInfo is null
            ? null
            : $"召唤物技能「{summonInfo.Line}」：基础伤害取召唤物伤害表（{summonInfo.SummonName} Lv.{summonInfo.Level} = {FormatNum(summonInfo.BaseDamage)}）× {FormatNum(summonInfo.Percent)}% = {FormatNum(summonInfo.Value)}，不使用角色武器基础伤害；" +
              (isAttack == true ? "攻击类 =（召唤物基础伤害 + 攻击附加点伤）× 倍率。" : "法术类 = 召唤物基础伤害 × 倍率 + 法术附加点伤 × 倍率。");

        return new BasicFlatDamageResult(
            isAttack, selectedSkill?.Name, level, multiplier, panelSourceLine, weaponName, elements, luck, modeNote,
            UsesSummonBase: summonInfo is not null, SummonBaseNote: summonNote);
    }

    public static string BuildFormulaHint(BasicFlatDamageResult result)
    {
        string multText = FormatNum(result.Multiplier * 100.0) + "%";
        string main = result.UsesSummonBase
            ? "公式：召唤物技能（「造成 N% 基础伤害的 X 伤害」，魔灵 / 模组召唤物技能）基础点伤 = 召唤物基础伤害 × 技能面板伤害倍率（N% 基础伤害）；召唤物基础伤害取召唤物编年史 Minion 表 damage 列（Lv.1 = 10 → Lv.20/21 = 300，8 个召唤物表一致；模组召唤物无 Minion 页签按同一张表取值）。攻击类 =（召唤物基础伤害 + 攻击附加点伤）× 倍率，法术类 = 召唤物基础伤害 × 倍率 + 法术附加点伤 × 倍率；不参与武器基础伤害 / 局部词缀计算。"
            : result.IsAttackSkill == true
                ? "公式：各元素攻击基础点伤 =（武器基础伤害 + 攻击附加点伤）× 技能面板伤害倍率（武器优先取武器1，为空取武器2；武器基础伤害 =（基底固有物理伤害 + 该武器「该装备附加」局部物理均值）× max(0, 1 + 局部「该装备物理伤害」%合计) + 局部非物理附加均值；攻击附加点伤 =「攻击附加」+「攻击和法术附加」均值合计，不含该装备局部、召唤物与基础点燃异常点伤）。"
                : "公式：各元素法术基础点伤 = 技能面板基础点伤 + 法术附加点伤 × 技能面板伤害倍率（技能面板基础点伤取所选技能当前等级描述首条固定数值击中伤害，如「造成 min-max 法术X伤害」的均值并归入对应元素；法术附加点伤 =「法术附加」+「攻击和法术附加」词缀均值合计，天赋按投入点数放大）。";

        string luckNote = result.Luck is { HasAnyLucky: true } luck
            ? $" 伤害幸运生效中（各元素 roll 次数：{luck.DescribeRolls()}）：随机伤害区间不再取均值，改为按 roll k 次取最高值的期望 E = 下限 + k ÷ (k + 1) × (上限 − 下限) 计算（k = 2 伤害幸运：下限 + 2/3 × 区间；k = 3 伤害特别幸运：下限 + 3/4 × 区间；仅作用于对应元素）。"
            : string.Empty;

        return main
            + luckNote
            + $" 当前所选技能：{result.SkillName ?? "未选择"}（Lv.{result.SkillLevel}），面板伤害倍率 = {multText}。"
            + (string.IsNullOrEmpty(result.ModeNote) ? string.Empty : $" 技能模式：{result.ModeNote}。")
            + (string.IsNullOrEmpty(result.SummonBaseNote) ? string.Empty : " " + result.SummonBaseNote)
            + (result.IsAttackSkill == true && result.WeaponName.Contains("双持轮流平均", StringComparison.Ordinal)
                ? " " + DualWieldAttackRules.AlternatingFormulaNote : string.Empty)
            + " 伤害转化：只统计词缀中不含「受到」的「X% A伤害转化为 B伤害」（带「受到」的是怪物对你的承伤转换，不参与输出转化）以及当前技能描述自身的「该技能/全部…转化」；同一源元素比例相加、超过 100% 等比缩放，只转换一次不连锁。"
            + " 转换后的点伤同时享受来源元素与目标元素的伤害加成（下方给出按普通元素增伤折算的加成后参考伤害；普通增伤排除「额外」与「转化」）。"
            + " 行显示值为基础点伤（未乘普通增伤），某元素基础点伤为 0 时该行不显示（勾选显示无关属性也不强制显示 0 点伤行）。";
    }

    /// <summary>按计算页口径选择用于基础点伤的武器（优先武器1，其次武器2）。</summary>
    public static EquipmentInstance? SelectAttackWeapon(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        EquipmentInstance? w1 = state.Equipment.GetEquipped(EquipmentLoadout.Weapon1Slot);
        if (w1 is not null && EquipmentLoadout.IsWeaponCategory(w1.Definition.Category))
        {
            return w1;
        }

        EquipmentInstance? w2 = state.Equipment.GetEquipped(EquipmentLoadout.Weapon2Slot);
        return w2 is not null && EquipmentLoadout.IsWeaponCategory(w2.Definition.Category) ? w2 : null;
    }

    /// <summary>
    /// 计算武器一（或传入武器快照）经过局部词缀加成后的五系基础点伤数组（与 <see cref="BasicFlatElements"/> 同序）。
    /// 口径：（固有物理 + 该装备附加局部物理）×（1 + 该装备物理%合计）+ 该装备附加局部非物理均值。
    /// 供异常基础伤害转换（「获得附加点伤 A% - B% 的基础凋零 / 点燃 / 创伤伤害」）复用。
    /// </summary>
    public static double[] ComputeWeaponBaseFlat(AttackWeaponSnapshot? weapon, DamageLuckState? luck = null)
    {
        var result = new double[BasicFlatElements.Count];
        if (weapon is not null)
        {
            ComputeWeaponBase(weapon, result, null, luck, out _);
        }

        return result;
    }

    private static void ComputeWeaponBase(
        AttackWeaponSnapshot weapon,
        double[] weaponBase,
        List<BasicFlatSourceRow>[]? rows,
        DamageLuckState? luck,
        out string weaponName)
    {
        weaponName = weapon.WeaponName;
        double inherentPhysMean = 0;
        double localPhysFlat = 0;
        var localNonPhysFlat = new double[BasicFlatElements.Count];
        double localPhysPct = 0;
        double localElementPct = 0;

        foreach (string rawInherent in weapon.InherentTexts)
        {
            foreach (string rawLine in rawInherent.Split('\n'))
            {
                string line = rawLine.Trim();
                Match m = InherentWeaponPhysicalPattern.Match(line);
                if (m.Success)
                {
                    double lo = double.Parse(m.Groups["lo"].Value, CultureInfo.InvariantCulture);
                    double hi = double.Parse(m.Groups["hi"].Value, CultureInfo.InvariantCulture);
                    int rolls = luck?.RollsFor(BasicFlatElements.Physical) ?? 1;
                    double mean = DamageLuckResolver.ExpectedMax(lo, hi, rolls);
                    inherentPhysMean += mean;
                    rows?[BasicFlatElements.Physical].Add(new BasicFlatSourceRow(
                        "装备", weaponName, "固有词条", "武器基础伤害", line,
                        rolls > 1 ? $"{rolls} 次幸运期望 {FormatNum(mean)}" : $"均值 {FormatNum(mean)}"));
                }
            }
        }

        foreach (WeaponAffixText localItem in weapon.LocalLines)
        {
            string slot = localItem.Slot;
            string rawText = localItem.Text;
            foreach (string rawLine in rawText.Split('\n'))
            {
                string line = rawLine.Trim();
                foreach (Match m in LocalWeaponFlatPattern.Matches(line))
                {
                    int elem = BasicFlatElements.FromLabel(m.Groups["elem"].Value);
                    if (elem < 0) continue;
                    int rolls = luck?.RollsFor(elem) ?? 1;
                    double mean = DamageLuckResolver.ExpectedMax(
                        ParseEndpointMean(m.Groups["r1"].Value), ParseEndpointMean(m.Groups["r2"].Value), rolls);
                    if (elem == BasicFlatElements.Physical) localPhysFlat += mean;
                    else localNonPhysFlat[elem] += mean;

                    rows?[elem].Add(new BasicFlatSourceRow(
                        "装备", weaponName, slot, "武器局部附加", line,
                        rolls > 1 ? $"{rolls} 次幸运期望 {FormatNum(mean)}" : $"均值 {FormatNum(mean)}"));
                }

                foreach (Match em in LocalWeaponElementFlatPattern.Matches(line))
                {
                    double mean = DamageLuckResolver.ExpectedMax(
                        ParseEndpointMean(em.Groups["r1"].Value), ParseEndpointMean(em.Groups["r2"].Value), 1);
                    double each = mean / 3.0;
                    foreach (int e in new[] { BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning })
                    {
                        localNonPhysFlat[e] += each;
                        rows?[e].Add(new BasicFlatSourceRow(
                            "装备", weaponName, slot, "武器局部附加元素", line, $"期望元素均值 {FormatNum(mean)} ÷ 3 = {FormatNum(each)}"));
                    }
                }

                foreach (Match pm in LocalWeaponPhysPercentPattern.Matches(line))
                {
                    double pct = ParseSignedMean(pm.Groups["num"].Value, string.Empty);
                    localPhysPct += pct;
                    rows?[BasicFlatElements.Physical].Add(new BasicFlatSourceRow(
                        "装备", weaponName, slot, "局部物理%", line, $"{FormatNum(pct)}%"));
                }

                foreach (Match em in LocalWeaponElementPercentPattern.Matches(line))
                {
                    double pct = ParseSignedMean(em.Groups["num"].Value, string.Empty);
                    localElementPct += pct;
                    rows?[BasicFlatElements.Fire].Add(new BasicFlatSourceRow(
                        "装备", weaponName, slot, "局部元素%", line, $"{FormatNum(pct)}%"));
                }
            }
        }

        double physFactor = Math.Max(0.0, 1.0 + localPhysPct / 100.0);
        double elementFactor = Math.Max(0.0, 1.0 + localElementPct / 100.0);
        weaponBase[BasicFlatElements.Physical] = Math.Max(0.0, (inherentPhysMean + localPhysFlat) * physFactor);
        for (int e = 1; e < BasicFlatElements.Count; e++)
        {
            weaponBase[e] = localNonPhysFlat[e] * elementFactor;
        }
    }

    internal static double ParseMultiplier(Skill skill, int level)
    {
        string? raw = skill.DamageSummaryAt(level) ?? skill.Stat("伤害倍率");
        if (raw is not null)
        {
            Match m = MultiplierPercentPattern.Match(raw);
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct))
            {
                return Math.Max(0.0, pct / 100.0);
            }
        }

        // 第八批（2027-01-01）：召唤物技能「造成 N% 基础伤害的…」没有「伤害倍率」摘要（如烈焰暴燃强化技能，逐级 185% → 278%），
        // 从当前等级描述行取 N% 作为伤害倍率。
        Match bm = BaseDamagePercentPattern.Match(skill.TextAt(level));
        if (bm.Success && double.TryParse(bm.Groups["pct"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double basePct))
        {
            return Math.Max(0.0, basePct / 100.0);
        }

        return 1.0;
    }

    private static void CollectConversions(
        BuildAffixGroup group, BuildAffixLine line, string text, int points, bool allowThisSkillPrefix, List<ConversionEntry> output,
        int stackScale = 1)
    {
        foreach (Match m in ConversionPattern.Matches(text))
        {
            AddConversionMatch(group, line, text, points, allowThisSkillPrefix, m, isAll: false, output, stackScale: stackScale);
        }
        foreach (Match m in AllConversionPattern.Matches(text))
        {
            AddConversionMatch(group, line, text, points, allowThisSkillPrefix, m, isAll: true, output, stackScale: stackScale);
        }
    }

    private static void CollectConversionsFromSkillText(Skill skill, int level, string text, List<ConversionEntry> output)
    {
        // 直接以「所选技能描述」身份构造一条虚拟来源记录，便于统一走比例矩阵与明细徽标
        var group = new BuildAffixGroup("技能", "主动技能", skill.Name, string.Empty, "#58C6FF", Array.Empty<BuildAffixLine>());
        var line = new BuildAffixLine("技能描述", $"Lv.{level}", "技能自带转化", text, IsEmpty: false);
        foreach (Match m in ConversionPattern.Matches(text))
        {
            AddConversionMatch(group, line, text, 1, allowThisSkillPrefix: true, m, isAll: false, output, allowThisSkillSegment: true);
        }
        foreach (Match m in AllConversionPattern.Matches(text))
        {
            AddConversionMatch(group, line, text, 1, allowThisSkillPrefix: true, m, isAll: true, output, allowThisSkillSegment: true);
        }
    }

    private static void AddConversionMatch(
        BuildAffixGroup group, BuildAffixLine line, string text, int points, bool allowThisSkillPrefix,
        Match m, bool isAll, List<ConversionEntry> output, bool allowThisSkillSegment = false, int stackScale = 1)
    {
        if (!IsCleanClause(text, m, checkThisSkillPrefix: !allowThisSkillSegment && !allowThisSkillPrefix))
        {
            return;
        }

        string clause = ClauseSpan(text, m);
        if (clause.Contains("受到", StringComparison.Ordinal)
            || clause.Contains("无法转化", StringComparison.Ordinal)
            || clause.Contains("被辅助技能", StringComparison.Ordinal)
            || (!allowThisSkillSegment && clause.Contains("该技能", StringComparison.Ordinal)))
        {
            return;
        }

        int src = BasicFlatElements.FromLabel(m.Groups["src"].Value);
        int dst = BasicFlatElements.FromLabel(m.Groups["dst"].Value);
        if (src < 0 || dst < 0 || src == dst)
        {
            return;
        }

        double pct = (isAll ? 100.0 : ParseSignedMean(m.Groups["pct"].Value, string.Empty)) * stackScale;
        if (pct <= 0)
        {
            return;
        }

        var contribution = new StatAffixContribution(
            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge, line.Name, line.Text,
            StatAffixContributionKind.Percent, pct, points, CustomLabel: $"{BasicFlatElements.Names[src]}→{BasicFlatElements.Names[dst]}转化");
        output.Add(new ConversionEntry(src, dst, pct, points, contribution));
    }

    private static bool IsCleanClause(string text, Match m, bool checkThisSkillPrefix)
    {
        string clause = ClauseSpan(text, m);
        string before = ClauseBefore(text, m.Index);
        string[] banned = { "受到", "召唤物", "魔灵", "智械", "宠物", "哨卫" };
        foreach (string b in banned)
        {
            if (clause.Contains(b, StringComparison.Ordinal) || before.Contains(b, StringComparison.Ordinal))
            {
                return false;
            }
        }

        if (checkThisSkillPrefix && (before.Contains("该技能", StringComparison.Ordinal) || before.Contains("被辅助技能", StringComparison.Ordinal)))
        {
            return false;
        }

        return true;
    }

    private static string ClauseBefore(string text, int index)
    {
        string before = text[..Math.Clamp(index, 0, text.Length)];
        int cut = before.LastIndexOfAny(ClauseSeparators);
        return cut >= 0 ? before[(cut + 1)..] : before;
    }

    private static string ClauseSpan(string text, Match m)
    {
        string before = text[..m.Index];
        int cut = before.LastIndexOfAny(ClauseSeparators);
        int start = cut >= 0 ? cut + 1 : 0;
        string tail = text[m.Index..];
        int endRel = tail.IndexOfAny(ClauseSeparators);
        int end = endRel >= 0 ? m.Index + endRel : text.Length;
        if (end < m.Index + m.Length) end = m.Index + m.Length;
        return text[start..Math.Min(end, text.Length)];
    }

    private static StatAffixContribution CreateContribution(
        BuildAffixGroup group, BuildAffixLine line, string customLabel, string segmentText,
        StatAffixContributionKind kind, double value, int multiplier)
        => new(
            group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge, line.Name,
            string.IsNullOrWhiteSpace(line.Text) ? segmentText : line.Text,
            kind, value, multiplier, CustomLabel: customLabel);

    private static double AttributeValue(string label, double strength, double dexterity, double intelligence) => label switch
    {
        "力量" => strength,
        "敏捷" => dexterity,
        "智慧" or "智力" => intelligence,
        _ => 0,
    };

    internal static double CollectOffhandToMainWeaponPercent(BuildAffixList list)
    {
        double total = 0;
        foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
        {
            if (!item.Segment.Contains("副手武器伤害至主手武器最终伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in OffhandToMainWeaponRegex.Matches(item.Segment))
            {
                total += ParseEndpointMean(m.Groups["pct"].Value) * item.Mult * item.StackScale;
            }
        }
        return total;
    }

    /// <summary>「合力」或「附加 N% 副手武器伤害至主手武器最终伤害」生效时副手不参与轮流攻击。</summary>
    internal static bool HasOffhandMergedIntoMain(BuildAffixList list)
        => CoreTalentRules.HasCoreTalent(list, "合力") || CollectOffhandToMainWeaponPercent(list) > 0;

    private static double ParseEndpointMean(string token)
    {
        string s = token.Trim();
        if (s.StartsWith('(') && s.EndsWith(')'))
        {
            string inner = s[1..^1];
            string[] parts = inner.Split(new[] { '-', '–', '~' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2
                && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double lo)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double hi))
            {
                return (lo + hi) / 2.0;
            }
        }

        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double single) ? single : 0.0;
    }

    private static double ParseSignedMean(string token, string sign)
    {
        string trimmed = token.Trim();
        bool negative = sign == "-" || trimmed.StartsWith('-');
        string cleaned = trimmed.TrimStart('+', '-').Trim();
        double mean = ParseEndpointMean(cleaned);
        return negative ? -mean : mean;
    }

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge)) return 1;
        Match m = TalentPointsBadgePattern.Match(tierBadge);
        return m.Success && int.TryParse(m.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pts) && pts > 0
            ? pts
            : 1;
    }

    private static string FormatNum(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);
}
