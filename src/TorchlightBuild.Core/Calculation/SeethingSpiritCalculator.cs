using System.Globalization;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>狂人2·怒影：玩家本体与愠怒之灵的最终 DPS、覆盖率、怒气收支结果。</summary>
public sealed record SeethingSpiritCalculationResult(
    bool HasSpirit,
    bool SpiritSkillEligible,
    bool PlayerDisarmed,
    double PlayerDps,
    double SpiritDps,
    double TotalDps,
    double SpiritUptimePercent,
    double SpiritAttackSpeed,
    double SpiritCastRate,
    double BodyAttackSpeed,
    double DoubleDamageChancePercent,
    double MaxLife,
    double RageGainPerSecond,
    double RageSpendPerSecond,
    double NetRagePerSecond,
    double RageInfusionStacks,
    double RageGainBonusPercent,
    double SplitFormRageGainPercent,
    double SpiritRageGainPerSecond,
    double StarfallWastelandGainPerSecond,
    double HysteriaSelfDamageGainPerSecond,
    bool HasStarfallWasteland,
    bool HasOffering,
    bool HasOnslaught,
    bool HasRageInfusion,
    IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Rows);

/// <summary>
/// 狂人2·怒影的玩家本体 / 愠怒之灵结算。
/// <para>
/// 灵体口径（用户确认）：完全继承玩家本体。因此以玩家当前主技能的 DpsResult 为基础，
/// 再应用来源专属乘区：献身仪典的灵体伤害、盛怒之下的灵体攻速 -30% 与覆盖率、
/// 玩家自身增伤 / 缴械；通用的怒气增伤、暴气增伤、双倍几率等已通过 HeroTraitEffects 进入本体 DPS。
/// </para>
/// </summary>
public static class SeethingSpiritCalculator
{
    public static SeethingSpiritCalculationResult Calculate(
        HeroTraitSnapshot? snapshot,
        DpsResult? bodyDps,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        Skill? selectedSkill,
        int selectedSkillLevel,
        SkillHitMode skillHitMode,
        double actualProjectileCount,
        IReadOnlyList<(Skill Support, int Level)>? supports,
        double maxLife,
        double maxShield,
        SkillShotProfile? playerShot)
    {
        ArgumentNullException.ThrowIfNull(stats);

        SeethingSilhouetteValues values = SeethingSilhouetteTraitCalculator.Evaluate(snapshot);
        if (!values.IsActive || snapshot is null)
        {
            return Empty();
        }

        bool spiritEligible = SeethingSilhouetteTraitCalculator.IsSpiritSkillEligible(selectedSkill, values.HasStarfallWasteland);
        bool isAttackSkill = selectedSkill is not null && selectedSkill.HasTag("攻击");
        double bodyDpsValue = bodyDps is { HasSkill: true } ? Math.Max(0, bodyDps.TotalDps) : 0;
        double bodyAttackSpeed = bodyDps is { HasSkill: true, IsAttackSkill: true } ? Math.Max(0, bodyDps.Speed) : 0;

        double doubleChance = Math.Clamp(
            stats.TryGetValue(CalcAffixStatRow.DoubleDamageChance, out StatAffixResult? doubleRow) ? doubleRow.ResultValue : 0,
            0, 100);
        double missingLife = Math.Clamp(snapshot.MissingLifePercent, 0, 100);

        // 玩家本体：盛怒之下的“玩家自身”额外伤害只作用于本体；献身仪典缴械（仅攻击技能）使本体 DPS 归零。
        double playerMultiplier = 1.0 + values.OnslaughtPlayerDamagePercent / 100.0;
        bool playerDisarmed = values.PlayerDisarmed && isAttackSkill;
        double playerDps = playerDisarmed ? 0 : bodyDpsValue * playerMultiplier;

        // 灵体：复制本体 DPS；献身只加灵体伤害；盛怒只降低灵体攻击速度并应用存在覆盖率。
        double spiritSpeedFactor = values.HasOnslaught ? 1.0 + values.SpiritAttackSpeedPenaltyPercent / 100.0 : 1.0;
        double spiritAttackSpeed = spiritEligible ? bodyAttackSpeed * spiritSpeedFactor : 0;
        double spiritUptime = 0;
        if (snapshot.IsBerserk && spiritEligible)
        {
            if (values.HasOffering)
            {
                spiritUptime = 1.0;
            }
            else if (values.HasOnslaught)
            {
                // 盛怒之下：使用近战核心技能后灵体出现并持续 N 秒，再次使用刷新。用主技能攻速估算持续覆盖率；
                // 星坠荒原远程形态需要另有近战核心技能触发，本计算器按当前主技能攻速作持续触发估算。
                spiritUptime = Math.Clamp(values.SpiritDurationSeconds * bodyAttackSpeed, 0, 1);
            }
        }

        double spiritDamageMultiplier = 1.0 + (values.HasOffering ? values.OfferingSpiritDamagePercent : 0) / 100.0;
        double starfallProjectileFactor = 1.0;
        if (values.HasStarfallWasteland && selectedSkill is not null && playerShot is not null)
        {
            SkillShotProfile spiritShot = SkillShotProfileResolver.Resolve(
                selectedSkill, selectedSkillLevel, skillHitMode, actualProjectileCount + 1, supports);
            if (playerShot.EffectiveHitFactor > 1e-9)
            {
                starfallProjectileFactor = spiritShot.EffectiveHitFactor / playerShot.EffectiveHitFactor;
            }
        }

        double spiritDps = bodyDpsValue
            * spiritDamageMultiplier
            * spiritSpeedFactor
            * spiritUptime
            * starfallProjectileFactor;
        double spiritCastRate = spiritAttackSpeed * spiritUptime;
        double totalDps = playerDps + spiritDps;

        // ---------- 怒气收支 ----------
        bool playerUsesMeleeAttack = selectedSkill is not null
            && selectedSkill.HasTag("攻击")
            && selectedSkill.HasTag("近战");
        bool playerAttacks = playerUsesMeleeAttack && !(values.PlayerDisarmed && isAttackSkill);
        double meleeAttackRate = playerAttacks ? bodyAttackSpeed : 0;

        double naturalDrain = snapshot.IsBerserk && !values.NoNaturalRageDrain ? 10.0 : 0.0;
        double meleeSpend = snapshot.IsBerserk
            ? 10.0 * values.MeleeRageCostFactor * meleeAttackRate
            : 0.0;
        double meleeGain = !snapshot.IsBerserk ? 10.0 * meleeAttackRate : 0.0;

        double growingAngerCastRate = values.HasGrowingAnger && values.GrowingAngerIntervalSeconds > 0
            ? Math.Min(spiritCastRate, 1.0 / values.GrowingAngerIntervalSeconds)
            : 0.0;
        double spiritRageGain = values.HasGrowingAnger
            ? growingAngerCastRate * values.RagePerSpiritSkill * (1.0 + doubleChance / 100.0)
            : 0.0;
        double starfallGain = values.HasStarfallWasteland ? 15.0 * spiritCastRate : 0.0;

        double hysteriaSelfDamageGain = 0;
        if (values.HasHysteria && values.HasOffering && snapshot.IsBerserk
            && values.OfferingSelfDamagePercentPerTick > 0 && values.OfferingSelfDamageTickSeconds > 0)
        {
            double currentLife = Math.Max(0, maxLife * (1.0 - missingLife / 100.0));
            double damagePerSecond = currentLife * (values.OfferingSelfDamagePercentPerTick / 100.0) / values.OfferingSelfDamageTickSeconds;
            double threshold = 0.03 * Math.Max(0, maxLife + maxShield);
            if (threshold > 1e-9)
            {
                hysteriaSelfDamageGain = damagePerSecond / threshold;
            }
        }

        double ancientLifeCostPerSecond = 0;
        double ancientLifeConsumeGain = 0;
        double ancientIncomingDamagePercent = 0;
        bool hasAncientHatred = string.Equals(snapshot.SelectedRevivalAffixId, SeethingSilhouetteTraitCalculator.AncientHatredId, StringComparison.Ordinal);
        if (hasAncientHatred)
        {
            double currentLife = Math.Max(0, maxLife * (1.0 - missingLife / 100.0));
            ancientLifeCostPerSecond = 0.30 * currentLife * spiritCastRate;
            if (values.HasHysteria && maxLife > 1e-9)
            {
                // 每消耗 3% 最大生命 +1 怒气；每次灵体技能消耗 30% 当前生命。
                ancientLifeConsumeGain = (0.30 * currentLife / (0.03 * maxLife)) * spiritCastRate;
            }

            // 2 秒内每用一次灵体攻击技能，玩家自身受到的击中伤害额外 +3%，最多 30%。
            ancientIncomingDamagePercent = Math.Min(30.0, 3.0 * Math.Min(10.0, 2.0 * spiritCastRate));
        }

        double splitFormRageGain = 0;
        if (values.HasSplitForm && maxLife > 0)
        {
            splitFormRageGain = Math.Floor(maxLife / 40.0) * values.RageGainPercentPer40Life;
        }

        double rawGain = meleeGain + spiritRageGain + starfallGain + hysteriaSelfDamageGain + ancientLifeConsumeGain;
        double gainBonusPercent = splitFormRageGain + values.RageGainBonusPercent;
        double totalGain = rawGain * (1.0 + gainBonusPercent / 100.0);
        double totalSpend = naturalDrain + meleeSpend;
        double netRage = totalGain - totalSpend;

        string itemTitle = $"英雄特性 · {snapshot.HeroName} · {snapshot.TraitName}";
        var rows = BuildRows(
            values, snapshot, itemTitle, spiritEligible, bodyDpsValue, playerDps, spiritDps, totalDps, spiritUptime,
            spiritAttackSpeed, spiritCastRate, bodyAttackSpeed, doubleChance,
            spiritDamageMultiplier, spiritSpeedFactor, starfallProjectileFactor,
            playerMultiplier, playerDisarmed,
            totalGain, totalSpend, netRage, values.RageInfusionStacks,
            gainBonusPercent, splitFormRageGain, spiritRageGain, starfallGain,
            hysteriaSelfDamageGain, naturalDrain, meleeSpend, meleeGain,
            ancientLifeConsumeGain, ancientIncomingDamagePercent, ancientLifeCostPerSecond);

        return new SeethingSpiritCalculationResult(
            HasSpirit: (values.HasOffering || values.HasOnslaught) && spiritEligible && snapshot.IsBerserk && spiritUptime > 0,
            SpiritSkillEligible: spiritEligible,
            PlayerDisarmed: playerDisarmed,
            PlayerDps: playerDps,
            SpiritDps: spiritDps,
            TotalDps: totalDps,
            SpiritUptimePercent: spiritUptime * 100.0,
            SpiritAttackSpeed: spiritAttackSpeed,
            SpiritCastRate: spiritCastRate,
            BodyAttackSpeed: bodyAttackSpeed,
            DoubleDamageChancePercent: doubleChance,
            MaxLife: maxLife,
            RageGainPerSecond: totalGain,
            RageSpendPerSecond: totalSpend,
            NetRagePerSecond: netRage,
            RageInfusionStacks: values.RageInfusionStacks,
            RageGainBonusPercent: gainBonusPercent,
            SplitFormRageGainPercent: splitFormRageGain,
            SpiritRageGainPerSecond: spiritRageGain,
            StarfallWastelandGainPerSecond: starfallGain,
            HysteriaSelfDamageGainPerSecond: hysteriaSelfDamageGain,
            HasStarfallWasteland: values.HasStarfallWasteland,
            HasOffering: values.HasOffering,
            HasOnslaught: values.HasOnslaught,
            HasRageInfusion: values.HasRageInfusion,
            Rows: rows);

        static SeethingSpiritCalculationResult Empty()
            => new(
                false, false, false, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                false, false, false, false, new Dictionary<CalcAffixStatRow, StatAffixResult>());
    }

    private static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildRows(
        SeethingSilhouetteValues values,
        HeroTraitSnapshot snapshot,
        string itemTitle,
        bool spiritEligible,
        double bodyDps,
        double playerDps,
        double spiritDps,
        double totalDps,
        double spiritUptime,
        double spiritAttackSpeed,
        double spiritCastRate,
        double bodyAttackSpeed,
        double doubleChance,
        double spiritDamageMultiplier,
        double spiritSpeedFactor,
        double starfallProjectileFactor,
        double playerMultiplier,
        bool playerDisarmed,
        double totalGain,
        double totalSpend,
        double netRage,
        double infusionStacks,
        double gainBonusPercent,
        double splitFormRageGain,
        double spiritRageGain,
        double starfallGain,
        double hysteriaGain,
        double naturalDrain,
        double meleeSpend,
        double meleeGain,
        double ancientLifeConsumeGain,
        double ancientIncomingDamagePercent,
        double ancientLifeCostPerSecond)
    {
        string playerText = playerDisarmed ? "0（缴械）" : DpsCalculator.FormatDps(playerDps);
        string totalText = DpsCalculator.FormatDps(totalDps);
        string uptimeText = Num(spiritUptime * 100.0) + "%";
        string spiritSpeedText = spiritEligible ? Num(spiritAttackSpeed) + " 次/秒" : "--";
        string rageText = $"获得 {Num(totalGain)} / 消耗 {Num(totalSpend)} / 净值 {Signed(netRage)} 每秒";

        var playerContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "怒影",
                $"玩家本体 DPS（复制本体技能；{BodyNote(playerDisarmed, playerMultiplier)}）",
                StatAffixContributionKind.Flat, playerDps, "玩家秒伤"),
        };
        var spiritContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", $"Lv.{Math.Max(values.OfferingRank, values.OnslaughtRank)}",
                values.HasOffering ? "献身仪典" : "盛怒之下",
                $"灵体复制本体 DPS × 来源增伤 {Num(spiritDamageMultiplier)} × 攻速系数 {Num(spiritSpeedFactor)} × 覆盖率 {Num(spiritUptime)} × 投射物系数 {Num(starfallProjectileFactor)}",
                StatAffixContributionKind.Flat, spiritDps, "灵体秒伤"),
        };
        if (values.HasStarfallWasteland)
        {
            spiritContribs.Add(Make(itemTitle, "复苏", "目击星坠的荒原", "怒影",
                "灵体改为远程攻击投射物技能；+1 投射物 / +1 直射弹射 / +1 直射穿透 / +11% 投射物尺寸 / 33% 返回；单目标 DPS 已计入 +1 投射物与技能切换，其余为多目标效果",
                StatAffixContributionKind.Flat, 0, "星坠荒原"));
        }
        var totalContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "合计", "—", "怒影", $"玩家 {playerText} + 灵体 {DpsCalculator.FormatDps(spiritDps)}", StatAffixContributionKind.Flat, totalDps, "合计秒伤"),
        };
        var uptimeContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "45 级", values.HasOffering ? $"Lv.{values.OfferingRank}" : $"Lv.{values.OnslaughtRank}",
                values.HasOffering ? "献身仪典" : "盛怒之下",
                values.HasOffering
                    ? "献身仪典：暴气状态下愠怒之灵一直存在"
                    : $"盛怒之下：持续 {Num(values.SpiritDurationSeconds)} 秒，按主技能攻速 {Num(bodyAttackSpeed)} 折算覆盖率",
                StatAffixContributionKind.Flat, spiritUptime * 100.0, "灵体覆盖率"),
        };
        var speedContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "灵体", "—", "怒影",
                $"继承本体攻击速度 {Num(bodyAttackSpeed)} × 盛怒攻速系数 {Num(spiritSpeedFactor)}",
                StatAffixContributionKind.Flat, spiritAttackSpeed, "灵体攻速"),
        };
        var rageContribs = new List<StatAffixContribution>
        {
            Make(itemTitle, "基础", $"Lv.{values.BaseTraitRank}", "怒影",
                $"未暴气近战攻击 +10/次；暴气近战攻击 {Num(-10 * values.MeleeRageCostFactor)}/次；自然消耗 {Num(-naturalDrain)}/秒；实际近战基础收支中已含实际本体攻击速度",
                StatAffixContributionKind.Flat, meleeGain - meleeSpend - naturalDrain, "基础怒气"),
            Make(itemTitle, "45 级", $"Lv.{Math.Max(values.OfferingRank, values.OnslaughtRank)}",
                values.HasOffering ? "献身仪典" : "盛怒之下",
                values.NoNaturalRageDrain ? "盛怒之下：不再自然消耗怒气，近战攻击怒气消耗减半" : "献身仪典：不改变基础怒气消耗",
                StatAffixContributionKind.Flat, 0, "怒气规则"),
        };
        if (values.HasGrowingAnger)
        {
            rageContribs.Add(Make(itemTitle, "60 级", $"Lv.{values.GrowingAngerRank}", "孕育挥发",
                $"灵体每次使用技能 +{Num(values.RagePerSpiritSkill)} 怒气，双倍伤害时翻倍，0.03 秒间隔；期望双倍几率 {Num(doubleChance)}%；平均 +{Num(spiritRageGain)}/秒",
                StatAffixContributionKind.Flat, spiritRageGain, "孕育挥发"));
        }

        if (values.HasStarfallWasteland)
        {
            rageContribs.Add(Make(itemTitle, "复苏", "目击星坠的荒原", "怒影",
                $"灵体使用远程技能 +15 怒气/次；平均 +{Num(starfallGain)}/秒",
                StatAffixContributionKind.Flat, starfallGain, "星坠荒原"));
        }

        if (hysteriaGain > 0)
        {
            rageContribs.Add(Make(itemTitle, "60 级", $"Lv.{values.HysteriaRank}", "歇斯底里",
                $"献身仪典自伤约 {Num(hysteriaGain)} 怒气/秒（按当前生命与最大生命+护盾 3% 阈值折算）",
                StatAffixContributionKind.Flat, hysteriaGain, "自伤回怒"));
        }

        if (ancientLifeConsumeGain > 0 || ancientIncomingDamagePercent > 0)
        {
            rageContribs.Add(Make(itemTitle, "复苏", "先古憎恶", "怒影",
                $"灵体每次技能消耗 30% 当前生命，按此折算约 {Num(ancientLifeCostPerSecond)} 最大生命/秒；消耗生命触发歇斯底里 +{Num(ancientLifeConsumeGain)} 怒气/秒；2 秒内灵体攻击使玩家受击伤害额外 +{Num(ancientIncomingDamagePercent)}%（上限 30%）",
                StatAffixContributionKind.Flat, ancientLifeConsumeGain, "先古憎恶"));
        }

        if (splitFormRageGain > 0 || values.RageGainBonusPercent > 0)
        {
            rageContribs.Add(Make(itemTitle, "75 级", "—", "怒影",
                $"怒气获取加成：分裂之形 +{Num(splitFormRageGain)}% + 斗气化形 +{Num(values.RageGainBonusPercent)}% = +{Num(gainBonusPercent)}%",
                StatAffixContributionKind.Percent, gainBonusPercent, "怒气获取"));
        }

        if (infusionStacks > 0)
        {
            rageContribs.Add(Make(itemTitle, "75 级", $"Lv.{values.RageInfusionRank}", "斗气化形",
                $"最近 4 秒获得怒气 {Num(snapshot.RecentRageGained)} → {Num(infusionStacks)} 层（每 25 点一层，每层额外 +5% 伤害）",
                StatAffixContributionKind.Flat, infusionStacks, "斗气化形层数"));
        }

        var rows = new Dictionary<CalcAffixStatRow, StatAffixResult>
        {
            [CalcAffixStatRow.SeethingPlayerDps] = CreateRow(
                CalcAffixStatRow.SeethingPlayerDps, "怒影·玩家秒伤", playerText, playerDps,
                "玩家本体", playerDisarmed ? "献身仪典缴械，本体攻击技能 DPS 为 0" : $"本体 DPS × 盛怒玩家增伤 {Num(playerMultiplier)}",
                playerContribs,
                "盛怒之下的额外玩家伤害只作用于本体；献身仪典暴气时缴械（斗气化形维持 5 秒后解除）。"),
            [CalcAffixStatRow.SeethingSpiritDps] = CreateRow(
                CalcAffixStatRow.SeethingSpiritDps, "愠怒之灵秒伤", DpsCalculator.FormatDps(spiritDps), spiritDps,
                "复制玩家本体", $"本体 DPS {DpsCalculator.FormatDps(bodyDps)} × 来源增伤 {Num(spiritDamageMultiplier)} × 攻速系数 {Num(spiritSpeedFactor)} × 覆盖率 {Num(spiritUptime)} × 投射物系数 {Num(starfallProjectileFactor)}",
                spiritContribs,
                "愠怒之灵完全继承玩家本体；盛怒之下持续 1/1.5/2/2/2 秒并额外 -30% 灵体攻速；献身仪典额外 +20~40% 灵体伤害。"),
            [CalcAffixStatRow.SeethingTotalDps] = CreateRow(
                CalcAffixStatRow.SeethingTotalDps, "怒影·合计秒伤", totalText, totalDps,
                "玩家 + 灵体", $"玩家 {playerText} + 灵体 {DpsCalculator.FormatDps(spiritDps)}",
                totalContribs,
                "合计 DPS = 玩家自身 DPS + 愠怒之灵 DPS。"),
            [CalcAffixStatRow.SeethingSpiritUptime] = CreateRow(
                CalcAffixStatRow.SeethingSpiritUptime, "愠怒之灵覆盖率", uptimeText, spiritUptime * 100.0,
                "暴气状态下的存在覆盖率", values.HasOffering
                    ? "献身仪典：暴气期间始终存在"
                    : $"盛怒之下：持续 {Num(values.SpiritDurationSeconds)} 秒，由近战核心技能刷新；主技能攻速 {Num(bodyAttackSpeed)} 次/秒",
                uptimeContribs,
                "献身仪典覆盖率 = 100%（暴气期间）；盛怒之下覆盖率 = min(100%, 灵体持续时间 × 主技能攻击速度)。星坠荒原远程形态需要另有近战核心技能触发，当前按所选主技能攻速估算覆盖率。"),
            [CalcAffixStatRow.SeethingSpiritAttackSpeed] = CreateRow(
                CalcAffixStatRow.SeethingSpiritAttackSpeed, "愠怒之灵攻速", spiritSpeedText, spiritAttackSpeed,
                "继承本体攻击速度", $"本体攻击速度 {Num(bodyAttackSpeed)} × 盛怒攻速系数 {Num(spiritSpeedFactor)}",
                speedContribs,
                "愠怒之灵完全继承玩家本体攻击速度；献身仪典无攻速惩罚，盛怒之下额外 -30% 灵体攻速；当前技能不可由灵体使用时显示 --。"),
            [CalcAffixStatRow.SeethingRageFlow] = CreateRow(
                CalcAffixStatRow.SeethingRageFlow, "怒影怒气收支", rageText, netRage,
                "怒气获得 / 消耗", $"获得 {Num(totalGain)}、消耗 {Num(totalSpend)}、净值 {Signed(netRage)} 每秒；最近 4 秒获得 {Num(snapshot.RecentRageGained)}",
                rageContribs,
                "怒气收支为当前快照的期望值：近战攻击/灵体技能/星坠荒原/自伤按当前攻击速度与覆盖率折算；不自动模拟怒气随时间变化与暴气进入/退出时间轴。"),
        };
        return rows;
    }

    private static string BodyNote(bool disarmed, double multiplier)
        => disarmed ? "缴械" : multiplier > 1.0001 ? $"盛怒玩家增伤 ×{multiplier:0.###}" : "继承本体";

    private static StatAffixContribution Make(
        string itemTitle, string slot, string tierBadge, string affixName, string text,
        StatAffixContributionKind kind, double value, string label)
        => new("角色", itemTitle, "怒影", slot, tierBadge, affixName, text, kind, value, 1, CustomLabel: label);

    private static StatAffixResult CreateRow(
        CalcAffixStatRow row, string name, string valueText, double resultValue, string baseLabel, string baseFormulaText,
        IReadOnlyList<StatAffixContribution> contributions, string formulaHint)
    {
        return new StatAffixResult(
            row, name, valueText, resultValue, resultValue, resultValue, 1.0,
            baseLabel, valueText, baseFormulaText,
            "特性 / 灵体", formulaHint, string.Empty,
            "当前结果", string.Empty, string.Empty,
            name, baseFormulaText,
            formulaHint,
            "当前英雄特性或灵体未启用时该行不显示。",
            contributions);
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) return "0";
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value)
        => (value >= 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture);
}
