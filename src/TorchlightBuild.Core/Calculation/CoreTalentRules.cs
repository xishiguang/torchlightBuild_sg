using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Calculation;

/// <summary>
/// 核心天赋通用判定与共享计算（2026-12-30 确认口径）：
/// 按词缀行名称 / 特征文本识别核心天赋（BuildAffixList 中核心天赋行 Name = 核心名），
/// 并提供护甲有效率、纽带层数上限等共享数值。
/// </summary>
public static class CoreTalentRules
{
    private const string NumToken = @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex BondCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*纽带层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ArmorEffectivenessRegex = new(
        @"对非物理伤害[，,]\s*(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*%\s*护甲有效率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex FortitudeCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*强硬层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ExtraFortitudeRegex = new(
        @"额外拥有\s*" + NumToken + @"\s*层强硬",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex DeflectionCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumToken + @"\s*偏斜层数上限",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    public const int BondBaseMaxStacks = 3;
    public const double BondDamagePerStackPercent = 40;
    public const double BondSpeedPerStackPercent = 10;
    public const double BondDamageTakenReductionPerStackPercent = 50;
    public const int DeflectionBaseMaxStacks = GameConstants.DeflectionBaseMaxStacks;

    /// <summary>核心天赋「独辟蹊径」（巫妖 Lich · c-24-2）：每有一个辅助技能，魔力保留 ×0.95（叠乘）。</summary>
    public const string UniquePathCoreTalentName = "独辟蹊径";

    /// <summary>「独辟蹊径」天赋描述特征文本。</summary>
    public const string UniquePathManaMultiplierText = "辅助技能魔力倍率固定为 95%";

    /// <summary>「独辟蹊径」单个辅助技能带来的魔力保留乘数。</summary>
    public const double UniquePathSupportManaMultiplier = 0.95;

    public static bool HasCoreTalent(BuildAffixList? list, string name)
    {
        if (list is null) return false;
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                if (string.Equals(line.Name, name, StringComparison.Ordinal)) return true;
            }
        }

        return false;
    }

    public static bool HasCoreTalent(BuildAffixList? list, string name, string distinctiveText)
    {
        if (list is null) return false;
        foreach (BuildAffixGroup group in list.Groups)
        {
            if (BuildAffixListBuilder.IsHeroTraitGroup(group)) continue;
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || string.IsNullOrWhiteSpace(line.EffectiveCalculationText)) continue;
                if (string.Equals(line.Name, name, StringComparison.Ordinal)
                    || line.EffectiveCalculationText.Contains(distinctiveText, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>非物理护甲有效率：基础 60% + Σ「对非物理伤害，+N% 护甲有效率」百分点（上限 100%）。</summary>
    public static double ArmorNonPhysicalEffectiveness(BuildAffixList? list)
    {
        double total = 0;
        if (list is not null)
        {
            AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list);
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("护甲有效率", StringComparison.Ordinal)) continue;
                foreach (Match m in ArmorEffectivenessRegex.Matches(item.Segment))
                {
                    if (!TryReadValue(m, out double value) || value == 0) continue;
                    total += value * item.Mult * item.StackScale;
                }
            }
        }

        return Math.Clamp(GameConstants.ArmorNonPhysicalEffectiveness + total / 100.0, 0.0, 1.0);
    }

    /// <summary>纽带层数上限：基础 3 层 + Σ「+N 纽带层数上限」（含核心天赋「侵略如火」+1）。</summary>
    public static int BondMaxStacks(BuildAffixList? list)
    {
        int bonus = 0;
        if (list is not null)
        {
            AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list);
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("纽带层数上限", StringComparison.Ordinal)) continue;
                foreach (Match m in BondCapRegex.Matches(item.Segment))
                {
                    if (!TryReadValue(m, out double value) || value == 0) continue;
                    bonus += (int)Math.Round(value * item.Mult * item.StackScale, MidpointRounding.AwayFromZero);
                }
            }
        }

        return Math.Max(0, BondBaseMaxStacks + bonus);
    }

    /// <summary>有效纽带层数 = 拥有纽带时 clamp(配置层数, 0, 层数上限)，否则 0。</summary>
    public static int EffectiveBondStacks(BuildAffixList? list, bool hasBond, int bondStacks)
        => hasBond ? Math.Clamp(bondStacks, 0, BondMaxStacks(list)) : 0;

    /// <summary>偏斜层数上限 = 基础 4 + Σ「+N 偏斜层数上限」（逃脱大师等）。</summary>
    public static int DeflectionMaxStacks(BuildAffixList? list)
    {
        double bonus = 0;
        if (list is not null)
        {
            AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list);
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("偏斜层数上限", StringComparison.Ordinal)) continue;
                foreach (Match m in DeflectionCapRegex.Matches(item.Segment))
                {
                    if (!TryReadValue(m, out double value) || value == 0) continue;
                    bonus += value * item.Mult * item.StackScale;
                }
            }
        }

        return Math.Clamp(DeflectionBaseMaxStacks + (int)Math.Round(bonus, MidpointRounding.AwayFromZero), 0, GameConstants.DeflectionAbsoluteMaxStacks);
    }

    /// <summary>强硬层数上限 = 基础 3 + Σ「+N 强硬层数上限」。</summary>
    public static int FortitudeMaxStacks(BuildAffixList? list)
    {
        double bonus = 0;
        if (list is not null)
        {
            AffixStatCalculator.SegmentItem[] segments = AffixStatCalculator.MaterializeSegments(list);
            foreach (AffixStatCalculator.SegmentItem item in segments)
            {
                if (!item.Segment.Contains("强硬层数上限", StringComparison.Ordinal)) continue;
                foreach (Match m in FortitudeCapRegex.Matches(item.Segment))
                {
                    if (!TryReadValue(m, out double value) || value == 0) continue;
                    bonus += value * item.Mult * item.StackScale;
                }
            }
        }
        return Math.Max(0, GameConstants.FortitudeBaseMaxStacks + (int)Math.Round(bonus, MidpointRounding.AwayFromZero));
    }

    /// <summary>「额外拥有 N 层强硬」：直接获得额外强硬层数（受层数上限约束）。</summary>
    public static int ExtraFortitudeStacks(BuildAffixList? list)
    {
        double bonus = 0;
        if (list is not null)
        {
            foreach (AffixStatCalculator.SegmentItem item in AffixStatCalculator.MaterializeSegments(list))
            {
                if (!item.Segment.Contains("层强硬", StringComparison.Ordinal)) continue;
                foreach (Match m in ExtraFortitudeRegex.Matches(item.Segment))
                {
                    if (!TryReadValue(m, out double value) || value == 0) continue;
                    bonus += value * item.Mult * item.StackScale;
                }
            }
        }
        return Math.Max(0, (int)Math.Round(bonus, MidpointRounding.AwayFromZero));
    }

    private static bool TryReadValue(Match match, out double value)
    {
        value = 0;
        string raw = match.Groups["hi"].Success ? match.Groups["hi"].Value : match.Groups["num"].Value;
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-" && value > 0) value = -value;
        return true;
    }
}
