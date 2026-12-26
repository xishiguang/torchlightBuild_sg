namespace TorchlightBuild.Core.Affix;

/// <summary>
/// 内置示例词条（占位数据）。
/// <para>
/// 用途：让词条库、标签过滤、t 阶区间与聚合规则在骨架阶段即可运行和测试。
/// 这里的所有数值都是<b>占位示例</b>，不是游戏真实数值；后续接入真实数据时应整体替换或通过
/// <see cref="AffixLibrary.Import"/> 导入，并保持同样的 5 档 t 阶结构。
/// </para>
/// </summary>
public static class AffixSeedData
{
    /// <summary>构造全部示例词条定义（每次调用返回新实例）。</summary>
    public static IReadOnlyList<AffixDefinition> CreateDefinitions() => new List<AffixDefinition>
    {
        // ---------- 装备（通用，不区分位置） ----------
        new(
            id: "equip.strength",
            name: "力量",
            stat: StatKeys.Strength,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Flat,
            tags: new[] { AffixTags.Equipment },
            tierRanges: Tiers(R(30, 34), R(24, 28), R(18, 22), R(14, 16), R(10, 12))),

        new(
            id: "equip.intelligence",
            name: "智慧",
            stat: StatKeys.Intelligence,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Flat,
            tags: new[] { AffixTags.Equipment },
            tierRanges: Tiers(R(30, 34), R(24, 28), R(18, 22), R(14, 16), R(10, 12))),

        new(
            id: "equip.life.flat",
            name: "最大生命",
            stat: StatKeys.MaxLife,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Flat,
            tags: new[] { AffixTags.Equipment },
            tierRanges: Tiers(R(140, 160), R(110, 125), R(80, 95), R(60, 70), R(40, 50))),

        new(
            id: "equip.life.percent",
            name: "最大生命（百分比）",
            stat: StatKeys.MaxLife,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Equipment },
            tierRanges: Tiers(R(12, 14), R(10, 11), R(8, 9), R(6, 7), R(4, 5))),

        new(
            id: "equip.fire-res.flat",
            name: "火焰抗性",
            stat: StatKeys.FireResistance,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Flat,
            tags: new[] { AffixTags.Equipment },
            tierRanges: Tiers(R(24, 28), R(18, 22), R(14, 16), R(10, 12), R(6, 8))),

        // ---------- 装备（带位置标签） ----------
        new(
            id: "equip.dagger.crit-chance",
            name: "匕首·暴击率",
            stat: StatKeys.CritChance,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Flat,
            tags: new[] { AffixTags.Equipment, AffixTags.Dagger },
            tierRanges: Tiers(R(11, 13), R(9, 10), R(7, 8), R(5, 6), R(3, 4))),

        new(
            id: "equip.staff.spell-damage.percent",
            name: "法杖·法术伤害提升",
            stat: StatKeys.SpellDamage,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Equipment, AffixTags.Staff },
            tierRanges: Tiers(R(26, 30), R(21, 24), R(16, 19), R(12, 14), R(8, 10))),

        // ---------- 天赋 ----------
        new(
            id: "talent.damage.percent",
            name: "伤害提升",
            stat: StatKeys.Damage,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Talent },
            tierRanges: Tiers(R(19, 22), R(15, 17), R(11, 13), R(8, 9), R(5, 6))),

        new(
            id: "talent.life.percent",
            name: "最大生命提升",
            stat: StatKeys.MaxLife,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Talent },
            tierRanges: Tiers(R(11, 13), R(9, 10), R(7, 8), R(5, 6), R(3, 4))),

        // ---------- 追忆（额外词条示例） ----------
        new(
            id: "reminiscence.extra-damage.percent",
            name: "追忆·额外伤害",
            stat: StatKeys.Damage,
            kind: AffixKind.Extra,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Reminiscence },
            tierRanges: Tiers(R(12, 14), R(9, 11), R(7, 8), R(5, 6), R(3, 4))),

        // ---------- 神格（额外词条示例） ----------
        new(
            id: "divinity.extra-life.percent",
            name: "神格·额外最大生命",
            stat: StatKeys.MaxLife,
            kind: AffixKind.Extra,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Divinity },
            tierRanges: Tiers(R(11, 13), R(9, 10), R(7, 8), R(5, 6), R(3, 4))),

        // ---------- 天命 / 宠物 ----------
        new(
            id: "destiny.pet-damage.percent",
            name: "天命·宠物伤害提升",
            stat: StatKeys.PetDamage,
            kind: AffixKind.Normal,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Destiny },
            tierRanges: Tiers(R(23, 26), R(18, 21), R(14, 16), R(10, 12), R(6, 8))),

        new(
            id: "pet.extra-damage.percent",
            name: "宠物·额外伤害",
            stat: StatKeys.PetDamage,
            kind: AffixKind.Extra,
            valueType: AffixValueType.Percent,
            tags: new[] { AffixTags.Pet },
            tierRanges: Tiers(R(14, 16), R(11, 13), R(8, 10), R(6, 7), R(4, 5))),
    };

    private static AffixRange R(double min, double max) => new(min, max);

    /// <summary>按 t0+、t0、t1、t2、t3 的顺序构造 5 档区间。</summary>
    private static IReadOnlyDictionary<AffixTier, AffixRange> Tiers(
        AffixRange t0Plus, AffixRange t0, AffixRange t1, AffixRange t2, AffixRange t3)
        => new Dictionary<AffixTier, AffixRange>
        {
            [AffixTier.T0Plus] = t0Plus,
            [AffixTier.T0] = t0,
            [AffixTier.T1] = t1,
            [AffixTier.T2] = t2,
            [AffixTier.T3] = t3,
        };
}
