using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Calculation;

/// <summary>格挡生存快照：攻击 / 法术格挡率与格挡比例（编年史 Block：初始比例 30%，默认上限 60%，最高 80%，格挡率上限 100%）。</summary>
public sealed record BlockStats(
    double AttackBlockChancePercent,
    double SpellBlockChancePercent,
    double BlockRatioPercent,
    double BlockRatioCapPercent,
    bool IsStationary,
    IReadOnlyList<StatAffixContribution> Contributions)
{
    public double AttackChanceFraction => Math.Clamp(AttackBlockChancePercent / 100.0, 0, 1);
    public double SpellChanceFraction => Math.Clamp(SpellBlockChancePercent / 100.0, 0, 1);
    public double RatioFraction => Math.Clamp(BlockRatioPercent / 100.0, 0, 1);
    public double AttackDamageFactor => 1.0 - AttackChanceFraction * RatioFraction;
    public double SpellDamageFactor => 1.0 - SpellChanceFraction * RatioFraction;

    public static BlockStats Empty { get; } = new(0, 0, 30, 60, false, Array.Empty<StatAffixContribution>());
}

/// <summary>格挡率 / 格挡比例解析与生存行构造。</summary>
public static class BlockCalculator
{
    public const double BaseBlockRatioPercent = 30.0;
    public const double BaseBlockRatioCapPercent = 60.0;
    public const double MaxBlockRatioCapPercent = 80.0;
    public const double MaxBlockChancePercent = 100.0;

    /// <summary>从词缀列表与当前英雄追忆复苏词缀解析格挡；部分条件词缀只按配置项 IsStationary 判定。</summary>
    public static BlockStats Calculate(BuildAffixList affixList, HeroTraitSnapshot? trait, bool isStationary)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        double attack = 0;
        double spell = 0;
        double ratio = 0;
        double ratioCap = 0;
        double? fixedRatio = null;
        var contributions = new List<StatAffixContribution>();

        foreach (BuildAffixGroup group in affixList.Groups)
        {
            foreach (BuildAffixLine line in group.Lines)
            {
                if (line.IsEmpty || !line.IncludeInCalculation || string.IsNullOrWhiteSpace(line.EffectiveCalculationText))
                {
                    continue;
                }

                ParseLines(line.EffectiveCalculationText.Split('\n'), group, line, isStationary, contributions,
                    ref attack, ref spell, ref ratio, ref ratioCap, ref fixedRatio);
            }
        }

        // 追忆复苏词缀不在 BuildAffixList 的追忆 5 条词条位中，单独读取当前英雄可用复苏词缀。
        if (trait is not null && !string.IsNullOrWhiteSpace(trait.SelectedRevivalAffixId)
            && MemoryRevivalDatabase.Default.Find(trait.SelectedRevivalAffixId) is { } revival)
        {
            var syntheticLine = new BuildAffixLine("复苏", "追忆复苏", revival.Name, string.Join('\n', revival.Lines), false, true);
            var syntheticGroup = new BuildAffixGroup("角色", "追忆复苏", "追忆复苏", string.Empty, "#58D6A4", new[] { syntheticLine });
            ParseLines(revival.Lines, syntheticGroup, syntheticLine, isStationary, contributions,
                ref attack, ref spell, ref ratio, ref ratioCap, ref fixedRatio);
        }

        attack = Math.Clamp(attack, 0, MaxBlockChancePercent);
        spell = Math.Clamp(spell, 0, MaxBlockChancePercent);
        ratioCap = Math.Clamp(BaseBlockRatioCapPercent + ratioCap, 0, MaxBlockRatioCapPercent);
        ratio = fixedRatio is not null
            ? Math.Clamp(fixedRatio.Value, 0, ratioCap)
            : Math.Clamp(BaseBlockRatioPercent + ratio, 0, ratioCap);
        return new BlockStats(attack, spell, ratio, ratioCap, isStationary, contributions);
    }

    /// <summary>构造计算页「格挡」生存行。</summary>
    public static StatAffixResult BuildRow(BlockStats block)
    {
        ArgumentNullException.ThrowIfNull(block);
        string valueText = $"攻 {Num(block.AttackBlockChancePercent)}% / 法 {Num(block.SpellBlockChancePercent)}% · 比例 {Num(block.BlockRatioPercent)}% / 上限 {Num(block.BlockRatioCapPercent)}%";
        return new StatAffixResult(
            CalcAffixStatRow.Block,
            "格挡",
            valueText,
            block.BlockRatioPercent,
            block.BlockRatioPercent,
            block.BlockRatioPercent,
            1.0,
            "基础格挡比例",
            "30%",
            "格挡时默认抵消 30% 伤害",
            "格挡率",
            "攻击 / 法术分别累加",
            $"攻 {Num(block.AttackBlockChancePercent)}% / 法 {Num(block.SpellBlockChancePercent)}%",
            "格挡比例",
            "30% + 格挡比例词缀，封顶上限",
            $"{Num(block.BlockRatioPercent)}% / 上限 {Num(block.BlockRatioCapPercent)}%",
            "当前结果",
            "格挡成功时按当前格挡比例抵消该次击中伤害",
            "格挡率分别判定攻击 / 法术；成功格挡后按格挡比例抵消伤害；持续伤害不受格挡影响。",
            "当前词缀列表中暂无格挡相关词缀（初始格挡率 0%，格挡比例 30%）。",
            block.Contributions);
    }

    private static void ParseLines(
        IReadOnlyList<string> lines,
        BuildAffixGroup group,
        BuildAffixLine line,
        bool isStationary,
        List<StatAffixContribution> contributions,
        ref double attack,
        ref double spell,
        ref double ratio,
        ref double ratioCap,
        ref double? fixedRatio)
    {
        foreach (string raw in lines)
        {
            string segment = raw.Trim();
            if (segment.Length == 0 || segment.Contains("每", StringComparison.Ordinal) || segment.Contains("最近", StringComparison.Ordinal))
            {
                continue;
            }

            if (segment.Contains("停止移动后", StringComparison.Ordinal) && !isStationary)
            {
                continue;
            }

            if (segment.Contains("移动时", StringComparison.Ordinal) && segment.Contains("抗性", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in AttackBlockRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                attack += v;
                contributions.Add(CreateContribution(group, line, segment, "攻击格挡率", v));
            }

            foreach (Match m in SpellBlockRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                spell += v;
                contributions.Add(CreateContribution(group, line, segment, "法术格挡率", v));
            }

            foreach (Match m in AttackAndSpellBlockRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                attack += v;
                spell += v;
                contributions.Add(CreateContribution(group, line, segment, "攻击和法术格挡率", v));
            }

            foreach (Match m in BlockRatioCapRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                ratioCap += v;
                contributions.Add(CreateContribution(group, line, segment, "格挡比例上限", v));
            }

            foreach (Match m in BlockRatioRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v == 0) continue;
                ratio += v;
                contributions.Add(CreateContribution(group, line, segment, "格挡比例", v));
            }

            foreach (Match m in FixedBlockRatioRegex.Matches(segment))
            {
                double v = ParseValue(m);
                if (v <= 0) continue;
                fixedRatio = v;
                contributions.Add(CreateContribution(group, line, segment, "格挡比例固定值", v));
            }
        }
    }

    private static StatAffixContribution CreateContribution(BuildAffixGroup group, BuildAffixLine line, string text, string label, double value)
        => new(group.SourceTab, group.ItemTitle, group.SourceBadge, line.SlotLabel, line.TierBadge,
            line.Name, text, StatAffixContributionKind.Percent, value, 1, CustomLabel: label);

    private static double ParseValue(Match m)
    {
        string txt = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
        if (!double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
        {
            return 0;
        }

        return m.Groups["outer"].Success && m.Groups["outer"].Value == "-" ? -Math.Abs(v) : v;
    }

    private const string NumberPattern = @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    private static readonly Regex AttackAndSpellBlockRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberPattern + @"\s*%\s*攻击[与和]法术格挡率(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex AttackBlockRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberPattern + @"\s*%\s*攻击格挡率(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SpellBlockRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberPattern + @"\s*%\s*法术格挡率(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BlockRatioCapRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberPattern + @"\s*%\s*格挡比例上限(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BlockRatioRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumberPattern + @"\s*%\s*格挡比例(?!上限|与|和|[\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex FixedBlockRatioRegex = new(
        @"格挡比例固定为\s*" + NumberPattern + @"\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static string NumText(double value) => Math.Abs(value) < 1e-9 ? "0" : value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Num(double value) => NumText(value);
}
