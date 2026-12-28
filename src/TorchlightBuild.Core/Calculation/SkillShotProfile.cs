using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「技能模式」：投射物技能可选只计算 1 个投射物，或计算同一次释放的所有投射物命中同一目标。</summary>
public enum SkillHitMode
{
    /// <summary>只计算 1 个投射物命中（默认，与原有单次命中秒伤一致）。</summary>
    OneProjectile = 0,

    /// <summary>计算同一次释放的所有投射物全部命中同一目标，按霰弹衰减折算。</summary>
    AllProjectiles = 1,
}

/// <summary>
/// 投射物技能的霰弹衰减与有效命中倍率快照。
/// <para>
/// 口径：同一次释放下，第 1 个投射物造成 100% 伤害；第 2、3、4… 个投射物仅造成
/// <c>(100 − 衰减系数)%</c> 伤害（固定比例，不逐次累乘）。
/// 技能（含辅助技能）有明确衰减声明时按声明值，否则投射物技能默认衰减 70%（后续每发 30% 伤害）。
/// </para>
/// 多次击中次数固定为默认 1，击中数量直接取计算页「投射物数量」行的实际投射物数量。
/// </summary>
public sealed record SkillShotProfile(
    bool IsProjectileSkill,
    SkillHitMode Mode,
    double ProjectileCount,
    double DecayPercent,
    double SubsequentDamageFactor,
    double EffectiveHitFactor,
    string DecaySource,
    string FormulaHint)
{
    /// <summary>非投射物技能或未选择技能时的空快照：有效命中倍率恒为 1。</summary>
    public static SkillShotProfile None { get; } = new(
        false, SkillHitMode.OneProjectile, 1, 0, 0, 1,
        "非投射物技能不适用霰弹效应",
        "非投射物技能：技能模式隐藏，有效命中倍率 = 1。");

    /// <summary>是否按「所有投射物」模式结算霰弹衰减。</summary>
    public bool UsesAllProjectiles => IsProjectileSkill && Mode == SkillHitMode.AllProjectiles;
}

/// <summary>
/// 霰弹衰减解析（纯函数）：从所选主动技能及其同排辅助技能文本中解析霰弹效应衰减系数，
/// 并结合计算页「投射物数量」行的实际数量得到有效命中倍率。
/// </summary>
public static class SkillShotProfileResolver
{
    private const double DefaultDecayPercent = 70;

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>「该技能的霰弹效应衰减系数为 70%」「洪流的霰弹效应衰减系数为 70%」「分身的霰弹效应衰减系数为 70%」等。</summary>
    private static readonly Regex DecayRegex = new(
        @"霰弹效应衰减系数为\s*(?<n>\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「被辅助技能拥有霰弹效应，系数为 30%」。</summary>
    private static readonly Regex ShortDecayRegex = new(
        @"拥有霰弹效应[，,\s]*系数为\s*(?<n>\d+(?:\.\d+)?)\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「被辅助技能 -20% 霰弹效应中后续效果的基础伤害系数」「+15 霰弹效应中后续效果的基础伤害系数」。</summary>
    private static readonly Regex DecayAdjustRegex = new(
        @"(?<sign>[+-])\s*(?<n>\d+(?:\.\d+)?)\s*%\s*(?:霰弹效应中后续效果的基础伤害系数|霰弹效应中后续投射物的基础伤害系数)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 解析投射物技能的霰弹快照。
    /// <paramref name="actualProjectileCount"/> 为计算页「投射物数量」行给出的实际数量
    /// （技能基础投射物数量 + 词缀增量，已按上限封顶）。
    /// </summary>
    public static SkillShotProfile Resolve(
        Skill? selectedSkill,
        int selectedSkillLevel,
        SkillHitMode mode,
        double actualProjectileCount,
        IReadOnlyList<(Skill Support, int Level)>? supports = null)
    {
        if (selectedSkill is null || !selectedSkill.HasTag("投射物"))
        {
            return SkillShotProfile.None;
        }

        double count = Math.Max(1, actualProjectileCount);

        double? decay = null;
        string? decaySource = null;
        string skillText = selectedSkill.TextAt(selectedSkillLevel);
        if (TryParseDecay(skillText, out double skillDecay, out string skillLine))
        {
            decay = skillDecay;
            decaySource = $"「{selectedSkill.Name}」Lv.{selectedSkillLevel} · {skillLine}";
        }

        double adjust = 0;
        var adjustSources = new List<string>();
        if (supports is not null)
        {
            foreach ((Skill support, int level) in supports)
            {
                string supportText = support.TextAt(level);
                if (decay is null && TryParseDecay(supportText, out double supportDecay, out string supportLine))
                {
                    decay = supportDecay;
                    decaySource = $"辅助「{support.Name}」Lv.{level} · {supportLine}";
                }

                foreach (Match m in DecayAdjustRegex.Matches(supportText))
                {
                    if (double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double delta))
                    {
                        // 减少后续效果的基础伤害系数 → 衰减百分点增加；增加 → 衰减百分点减少
                        double signed = m.Groups["sign"].Value == "-" ? delta : -delta;
                        adjust += signed;
                        adjustSources.Add($"辅助「{support.Name}」· {m.Value.Trim()}");
                    }
                }
            }
        }

        bool isDefault = decay is null;
        double decayPercent = Math.Clamp((decay ?? DefaultDecayPercent) + adjust, 0, 100);
        double subsequent = Math.Clamp(1 - decayPercent / 100.0, 0, 1);
        double effective = mode == SkillHitMode.AllProjectiles && count > 1
            ? 1 + (count - 1) * subsequent
            : 1;

        string sourceText = isDefault
            ? $"技能未声明霰弹衰减，投射物技能默认衰减 {DefaultDecayPercent}%（后续每发 {100 - DefaultDecayPercent}% 伤害）"
            : decaySource ?? string.Empty;
        if (adjustSources.Count > 0)
        {
            sourceText += (string.IsNullOrEmpty(sourceText) ? string.Empty : "；")
                + $"辅助系数调整 {adjust:+0;-0;0} 个百分点（{string.Join("、", adjustSources)}）";
        }

        string formulaHint =
            "霰弹衰减：同一次释放下第 1 个投射物造成 100% 伤害，第 2、3、4… 个投射物各造成 (100 − 衰减系数)% 伤害（固定比例，不逐次累乘）。"
            + "技能或辅助技能有明确衰减声明时按声明值，否则投射物技能默认衰减 70%（后续每发 30% 伤害）；"
            + "多次击中次数为默认 1，投射物数量直接取计算页「投射物数量」行的实际数量。"
            + $" 当前：{selectedSkill.Name}（Lv.{selectedSkillLevel}）、{modeLabel(mode)}、实际投射物 {FormatNum(count)}、衰减 {FormatNum(decayPercent)}%"
            + $"（后续每发 {FormatNum(subsequent * 100)}%）、有效命中倍率 {FormatNum(effective)}。"
            + (mode == SkillHitMode.AllProjectiles && count <= 1
                ? " 当前实际投射物数量为 1，所有投射物模式与 1 个投射物结果相同。"
                : string.Empty)
            + $" 来源：{sourceText}";

        return new SkillShotProfile(
            true, mode, count, decayPercent, subsequent, effective, sourceText, formulaHint);
    }

    private static bool TryParseDecay(string text, out double decay, out string line)
    {
        foreach (string raw in text.Split('\n'))
        {
            string candidate = raw.Trim();
            Match m = DecayRegex.Match(candidate);
            if (!m.Success)
            {
                m = ShortDecayRegex.Match(candidate);
            }

            if (m.Success && double.TryParse(m.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out decay))
            {
                line = candidate;
                return true;
            }
        }

        decay = 0;
        line = string.Empty;
        return false;
    }

    private static string modeLabel(SkillHitMode mode)
        => mode == SkillHitMode.AllProjectiles ? "所有投射物" : "1 个投射物";

    private static string FormatNum(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
