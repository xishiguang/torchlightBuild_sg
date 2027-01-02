using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>单个特殊弹药槽在期望模型中的表现。</summary>
public sealed record RangerSpecialAmmoSlotExpectation(
    int SlotIndex,
    string SlotTitle,
    Skill? Support,
    int Level,
    int Tier,
    IReadOnlyList<double>? Rolls,
    bool MatchesSkill,
    double PerAmmoProbability,
    double ExpectedActivationsPerAttack)
{
    /// <summary>该槽辅助对当前技能的期望覆盖（每次攻击的期望生效次数）。</summary>
    public double EffectiveCoverage => MatchesSkill ? ExpectedActivationsPerAttack : 0;
}

/// <summary>
/// 枪1「荣光游侠」弹药循环期望模型（按用户 2027-01-02 口径）：
/// <list type="number">
///   <item>弹匣容量 6；弹匣为空时禁用投射物技能；每次装填只装 1 颗弹药。</item>
///   <item>装填间隔 ≤ 每次攻击的弹药消耗用时（普通射击为攻击间隔）时可一直持续攻击，
///         否则弹匣打空后必须等整匣装填完成才能继续攻击。</item>
///   <item>魔术射击期间装填间隔固定为 1 帧 = 1/30 秒。</item>
///   <item>顺序装填：特殊弹药按已配置槽位顺序（0 → 1 → 2）循环。</item>
///   <item>每次攻击消耗 1 颗弹药，魔术射击期间消耗 3 颗（倾泻为整匣）；消耗特殊弹药才获得对应辅助加成
///         （须能辅助当前技能）与「消耗特殊弹药时」的特性加成，普通弹药无加成。</item>
///   <item>全部伤害按期望值结算。</item>
/// </list>
/// </summary>
public sealed record RangerSpecialAmmoModel(
    double Speed,
    double AttackIntervalSeconds,
    double ReloadIntervalOutsideSeconds,
    double ReloadIntervalInsideSeconds,
    bool ContinuousOutside,
    bool ContinuousInside,
    double FireFractionOutside,
    double FireFractionInside,
    double SpecialChance,
    double MagicShotUptime,
    double MagicShotDurationSeconds,
    double FireUptime,
    double OutsideAttackFraction,
    double InsideAttackFraction,
    double AmmoPerShotOutside,
    double AmmoPerShotInside,
    double ExpectedSpecialAmmoPerAttack,
    double ExpectedSpecialAmmoPerShot,
    IReadOnlyList<RangerSpecialAmmoSlotExpectation> SlotExpectations)
{
    /// <summary>魔术射击期间每颗弹药的装填间隔：1 帧 = 1/30 秒（用户 2027-01-02 纠正口径）。</summary>
    public const double MagicShotReloadIntervalSeconds = 1.0 / 30.0;

    /// <summary>按当前快照与速度计算弹药循环期望模型。</summary>
    public static RangerSpecialAmmoModel Evaluate(
        HeroTraitSnapshot? traits,
        IReadOnlyList<RangerSpecialAmmoSupportSnapshot?>? ammoSupports,
        Skill? selectedSkill,
        double speed,
        double speedBonusFraction,
        SkillDatabase? database = null)
    {
        RangerOfGloryValues values = RangerOfGloryTraitCalculator.Evaluate(traits);
        SkillDatabase db = database ?? SkillDatabase.Default;
        double capacity = values.MagazineCapacity;
        speed = Math.Max(0, speed);
        double attackInterval = speed > 1e-9 ? 1.0 / speed : double.PositiveInfinity;

        // 基础 0.6 秒装满 6 发 → 每颗弹药的装填间隔；攻击 / 施法速度加成的 150% 作用于装填速度。
        double reloadSpeedFactor = Math.Max(0.05, 1.0 + 1.5 * speedBonusFraction);
        double fullReloadSeconds = RangerOfGloryTraitCalculator.ReloadBaseSeconds / reloadSpeedFactor;
        double reloadIntervalOutside = fullReloadSeconds / capacity;
        double reloadIntervalInside = MagicShotReloadIntervalSeconds;

        double ammoOutside = RangerOfGloryTraitCalculator.NormalAmmoPerShot;
        double ammoInside = values.HasCleave ? capacity : RangerOfGloryTraitCalculator.MagicShotAmmoPerShot;
        double shotsPerCycleOutside = capacity / ammoOutside;
        double shotsPerCycleInside = capacity / ammoInside;

        bool continuousOutside = speed > 1e-9
            && ammoOutside * reloadIntervalOutside <= attackInterval + 1e-12;
        bool continuousInside = speed > 1e-9
            && ammoInside * reloadIntervalInside <= attackInterval + 1e-12;

        double fireFractionOutside = speed <= 1e-9 ? 0
            : continuousOutside ? 1.0
            : (shotsPerCycleOutside * attackInterval) / (shotsPerCycleOutside * attackInterval + capacity * reloadIntervalOutside);
        double fireFractionInside = speed <= 1e-9 ? 0
            : continuousInside ? 1.0
            : (shotsPerCycleInside * attackInterval) / (shotsPerCycleInside * attackInterval + capacity * reloadIntervalInside);

        double specialChance = 0;
        if (values.HasAmmoExpert)
        {
            specialChance = 0.30;
            if (values.HasArtificialMoon)
            {
                specialChance += RangerOfGloryTraitCalculator.ArtificialMoonSpecialAmmoChancePercent / 100.0;
            }

            if (values.HasRapidTrigger)
            {
                specialChance += values.RapidTriggerSpeedPercent / 100.0 * speedBonusFraction;
            }

            specialChance = Math.Clamp(specialChance, 0, 1);
        }

        bool hasMagicShot = values.HasAmmoExpert;
        double baseMagicDuration = RangerOfGloryTraitCalculator.MagicShotBaseDurationSeconds
            * (1.0 + (values.HasArtificialMoon ? RangerOfGloryTraitCalculator.ArtificialMoonMagicShotDurationPercent / 100.0 : 0));
        double extensionPerSpecial = values.HasEternal ? values.EternalExtensionSeconds : 0;
        double effectiveSpeedInside = speed * fireFractionInside;
        double extensionRateInside = hasMagicShot
            ? effectiveSpeedInside * (ammoInside * specialChance) * extensionPerSpecial
            : 0;
        double effectiveMagicDuration = extensionRateInside >= 1.0
            ? double.PositiveInfinity
            : baseMagicDuration / Math.Max(1e-9, 1.0 - extensionRateInside);

        double magicUptime = 0;
        if (hasMagicShot && specialChance > 0 && speed > 1e-9)
        {
            if (double.IsPositiveInfinity(effectiveMagicDuration)
                || effectiveMagicDuration >= RangerOfGloryTraitCalculator.MagicShotIntervalSeconds)
            {
                magicUptime = 1.0;
            }
            else
            {
                double specialRateOutside = speed * fireFractionOutside * specialChance;
                if (specialRateOutside > 1e-9)
                {
                    double waitAfterInterval = 1.0 / (RangerOfGloryTraitCalculator.MagicShotTriggerChance * specialRateOutside);
                    magicUptime = Math.Clamp(
                        effectiveMagicDuration / (RangerOfGloryTraitCalculator.MagicShotIntervalSeconds + waitAfterInterval),
                        0, 1);
                }
            }
        }

        double fireUptime = Math.Clamp((1.0 - magicUptime) * fireFractionOutside + magicUptime * fireFractionInside, 0, 1);
        double outsideAttackFraction = fireUptime > 1e-9 ? (1.0 - magicUptime) * fireFractionOutside / fireUptime : 0;
        double insideAttackFraction = fireUptime > 1e-9 ? magicUptime * fireFractionInside / fireUptime : 0;
        double expectedAmmoPerAttack = outsideAttackFraction * ammoOutside + insideAttackFraction * ammoInside;
        double expectedSpecialAmmoPerAttack = specialChance * expectedAmmoPerAttack;

        // 顺序装填：仅已配置辅助且在特性解锁范围内的槽位参与循环，按槽位序号 0 → 1 → 2 循环。
        IReadOnlyList<int> activeSlots = RangerSpecialAmmoSupportRules.ActiveSlotIndices(traits);
        var cycleSlots = new List<int>();
        foreach (int slot in activeSlots)
        {
            if (slot >= 0 && slot < (ammoSupports?.Count ?? 0)
                && ammoSupports![slot] is { SkillId: { Length: > 0 } })
            {
                cycleSlots.Add(slot);
            }
        }

        double perSlotProbability = cycleSlots.Count > 0 ? specialChance / cycleSlots.Count : 0;
        var slotExpectations = new List<RangerSpecialAmmoSlotExpectation>(cycleSlots.Count);
        foreach (int slot in cycleSlots)
        {
            RangerSpecialAmmoSupportSnapshot dto = ammoSupports![slot]!;
            Skill? support = dto.SkillId is { Length: > 0 } sid ? db.Find(sid) : null;
            bool matches = selectedSkill is not null && support is not null
                && SkillSupportRules.CanSupport(selectedSkill, support);
            slotExpectations.Add(new RangerSpecialAmmoSlotExpectation(
                slot,
                RangerSpecialAmmoSupportRules.SlotTitle(slot),
                support,
                dto.Level,
                dto.Tier,
                dto.Rolls,
                matches,
                perSlotProbability,
                perSlotProbability * expectedAmmoPerAttack));
        }

        return new RangerSpecialAmmoModel(
            speed,
            attackInterval,
            reloadIntervalOutside,
            reloadIntervalInside,
            continuousOutside,
            continuousInside,
            fireFractionOutside,
            fireFractionInside,
            specialChance,
            magicUptime,
            effectiveMagicDuration,
            fireUptime,
            outsideAttackFraction,
            insideAttackFraction,
            ammoOutside,
            ammoInside,
            expectedSpecialAmmoPerAttack,
            expectedSpecialAmmoPerAttack,
            slotExpectations);
    }

    /// <summary>
    /// 把期望生效的特殊弹药辅助转成有效辅助视图：
    /// 每颗弹药命中该槽辅助的概率为 <see cref="RangerSpecialAmmoSlotExpectation.PerAmmoProbability"/>，
    /// 每次攻击期望生效次数 = 概率 ×（非魔术射击 1 枚 + 魔术射击 3 枚的加权）。
    /// 生效次数 &gt; 1 时拆为若干个覆盖率 1 的条目 + 一个小数条目，使额外乘区按 (1 + X×覆盖率) 逐枚叠乘、
    /// 普通增伤按覆盖率线性累加，与「每枚特殊弹药独立生效」的期望一致。
    /// </summary>
    public IReadOnlyList<EffectiveSupport> ToEffectiveSupports()
    {
        var result = new List<EffectiveSupport>();
        foreach (RangerSpecialAmmoSlotExpectation slot in SlotExpectations)
        {
            if (!slot.MatchesSkill || slot.Support is null || slot.EffectiveCoverage <= 1e-9)
            {
                continue;
            }

            string label = $"特殊弹药 · {slot.SlotIndex + 1} 号槽";
            double remaining = Math.Min(slot.EffectiveCoverage, 10.0);
            int full = (int)Math.Floor(remaining + 1e-9);
            for (int i = 0; i < full; i++)
            {
                result.Add(new EffectiveSupport(
                    slot.Support, slot.Level, 1.0, true, label, slot.Tier, slot.Rolls,
                    label, "特殊弹药"));
            }

            double fraction = remaining - full;
            if (fraction > 1e-6)
            {
                result.Add(new EffectiveSupport(
                    slot.Support, slot.Level, fraction, true, label, slot.Tier, slot.Rolls,
                    label, "特殊弹药"));
            }
        }

        return result;
    }
}
