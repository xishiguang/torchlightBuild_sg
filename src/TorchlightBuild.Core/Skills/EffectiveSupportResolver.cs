using TorchlightBuild.Core.Items;

namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 「有效辅助」视图中的一条辅助：技能页原有辅助或词缀授予辅助（<see cref="IsGranted"/>）。
/// <para>
/// <paramref name="Coverage"/> 为期望覆盖率：常驻辅助 / 常驻词缀授予为 1.0；
/// 轮换型词缀（「间隔 N 秒，轮流获得以下效果」）每组为 1 / 组数（如 0.5），数值效果按覆盖率折算（期望值）。
/// 该视图只用于计算，不写回 <see cref="SkillLoadout"/>、不占辅助槽、不影响能量 / 校验 / 导出。
/// <paramref name="RollRatios"/> 为专属辅助 Tier 档位文本各数值区间的 roll 比例（空 = 全部满值）。
/// </para>
/// </summary>
public sealed record EffectiveSupport(
    Skill Support,
    int Level,
    double Coverage = 1.0,
    bool IsGranted = false,
    string? SourceText = null,
    int Tier = 0,
    IReadOnlyList<double>? RollRatios = null,
    string? SourceLabel = null,
    string? SourceBadgeText = null)
{
    /// <summary>夹到 [0, 1] 的覆盖率。</summary>
    public double EffectiveCoverage => Math.Clamp(Coverage, 0.0, 1.0);

    /// <summary>是否按轮换覆盖率折算（覆盖率 &lt; 100%）。</summary>
    public bool IsRotational => EffectiveCoverage < 1.0 - 1e-9;

    /// <summary>明细徽标：<c>Lv.25</c> 或 <c>Lv.25 · 轮换 50% 覆盖率</c>。</summary>
    public string LevelBadge
        => IsRotational
            ? $"Lv.{Level} · 轮换 {Math.Round(EffectiveCoverage * 100, MidpointRounding.AwayFromZero).ToString("0", System.Globalization.CultureInfo.InvariantCulture)}% 覆盖率"
            : $"Lv.{Level}";

    /// <summary>明细来源名称：有自定义来源标签时用之；否则技能页辅助为「辅助 · XX」，词缀授予为「词缀授予 · XX」。</summary>
    public string DisplayTitle => !string.IsNullOrWhiteSpace(SourceLabel)
        ? $"{SourceLabel} · {Support.Name}"
        : IsGranted ? $"词缀授予 · {Support.Name}" : $"辅助 · {Support.Name}";

    /// <summary>明细来源徽标：有自定义徽标时用之；否则按是否授予显示「词缀授予」/「辅助」。</summary>
    public string SourceBadge => !string.IsNullOrWhiteSpace(SourceBadgeText)
        ? SourceBadgeText
        : IsGranted ? "词缀授予" : "辅助";
}

/// <summary>
/// 有效辅助视图构造（R11 / T-12）：
/// 技能页原有辅助 ∪ 词缀授予辅助（按 A7 目标范围 / A8 条件与轮换 / A9 同名取等级高者）。
/// 同 <c>Support.Id</c> 保留等级高者；等级相同时优先覆盖率更高者（常驻优于轮换）。
/// </summary>
public static class EffectiveSupportResolver
{
    /// <summary>判断某条授予是否作用于指定技能行（A7：核心 = 主动第 1 行；破击 / 战吼按 tag；被动按行号）。</summary>
    public static bool AppliesTo(GrantedSupportGrant grant, Skill? skill, int rowIndex, bool isPassive)
    {
        ArgumentNullException.ThrowIfNull(grant);
        if (skill is null)
        {
            return false;
        }

        return grant.TargetKind switch
        {
            GrantedSupportTargetKind.CoreActive => !isPassive && rowIndex == 0,
            GrantedSupportTargetKind.ActiveSkillTag => !isPassive
                && !string.IsNullOrEmpty(grant.RequiredTag)
                && skill.HasTag(grant.RequiredTag!),
            GrantedSupportTargetKind.PassiveRows => isPassive && grant.PassiveRows.Contains(rowIndex),
            _ => false,
        };
    }

    /// <summary>
    /// 构造当前所选技能的有效辅助列表（技能页辅助 <paramref name="pageSupports"/> 等级应已按技能等级加成解析）；
    /// <paramref name="supportTiers"/> 为技能页专属辅助的 Tier 档位（SkillId → Tier），
    /// <paramref name="supportRolls"/> 为专属辅助 Tier 文本各数值区间的 roll 比例列表（SkillId → 比例列表）。
    /// </summary>
    public static IReadOnlyList<EffectiveSupport> ResolveForSkill(
        BuildAffixList? affixList,
        IReadOnlyList<(Skill Support, int Level)>? pageSupports,
        Skill? selectedSkill,
        int selectedRowIndex,
        bool selectedIsPassive,
        IReadOnlyDictionary<string, int>? supportTiers = null,
        IReadOnlyDictionary<string, IReadOnlyList<double>>? supportRolls = null)
    {
        IReadOnlyList<GrantedSupportGrant> grants = affixList is null
            ? Array.Empty<GrantedSupportGrant>()
            : GrantedSupportAffixResolver.Resolve(affixList);
        return ResolveForSkill(pageSupports, selectedSkill, selectedRowIndex, selectedIsPassive, grants, supportTiers, supportRolls);
    }

    /// <summary>使用已解析的授予列表构造当前所选技能的有效辅助列表。</summary>
    public static IReadOnlyList<EffectiveSupport> ResolveForSkill(
        IReadOnlyList<(Skill Support, int Level)>? pageSupports,
        Skill? selectedSkill,
        int selectedRowIndex,
        bool selectedIsPassive,
        IReadOnlyList<GrantedSupportGrant>? grants,
        IReadOnlyDictionary<string, int>? supportTiers = null,
        IReadOnlyDictionary<string, IReadOnlyList<double>>? supportRolls = null)
    {
        var map = new Dictionary<string, EffectiveSupport>(StringComparer.Ordinal);
        if (pageSupports is not null)
        {
            foreach ((Skill support, int level) in pageSupports)
            {
                int tier = supportTiers is not null && supportTiers.TryGetValue(support.Id, out int t) ? t : 0;
                IReadOnlyList<double>? rolls = LookupRolls(supportRolls, support.Id);
                Merge(map, new EffectiveSupport(support, level, 1.0, false, null, tier, rolls));
            }
        }

        if (grants is not null)
        {
            foreach (GrantedSupportGrant grant in grants)
            {
                if (!AppliesTo(grant, selectedSkill, selectedRowIndex, selectedIsPassive))
                {
                    continue;
                }

                Merge(map, new EffectiveSupport(grant.Support, grant.Level, grant.Coverage, true, grant.SourceText));
            }
        }

        return map.Values.OrderBy(x => x.Support.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>构造某个被动技能栏（0 基）的有效辅助列表：技能页该行辅助 ∪ 指向该被动栏的词缀授予。</summary>
    public static IReadOnlyList<EffectiveSupport> ResolveForPassiveRow(
        IReadOnlyList<(Skill Support, int Level)>? pageSupports,
        IReadOnlyList<GrantedSupportGrant>? grants,
        int passiveRow,
        IReadOnlyDictionary<string, int>? supportTiers = null,
        IReadOnlyDictionary<string, IReadOnlyList<double>>? supportRolls = null)
    {
        var map = new Dictionary<string, EffectiveSupport>(StringComparer.Ordinal);
        if (pageSupports is not null)
        {
            foreach ((Skill support, int level) in pageSupports)
            {
                int tier = supportTiers is not null && supportTiers.TryGetValue(support.Id, out int t) ? t : 0;
                IReadOnlyList<double>? rolls = LookupRolls(supportRolls, support.Id);
                Merge(map, new EffectiveSupport(support, level, 1.0, false, null, tier, rolls));
            }
        }

        if (grants is not null)
        {
            foreach (GrantedSupportGrant grant in grants)
            {
                if (grant.TargetKind != GrantedSupportTargetKind.PassiveRows || !grant.PassiveRows.Contains(passiveRow))
                {
                    continue;
                }

                Merge(map, new EffectiveSupport(grant.Support, grant.Level, grant.Coverage, true, grant.SourceText));
            }
        }

        return map.Values.OrderBy(x => x.Support.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>转为既有消费点使用的 (辅助, 等级) 列表（忽略覆盖率，仅用于不涉及数值折算的判定型消费点）。</summary>
    public static IReadOnlyList<(Skill Support, int Level)> ToSupportLevels(IReadOnlyList<EffectiveSupport> supports)
    {
        ArgumentNullException.ThrowIfNull(supports);
        return supports.Select(s => (s.Support, s.Level)).ToList();
    }

    private static IReadOnlyList<double>? LookupRolls(IReadOnlyDictionary<string, IReadOnlyList<double>>? rolls, string supportId)
        => rolls is not null && rolls.TryGetValue(supportId, out IReadOnlyList<double>? values) && values.Count > 0
            ? values
            : null;

    private static void Merge(Dictionary<string, EffectiveSupport> map, EffectiveSupport candidate)
    {
        if (!map.TryGetValue(candidate.Support.Id, out EffectiveSupport? current))
        {
            map[candidate.Support.Id] = candidate;
            return;
        }

        // A9：同一 support.Id 保留等级高者；等级相同优先覆盖率更高者（常驻优于轮换）
        if (candidate.Level > current.Level
            || (candidate.Level == current.Level && candidate.EffectiveCoverage > current.EffectiveCoverage))
        {
            map[candidate.Support.Id] = candidate;
        }
    }
}
