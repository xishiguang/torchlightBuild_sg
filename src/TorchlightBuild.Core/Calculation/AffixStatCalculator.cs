using System.Globalization;
using System.Text.RegularExpressions;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Calculation;

/// <summary>「计算」树中由 <see cref="AffixStatCalculator"/> 统一关联词缀的行（不含已由专项计算器处理的生命/护盾/魔力/四抗与生命池组合行）。</summary>
public enum CalcAffixStatRow
{
    /// <summary>核心 - 输出（综合输出倍率 = (1 + 通用增伤%) × 额外通用伤害乘区）。</summary>
    CoreOutput,

    /// <summary>核心 - 移动速度（6.5 × (1 + 提高%) × 额外乘区，米/秒）。</summary>
    MoveSpeed,

    /// <summary>核心 - 技能范围（基础 100% × (1 + 提高%) × 额外乘区）。</summary>
    SkillRange,

    /// <summary>生存 - 护甲（基础 0，含护甲值 / 该装备护甲值 / 护甲和闪避值）。</summary>
    Armor,

    /// <summary>生存 - 闪避（基础 0，含闪避值 / 该装备闪避值 / 护甲和闪避值）。</summary>
    Evasion,

    /// <summary>生存 - 减伤（通用「受到的伤害」负向词缀按乘区折算）。</summary>
    DamageReduction,

    /// <summary>生存 - 击中减伤（受到的元素/物理/攻击/法术等类型伤害负向词缀按乘区折算）。</summary>
    HitDamageReduction,

    /// <summary>生存 - 持续减伤（受到的持续伤害负向词缀按乘区折算）。</summary>
    DotDamageReduction,

    /// <summary>生存 - 每秒生命回复（由 RecoveryCalculator 填充）。</summary>
    LifeRegenPerSecond,

    /// <summary>生存 - 每秒魔力回复（由 RecoveryCalculator 填充）。</summary>
    ManaRegenPerSecond,

    /// <summary>生存 - 每秒护盾回复（由 RecoveryCalculator 填充）。</summary>
    ShieldRegenPerSecond,

    /// <summary>输出 - 法术伤害（「法术伤害」普通 + 额外增伤的综合增益%）。</summary>
    SpellDamage,

    /// <summary>输出 - 攻击伤害（「攻击伤害」普通 + 额外增伤的综合增益%）。</summary>
    AttackDamage,

    /// <summary>输出 - 凋零伤害（「凋零伤害」综合增伤%，并关联基础凋零点伤词缀）。</summary>
    WitherDamage,

    /// <summary>输出 - 点燃伤害（「点燃伤害」综合增伤%，并关联基础点燃点伤词缀）。</summary>
    IgniteDamage,

    /// <summary>输出 - 创伤伤害（「创伤伤害」综合增伤%，并关联基础创伤点伤词缀）。</summary>
    TraumaDamage,

    /// <summary>输出 - 力量。</summary>
    Strength,

    /// <summary>输出 - 智慧。</summary>
    Intelligence,

    /// <summary>输出 - 敏捷。</summary>
    Dexterity,

    /// <summary>输出 - 伤害加成（通用「伤害」非额外提高% 合计）。</summary>
    DamageBonus,

    /// <summary>输出 - 额外伤害加成（通用「伤害」额外词缀与双倍几率独立乘区相乘折算总增益%，双倍几率上限 100%）。</summary>
    ExtraDamageBonus,

    /// <summary>输出 - 双倍几率（双倍伤害几率百分点相加，上限 100%，独立乘区 1 + 几率/100）。</summary>
    DoubleDamageChance,

    /// <summary>输出 - 每秒施法速度（所选技能基础施法速度 × (1 + 提高%) × 额外乘区）。</summary>
    CastsPerSecond,

    /// <summary>输出 - 施法速度加成（含攻击与施法速度的非额外提高% 合计）。</summary>
    CastSpeedBonus,

    /// <summary>输出 - 额外施法速度加成（含攻击与施法速度的额外词缀相乘折算总增益%）。</summary>
    ExtraCastSpeedBonus,

    /// <summary>输出 - 法术暴击率（由法术暴击值换算：暴击率% = clamp(最终暴击值 ÷ 100, 0, 100)）。</summary>
    SpellCritChance,

    /// <summary>输出 - 法术暴击伤害（基础 150% + 法术/通用暴击伤害词缀百分点）。</summary>
    SpellCritDamage,

    /// <summary>输出 - 每秒攻击速度（武器基础攻击速度 ×（1 + 攻击速度提高%）× 额外乘区；攻击技能用）。</summary>
    AttackSpeed,

    /// <summary>输出 - 攻击暴击率（由攻击暴击值换算：基础暴击值取武器固有「N 暴击值」+ 固定攻击/通用暴击值，×（1 + 提高%）× 额外乘区，÷ 100 得暴击率%）。</summary>
    AttackCritChance,

    /// <summary>输出 - 攻击暴击伤害（基础 150% + 攻击/通用暴击伤害词缀百分点，额外词缀另乘）。</summary>
    AttackCritDamage,

    /// <summary>其他 - 光环效果（基础 100%，行值显示扣除 100% 后的净增益）。</summary>
    AuraEffect,

    /// <summary>其他 - 魔力封印补偿（基础 100%，行值显示扣除 100% 后的净增益）。</summary>
    ManaSealCompensation,

    /// <summary>其他 - 技能效果持续时间（基础 100%，行值显示扣除 100% 后的净增益）。</summary>
    SkillEffectDuration,

    /// <summary>其他 - 冷却回复速度（基础 100%，行值显示扣除 100% 后的净增益）。</summary>
    CooldownRecoverySpeed,

    /// <summary>其他 - 神赐冷却回复速度（基础 100%，行值显示扣除 100% 后的净增益；来自英雄特性 轮回 / 公正预言）。</summary>
    DivineGiftCooldownRecoverySpeed,

    /// <summary>其他 - 投射物数量（继承所选技能基础投射物数量，行值显示词缀带来的增量）。</summary>
    ProjectileCount,

    /// <summary>其他 - 冰结效果（基础 100%，行值显示扣除 100% 后的净增益；供冰结值增伤作为乘区系数）。</summary>
    FrostbiteEffect,

    /// <summary>其他 - 冰结值（行值直接显示最终冰结值 = 基础 10 + 通用「+N 冰结值上限」词缀合计，默认封顶 120，突破词缀时 200）。</summary>
    FrostbiteValue,

    /// <summary>其他 - 麻痹效果（基础 100%，行值显示扣除 100% 后的净增益；供麻痹增伤作为每层效果的倍率系数）。</summary>
    ParalysisEffect,

    /// <summary>其他 - 战吼技能冷却回复速度（基础 100%，行值显示扣除基础 100% 后的净增益）。</summary>
    WarcryCooldownRecoverySpeed,

    /// <summary>其他 - 战吼技能的效果（基础 100%，行值显示扣除基础 100% 后的净增益）。</summary>
    WarcryEffect,

    /// <summary>其他 - 战吼至少影响的敌人数量（固定加值合计；影响上限默认 8，核心天赋「大象无形」翻倍为 16；超过上限时行内显示）。</summary>
    WarcryMinEnemyCount,

    /// <summary>免疫 - 冰结（完全免疫或百分比避免合计 ≥100% 时行值显示「免疫」）。</summary>
    ImmuneFrostbite,
    /// <summary>免疫 - 冰封。</summary>
    ImmuneFreeze,
    /// <summary>免疫 - 瘫痪。</summary>
    ImmuneStun,
    /// <summary>免疫 - 击退。</summary>
    ImmuneKnockback,
    /// <summary>免疫 - 虚弱。</summary>
    ImmuneWeakness,
    /// <summary>免疫 - 减速。</summary>
    ImmuneSlow,
    /// <summary>免疫 - 嘲讽。</summary>
    ImmuneTaunt,
    /// <summary>免疫 - 致盲。</summary>
    ImmuneBlind,
    /// <summary>免疫 - 点燃。</summary>
    ImmuneIgnite,
    /// <summary>免疫 - 麻痹。</summary>
    ImmuneParalysis,
    /// <summary>免疫 - 凋零。</summary>
    ImmuneWither,
    /// <summary>免疫 - 创伤。</summary>
    ImmuneTrauma,

    /// <summary>免疫 - 诅咒（免疫诅咒或受到诅咒效果降低合计 ≥100% 显示「免疫」）。</summary>
    ImmuneCurse,

    /// <summary>其他 - 魔灵之源效果（词缀 + 所选技能有效辅助「被辅助技能 +N% 提供的魔灵之源效果」，行值显示净增益）。</summary>
    SpiritSourceEffect,
    /// <summary>其他 - 贯注速度（词缀 + 所选技能有效辅助「被辅助技能 +N% 贯注速度」，行值显示净增益）。</summary>
    ChannelSpeed,
    /// <summary>其他 - 恶兆累计效率（「+N% 恶兆累计效率」普通与额外乘区，行值显示净增益）。</summary>
    OmenAccumulationEfficiency,
    /// <summary>其他 - 恶化几率（「+N% 恶化几率」百分点相加，上限 100%，超出显示溢出）。</summary>
    DeteriorationChance,
    /// <summary>其他 - 恶化伤害（仅拥有恶化概率且直击模式显示，行值净增益）。</summary>
    DeteriorationDamage,
    /// <summary>其他 - 恶化持续时间（基础 1 秒，仅拥有恶化概率且直击模式显示，单位秒保留两位小数）。</summary>
    DeteriorationDuration,
    /// <summary>输出 - 恶化秒伤（实际腐蚀秒伤 × 0.6 × 恶化概率 × 恶化伤害）。</summary>
    DeteriorationDps,

    /// <summary>其他 - 击退距离（「+N% 击退距离」，行值净增益）。</summary>
    KnockbackDistance,
    /// <summary>其他 - 破击蓄能回复速度（行值净增益）。</summary>
    BreakChargeRecoverySpeed,
    /// <summary>其他 - 斩击几率（百分点相加）。</summary>
    SlashChance,
    /// <summary>其他 - 连携点（两次连携起手技基础各 1 点 + 2 × Σ「+N 点连携起手技获得的连携点」）。</summary>
    ComboPoint,
    /// <summary>连携 - 连携终结技增幅（Σ 词缀 + 辅助「调息」 + 技能自带「该技能 +N% 连携终结技增幅」；终结段伤害 = 基础伤害 ×（1 + 连携点数量 × 增幅% ÷ 100））。</summary>
    ComboFinisherAmp,
    /// <summary>其他 - 诅咒效果（行值净增益；不含受到诅咒效果）。</summary>
    CurseEffect,
    /// <summary>其他 - 灵药每秒充能进度（固定值合计）。</summary>
    ElixirChargeProgressPerSecond,
    /// <summary>生存 - 伤害优先抵扣魔力（百分比合计，上限 100%）。</summary>
    ManaDamagePriority,
    /// <summary>召唤物 - 每秒统御值（固定值合计）。</summary>
    DominancePerSecond,
    /// <summary>召唤物 - 强化技能使用几率（百分点合计）。</summary>
    EnhancedSkillChance,
    /// <summary>召唤物 - 魔灵终极技能冷却回复速度（行值净增益）。</summary>
    UltimateSkillCooldownRecoverySpeed,
    /// <summary>召唤物 - 魔灵终极技能伤害（行值净增益）。</summary>
    UltimateSkillDamage,
    /// <summary>召唤物 - 魔灵终极技能异常伤害（行值净增益）。</summary>
    UltimateSkillAilmentDamage,
    /// <summary>生存 - 伤害转移至召唤物（「N% 受到的伤害转移至随机召唤物」）。</summary>
    DamageTransferToSummon,
    /// <summary>召唤物 - 魔灵最大数量上限（默认 2）。</summary>
    MagusMaxCount,
    /// <summary>其他 - 轰炸技能总波次（技能基础波次 + 词缀 ÷ 100，允许溢出）。</summary>
    BombardmentWaves,
    /// <summary>其他 - 充能点数上限（默认 1；通用始终计入，类型限定仅对应标签技能计入）。</summary>
    ChargePointCap,
    /// <summary>生存 - 偏斜层数上限（基础 4 +「+N 偏斜层数上限」，绝对上限 10）。</summary>
    DeflectionCap,
    /// <summary>生存 - 强硬层数上限（基础 3 +「+N 强硬层数上限」）。</summary>
    FortitudeCap,
    /// <summary>生存 - 受伤缓冲（「+N% 受伤缓冲」百分比合计）。</summary>
    DamageBuffer,
    /// <summary>生存 - 几率避免伤害（「+N% 几率避免伤害」+ 迷踪 25% × 迷踪效果，上限 60%）。</summary>
    AvoidDamageChance,
    /// <summary>免疫 - 暴击伤害减免（「+N% 暴击伤害减免」百分比合计）。</summary>
    CritDamageReduction,
    /// <summary>其他 - 标记效果（「+N% 标记效果」，行值净增益）。</summary>
    MarkEffect,
    /// <summary>其他 - 灵药技能效果（「+N% 灵药技能效果」，行值净增益）。</summary>
    ElixirSkillEffect,
    /// <summary>其他 - 抛射投射物分裂数量（默认 0 +「+N 抛射投射物分裂数量」）。</summary>
    ProjectileSplitCount,
    /// <summary>其他 - 核心法术额外触发几率（仅核心法术技能直击模式，上限 100%）。</summary>
    CoreSpellExtraCastChance,
    /// <summary>其他 - 引导层数上限（技能描述 + 词缀）。</summary>
    GuideLayerUpper,
    /// <summary>其他 - 引导层数下限（基础 0 + 词缀）。</summary>
    GuideLayerLower,

    /// <summary>输出 - 爆裂技能等级（基础 20 + 适用的技能等级加成；由 BurstSkillCalculator 填充）。</summary>
    BurstSkillLevel,

    /// <summary>输出 - 爆裂单次期望伤害（由 BurstSkillCalculator 填充）。</summary>
    BurstDamage,

    /// <summary>输出 - 爆裂冷却时间（秒；由 BurstSkillCalculator 填充）。</summary>
    BurstCooldown,

    /// <summary>输出 - 爆裂每秒触发次数（由 BurstSkillCalculator 填充）。</summary>
    BurstTriggerRate,

    /// <summary>输出 - 爆裂 DPS（由 BurstSkillCalculator 填充）。</summary>
    BurstDps,

    /// <summary>输出 - 爆裂范围加成（暴怒原罪额外 +200%；由 BurstSkillCalculator 填充）。</summary>
    BurstArea,

    /// <summary>输出 - 爆裂怒气收支（由 BurstSkillCalculator 填充）。</summary>
    BurstRageFlow,

    /// <summary>输出 - 狂人2·怒影：玩家自身最终 DPS（缴械 / 斗气化形 / 盛怒玩家增伤后）。</summary>
    SeethingPlayerDps,

    /// <summary>输出 - 狂人2·怒影：愠怒之灵 DPS。</summary>
    SeethingSpiritDps,

    /// <summary>输出 - 狂人2·怒影：玩家 + 灵体合计 DPS。</summary>
    SeethingTotalDps,

    /// <summary>输出 - 狂人2·怒影：愠怒之灵覆盖率（%）。</summary>
    SeethingSpiritUptime,

    /// <summary>输出 - 狂人2·怒影：愠怒之灵攻击速度（次/秒）。</summary>
    SeethingSpiritAttackSpeed,

    /// <summary>输出 - 狂人2·怒影：怒气收支（获得 / 消耗 / 净值每秒）。</summary>
    SeethingRageFlow,

    /// <summary>输出 - 枪1·荣光游侠：最终秒伤（含特性倍率与装填 / 魔术射击覆盖率）。</summary>
    RangerFinalDps,

    /// <summary>输出 - 枪1·荣光游侠：英雄特性总伤害倍率（乘区）。</summary>
    RangerDamageMultiplier,

    /// <summary>输出 - 枪1·荣光游侠：特殊弹药装填几率（%）。</summary>
    RangerSpecialAmmoChance,

    /// <summary>输出 - 枪1·荣光游侠：魔术射击期望覆盖率（%）。</summary>
    RangerMagicShotUptime,

    /// <summary>输出 - 枪1·荣光游侠：基础装填时间（秒）。</summary>
    RangerReloadTime,

    /// <summary>输出 - 枪1·荣光游侠：有效射击覆盖率（%，含装填停顿与魔术射击立即装填）。</summary>
    RangerFireUptime,

    /// <summary>输出 - 枪1·荣光游侠：每发投射物技能消耗的特殊弹药期望数量。</summary>
    RangerSpecialAmmoPerShot,

    /// <summary>输出 - 枪1·荣光游侠：追忆复苏「皇家军火库」的投射物速度 / 额外伤害汇总。</summary>
    RangerRevival,

    /// <summary>输出 - 枪2·至暗掠影：最终秒伤（含弹药 / 特性倍率、装填与覆写状态）。</summary>
    LethalFlashFinalDps,

    /// <summary>输出 - 枪2·至暗掠影：英雄特性总伤害倍率（乘区）。</summary>
    LethalFlashDamageMultiplier,

    /// <summary>输出 - 枪2·至暗掠影：基础装填时间（秒，按投射物速度换算后）。</summary>
    LethalFlashReloadTime,

    /// <summary>输出 - 枪2·至暗掠影：每次装填的弹药数量。</summary>
    LethalFlashReloadCount,

    /// <summary>输出 - 枪2·至暗掠影：有效射击覆盖率（%，含自动装填循环）。</summary>
    LethalFlashFireUptime,

    /// <summary>输出 - 枪2·至暗掠影：词缀列表投射物速度净增益（%，供掠影弹匣换算）。</summary>
    LethalFlashProjectileSpeed,

    /// <summary>输出 - 枪2·至暗掠影（可泛用）：偏斜 / 强硬 / 向影而生减伤汇总。</summary>
    LethalFlashDefense,

    /// <summary>输出 - 枪2·至暗掠影：专属追忆复苏「潜入夜色」。</summary>
    LethalFlashRevival,

    /// <summary>生存 - 格挡（攻击 / 法术格挡率、格挡比例与上限；由 BlockCalculator 填充）。</summary>
    Block,

    /// <summary>输出 - 枪3·战火狂徒：最终秒伤。</summary>
    ZealotFinalDps,
    /// <summary>输出 - 枪3·战火狂徒：特性倍率。</summary>
    ZealotDamageMultiplier,
    /// <summary>输出 - 枪3·战火狂徒：弹匣容量。</summary>
    ZealotMagazineCapacity,
    /// <summary>输出 - 枪3·战火狂徒：升温与红温。</summary>
    ZealotHeat,
    /// <summary>输出 - 枪3·战火狂徒：有效射击覆盖率。</summary>
    ZealotFireUptime,
    /// <summary>输出 - 枪3·战火狂徒：击退距离与狂战无止。</summary>
    ZealotKnockback,
    /// <summary>输出 - 枪3·战火狂徒：专属追忆复苏「自缚枷锁」。</summary>
    ZealotRevival,

    /// <summary>输出 - 通用连续攻击（所有攻击技能 / 辅助 / 词缀 / 英雄特性共用）。</summary>
    Multistrike,

    /// <summary>输出 - 猫1·疾风追猎：最终秒伤。</summary>
    WindStalkerFinalDps,
    /// <summary>输出 - 猫1·疾风追猎：特性倍率。</summary>
    WindStalkerDamageMultiplier,
    /// <summary>输出 - 猫1·疾风追猎：追猎。</summary>
    WindStalkerStalker,
    /// <summary>输出 - 猫1·疾风追猎：游兴 / 嬉戏。</summary>
    WindStalkerMerry,
    /// <summary>输出 - 猫1·疾风追猎：60 级特性。</summary>
    WindStalkerEye,
    /// <summary>输出 - 猫1·疾风追猎：75 级特性。</summary>
    WindStalkerClaw,
    /// <summary>输出 - 猫1·疾风追猎：专属追忆复苏。</summary>
    WindStalkerRevival,

    /// <summary>其他 - 投射物速度净增益%（普通与额外乘区合并；供展示与「狂风」天赋转换读取 ResultValue）。</summary>
    ProjectileSpeed,

    /// <summary>其他 - 投射物穿透次数合计（展示用；穿透对单目标不额外折算多次命中）。</summary>
    ProjectilePenetration,

    /// <summary>其他 - 投射物弹射次数合计（展示用；弹射对单目标不额外折算多次命中）。</summary>
    ProjectileBounce,

    /// <summary>
    /// 其他 - 射线条数（2027-01-01 第五批）：基础条数取所选技能描述「基础发射 N 条射线」（未声明默认 1）
    /// + Σ「+N 射线条数」词缀；技能声明「射线条数不受加成影响 / 射线不受任何加成影响」时按基础条数封顶。
    /// 供毁灭光炮「每 1 射线条数，该技能额外 +21.5% 伤害」折算。
    /// </summary>
    RayCount,

    /// <summary>其他 - 纠缠数量（行值显示当前激活纠缠数量；明细展示数量上限、额外附着与激活纠缠数）。</summary>
    TangleCount,

    /// <summary>击中 - 法术迸发充能速度（所有「法术迸发充能速度」词缀百分点合计；仅展示，不参与伤害计算）。</summary>
    SpellBurstChargeSpeed,

    /// <summary>持续 - 物理持续点伤（仅来自所选技能词缀「每秒造成 X 持续物理伤害」）。</summary>
    DotPhysicalFlat,
    /// <summary>持续 - 火焰持续点伤（仅来自所选技能词缀「每秒造成 X 持续火焰伤害」）。</summary>
    DotFireFlat,
    /// <summary>持续 - 冰霜持续点伤（仅来自所选技能词缀「每秒造成 X 持续冰冷伤害」）。</summary>
    DotColdFlat,
    /// <summary>持续 - 闪电持续点伤（仅来自所选技能词缀「每秒造成 X 持续闪电伤害」）。</summary>
    DotLightningFlat,
    /// <summary>持续 - 腐蚀持续点伤（仅来自所选技能词缀「每秒造成 X 持续腐蚀伤害」）。</summary>
    DotErosionFlat,
    /// <summary>持续 - 创伤点伤（基础创伤伤害 × 创伤层数上限）。</summary>
    DotTraumaFlat,
    /// <summary>持续 - 点燃点伤（基础点燃伤害 × 点燃层数上限）。</summary>
    DotIgniteFlat,
    /// <summary>持续 - 凋零点伤（基础凋零伤害 × 凋零层数上限，默认 30 层）。</summary>
    DotWitherFlat,
    /// <summary>持续 - 持续点伤（八行点伤合计，作为持续秒伤的基础点伤）。</summary>
    DotTotalFlat,
    /// <summary>持续 - 每秒加剧值（「每秒施加加剧值」合计，默认上限 100 点）。</summary>
    DotAggravationPerSecond,
    /// <summary>持续 - 加剧效果（行值显示扣除基础 100% 后的净增益）。</summary>
    DotAggravationEffect,
    /// <summary>持续 - 额外加剧效果（额外加剧效果乘区折算净增益）。</summary>
    DotExtraAggravationEffect,
    /// <summary>持续 - 加剧额外增伤（每点加剧值 1% × 加剧效果倍率折算额外持续伤害%）。</summary>
    DotAggravationExtraDamage,
    /// <summary>持续 - 基础每秒收割时间（「收割 X 秒持续/创伤/凋零/点燃伤害」中的秒数合计）。</summary>
    DotBaseReapSecondsPerSecond,
    /// <summary>持续 - 收割时间（行值显示扣除基础 100% 后的净增益）。</summary>
    DotReapTime,
    /// <summary>持续 - 收割冷却速度（「收割回复速度」行值显示扣除基础 100% 后的净增益）。</summary>
    DotReapCooldownRecovery,
    /// <summary>持续 - 收割系数（基础每秒收割时间 ×（1 + 收割时间）×（1 + 收割冷却速度））。</summary>
    DotReapCoefficient,
    /// <summary>持续 - 创伤层数上限（默认 1 层 + 「+N 创伤上限」）。</summary>
    DotTraumaStackCap,
    /// <summary>持续 - 点燃层数上限（默认 1 层 + 「+N 点燃上限」）。</summary>
    DotIgniteStackCap,
    /// <summary>持续 - 凋零层数上限（默认 30 层）。</summary>
    DotWitherStackCap,
    /// <summary>持续 - 点燃持续时间（基础 4 秒）。</summary>
    DotIgniteDuration,
    /// <summary>持续 - 创伤持续时间（基础 4 秒）。</summary>
    DotTraumaDuration,
    /// <summary>持续 - 凋零持续时间（基础 1.5 秒）。</summary>
    DotWitherDuration,
    /// <summary>持续 - 异常状态持续时间（通用，作用于点燃 / 创伤 / 凋零）。</summary>
    DotAilmentDuration,
    /// <summary>持续 - 地面蓄能速度（「地面蓄能回复速度」行值显示扣除基础 100% 后的净增益）。</summary>
    GroundChargeRecoverySpeed,
    /// <summary>持续 - 地面蓄能层数（默认 1 层 + 「+N 地面蓄能层数上限」）。</summary>
    GroundChargeStackCap,
    /// <summary>持续 - 持续伤害加成（「+N% 持续伤害」普通提高百分点合计；仅持续模式生效，与通用伤害普通提高同池相加）。</summary>
    DotDamageBonus,
    /// <summary>持续 - 元素持续伤害加成（如「+N% 火焰持续伤害」仅作用于对应元素持续池；行值显示各元素合计；仅持续模式生效）。</summary>
    DotElementDamageBonus,
    /// <summary>持续 - 额外持续伤害加成（「额外 +N% 持续伤害」独立乘区折算净增益；仅持续模式生效）。</summary>
    DotExtraDamageBonus,
    /// <summary>
    /// 持续 - 时空流逝·特性增伤（时空见证者 尤加 · 时空流逝）：(X% × 记录伤害1 + X% × 记录伤害2) ×（1 + 技能效果持续时间）
    /// × 时空乱流基础持续时间 2 秒 ×（1 + 时空乱流额外持续时间），再乘时空剧变与时空切割的折磨；仅持续模式且英雄为时空流逝时生效。
    /// </summary>
    SpacetimeElapseBonus,
    /// <summary>持续 - 点燃概率（点燃几率专属 + 伤害型异常状态通用；可超过 100%；直击 / 持续显示角色值，召唤物模式显示召唤物值）。</summary>
    IgniteChance,
    /// <summary>持续 - 创伤概率（创伤几率专属 + 伤害型异常状态通用；可超过 100%）。</summary>
    BleedChance,
    /// <summary>持续 - 凋零概率（凋零几率专属 + 伤害型异常状态通用；可超过 100%）。</summary>
    WitherChance,
    /// <summary>核心 - 持续秒伤（仅持续模式显示；持续点伤 × 伤害提升 × 额外伤害提升 × 收割系数 × 加剧额外增伤）。</summary>
    ContinuousDps,
    /// <summary>召唤物 - 召唤物基础点伤（来自 tlidb Minion /60 页签 damage 列，按技能等级取）。</summary>
    SummonBaseFlat,
    /// <summary>召唤物 - 召唤物技能倍率（Minion 页签对应召唤物基础技能伤害倍率，%）。</summary>
    SummonSkillMultiplier,
    /// <summary>召唤物 - 召唤物速度（基础速度 × (1 + 召唤物速度提高%)）。</summary>
    SummonSpeed,
    /// <summary>召唤物 - 召唤物伤害提高（含「召唤物伤害」与匹配元素类型词缀，行值显示净百分点）。</summary>
    SummonDamageBonus,
    /// <summary>召唤物 - 额外召唤物伤害（额外词缀独立乘区折算净百分点）。</summary>
    SummonExtraDamageBonus,
    /// <summary>召唤物 - 召唤物暴击率（由 Minion 基础暴击值 + 词缀换算，100 暴击值 = 1%）。</summary>
    SummonCritChance,
    /// <summary>召唤物 - 召唤物暴击伤害（Minion 基础 150% + 词缀百分点）。</summary>
    SummonCritDamage,
    /// <summary>召唤物 - 召唤物数量（技能最大召唤数 + 词缀「召唤物数量上限」）。</summary>
    SummonCount,
    /// <summary>召唤物 - 召唤物秒伤（仅召唤物模式由专项计算器填充）。</summary>
    SummonDps,
    /// <summary>召唤物 - 召唤物生命（Minion 表 hp × 召唤物最大生命%）。</summary>
    SummonMaxLife,
    /// <summary>召唤物 - 召唤物移动速度（默认 0%）。</summary>
    SummonMoveSpeed,
    /// <summary>召唤物 - 召唤物技能范围（仅召唤物模式，替代角色技能范围）。</summary>
    SummonSkillRange,
    /// <summary>召唤物 - 魔灵初始生长值（固定值合计）。</summary>
    MagusInitialGrowth,

    /// <summary>增益 - 充能点数（默认 1 + 词缀「充能点数上限」+ 辅助技能「被辅助技能 +N 充能点数上限」）。</summary>
    BuffChargePoints,
    /// <summary>增益 - 持续时间（技能描述持续时间 × 持续时间词缀与辅助技能修正，秒）。</summary>
    BuffDuration,
    /// <summary>增益 - 冷却时间（技能描述冷却时间 ÷ 冷却回复速度，秒）。</summary>
    BuffCooldown,
    /// <summary>增益 - 每秒恢复生命（描述回复 ÷ 技能实际持续时间 × 灵药技能效果）。</summary>
    BuffLifeRegenPerSecond,
    /// <summary>增益 - 每秒魔力回复（描述回复 ÷ 技能实际持续时间 × 灵药技能效果）。</summary>
    BuffManaRegenPerSecond,

    // ===== 2027-01-01 计算页菜单重构（见 docs/计算页设计.md）：新增行 =====

    /// <summary>核心 - 每次击中伤害（基础点伤 × 全部每击适配倍率，不含每秒频率与恶化秒伤；由 CalculatorComputation 填充）。</summary>
    HitDamage,

    /// <summary>攻击 / 法术 - 护甲穿透（怪物护甲减伤穿透合计；由 CalculatorComputation 从 MonsterMitigationResult 填充）。</summary>
    ArmorPenetration,

    /// <summary>攻击 / 法术 / 持续 - 抗性穿透（四系抗性穿透合计；由 CalculatorComputation 从 MonsterMitigationResult 填充）。</summary>
    ResistancePenetration,

    /// <summary>攻击 - 攻击速度加成（「每秒攻击速度」行的普通提高%合计，不含该装备局部攻速与额外乘区）。</summary>
    AttackSpeedBonus,

    /// <summary>攻击 - 额外攻击速度加成（Π(1+额外攻击速度%)−1 折算百分点）。</summary>
    ExtraAttackSpeedBonus,

    /// <summary>攻击 - 基础暴击值（武器固有暴击值经武器局部修正 + 固定攻击/通用暴击值，暴击值提高前）。</summary>
    AttackBaseCritValue,

    /// <summary>法术 - 基础暴击值（默认 500 + 固定法术/通用暴击值，暴击值提高前）。</summary>
    SpellBaseCritValue,

    /// <summary>法术迸发 - 法术迸发层数上限（SpellBurstResult.CapStacks；基础 0，仅由「法术迸发上限」词缀获得）。</summary>
    SpellBurstCapStacks,

    /// <summary>法术迸发 - 法术迸发额外增伤（SpellBurstResult.ExtraDamagePercent：迸发专有增伤合计，含充能速度换算）。</summary>
    SpellBurstExtraDamage,

    /// <summary>纠缠 - 纠缠附身数量（1 + 额外附着合计 = TangleSnapshot.AttachLimitPerEnemy）。</summary>
    TangleAttachCount,

    /// <summary>纠缠 - 纠缠数量最大上限（TangleSnapshot.Cap：基础 2，最大 4）。</summary>
    TangleMaxCount,

    /// <summary>纠缠 - 纠缠额外增伤（纠缠伤害加深与纠缠同调两个独立乘区合并折算：(1+加深%)×(1+同调%)−1）。</summary>
    TangleExtraDamage,

    /// <summary>连续攻击 - 连续攻击几率（MultistrikeResult.ChancePercent）。</summary>
    MultistrikeChance,

    /// <summary>连续攻击 - 连续攻击伤害递增（MultistrikeResult.DamageIncrementPercent，基础递增%）。</summary>
    MultistrikeDamageIncrement,

    /// <summary>连续攻击 - 连续攻击伤害额外递增（MultistrikeResult.ExtraIncrementPercent）。</summary>
    MultistrikeExtraIncrement,

    /// <summary>连续攻击 - 连续攻击计数（MultistrikeResult.MaxCount，最大连续攻击计数）。</summary>
    MultistrikeCount,

    /// <summary>连续攻击 - 连续攻击增伤（(DamageMultiplier − 1) × 100%，平均伤害倍数折算）。</summary>
    MultistrikeDamage,

    /// <summary>冰结&amp;麻痹 - 每层麻痹额外增伤（5% × 实际麻痹效果；ParalysisSnapshot.PerStackPercent）。</summary>
    ParalysisPerStackExtra,

    /// <summary>其他 - 幻影数量（PhantomSnapshot.ExpectedPhantomCount：固定幻影 + 概率期望）。</summary>
    PhantomCount,

    /// <summary>地面 - 每层蓄能额外伤害（未实现占位：行值显示「未实现」）。</summary>
    GroundChargePerStackExtra,

    /// <summary>灵药 - 灵药技能持续时间（未实现占位：行值显示「未实现」）。</summary>
    ElixirSkillDuration,

    /// <summary>贯注 - 贯注速度合（Σ 普通贯注速度提高，含有效辅助；不含额外乘区）。</summary>
    FocusChannelSpeedSum,

    /// <summary>贯注 - 额外贯注速度（Π(1 + 额外贯注速度% ÷ 100) 的乘积）。</summary>
    FocusExtraChannelSpeedFactor,

    /// <summary>贯注 - 额外贯注几率（凡夫的梦按贯注速度转换，封顶 100%）。</summary>
    FocusExtraTriggerChance,

    /// <summary>贯注 - 每次贯注值（技能描述基础充能 × 贯注速度倍率，上限 100，溢出无效）。</summary>
    FocusChargePerGain,

    /// <summary>贯注 - 每秒触发次数（按技能描述充能 / 消耗建模，含凡夫的梦额外触发期望）。</summary>
    FocusTriggersPerSecond,
}

/// <summary>统一词缀明细的加成类型（决定弹窗徽标文案、颜色与数值单位）。</summary>
public enum StatAffixContributionKind
{
    /// <summary>固定基础值（如 +450 护甲值、+16 力量）。</summary>
    Flat,

    /// <summary>普通百分比提高（如 +12% 护甲值、+9% 伤害）。</summary>
    Percent,

    /// <summary>「额外」加成（如 额外 +30% 伤害），按独立乘区相乘。 </summary>
    Extra,

    /// <summary>基础点伤均值（如 附加 125 - 230 基础点燃伤害 的均值），非百分比。 </summary>
    BaseDamage,

    /// <summary>减伤词缀（取「受到的伤害 -N%」的正向减伤百分点），按乘区折算。 </summary>
    Reduction,
}

/// <summary>一条关联到某计算行的词缀来源明细。</summary>
public sealed record StatAffixContribution(
    string SourceTab,
    string ItemTitle,
    string SourceBadge,
    string SlotLabel,
    string TierBadge,
    string AffixName,
    string Text,
    StatAffixContributionKind Kind,
    double Value,
    int Multiplier,
    string? CustomLabel = null)
{
    public double TotalValue => Value * Multiplier;

    public bool IsPercent => Kind != StatAffixContributionKind.Flat && Kind != StatAffixContributionKind.BaseDamage;

    public string KindLabel => CustomLabel ?? Kind switch
    {
        StatAffixContributionKind.Flat => "固定值",
        StatAffixContributionKind.Percent => "百分比",
        StatAffixContributionKind.Extra => "额外",
        StatAffixContributionKind.BaseDamage => "点伤",
        StatAffixContributionKind.Reduction => "减伤",
        _ => "词缀",
    };

    public string KindBrushHex => Kind switch
    {
        StatAffixContributionKind.Flat => "#58C6FF",
        StatAffixContributionKind.Percent => "#E8C478",
        StatAffixContributionKind.Extra => "#C478F2",
        StatAffixContributionKind.BaseDamage => "#58D6A4",
        StatAffixContributionKind.Reduction => "#58D6A4",
        _ => "#58C6FF",
    };
}

/// <summary>单个计算行的词缀关联计算结果（同时包含行展示文本与明细弹窗四个卡片文本）。
/// 注意：FlatTotal / PercentTotal 为通用数值槽位（在增伤类行中 FlatTotal 存普通增伤加总、PercentTotal 存折算总增益%），界面展示以 *Text 文本字段为准。</summary>
public sealed record StatAffixResult(
    CalcAffixStatRow Row,
    string Name,
    string ValueText,
    double ResultValue,
    double FlatTotal,
    double PercentTotal,
    double ExtraFactor,
    string BaseLabel,
    string BaseValueText,
    string BaseFormulaText,
    string FlatLabel,
    string FlatSubText,
    string FlatTotalText,
    string PercentLabel,
    string PercentSubText,
    string PercentTotalText,
    string ResultLabel,
    string ResultSubText,
    string FormulaHint,
    string EmptyHint,
    IReadOnlyList<StatAffixContribution> Contributions,
    double? ActualValue = null);

/// <summary>
/// 计算页词缀关联计算器：为计算树中其余各行匹配「词缀列表」（<see cref="BuildAffixList"/>）中的相关词条，
/// 按统一的（基础值 + 固定值）×（1 + 普通提高%）×（额外乘区 Π(1+额外%/100)）模型计算，并保留每条来源明细供点击查看。
/// <list type="bullet">
///   <item>天赋树节点（徽标形如 <c>3/3 点</c>）按已投入点数放大词缀数值；区间型 roll 取区间上限（基础点伤区间取均值）。</item>
///   <item>词缀只从词缀列表解析一次，不再叠加 <c>MemoryCalculator</c>（追忆词条已在词缀列表中，避免重复计入）。</item>
///   <item>伤害减免类词缀（受到的伤害 -N%）取负值词缀并转为正向减伤百分点，多个减伤词缀按独立乘区折算：减伤率 = [1 − Π(1 − 减伤i/100)] × 100%。</item>
///   <item>匹配数值后紧跟目标属性名的词缀文本（如「+12% 护甲值」「+8 力量」），排除召唤物/魔灵等归属词缀及穿透、转化、减免等机制文本。</item>
/// </list>
/// </summary>
public static class AffixStatCalculator
{
    // 区间分隔符同时兼容短横 -、波浪号 ~ 与宿命数据中的 en-dash –（如「+(2–3)% 光环效果」）
    internal const string NumAlternation =
        @"(?:\(\s*(?<lo>[+-]?\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>[+-]?\d+(?:\.\d+)?)\s*\)|(?<num>[+-]?\d+(?:\.\d+)?))";

    internal static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    private static readonly Regex TalentPointsBadgePattern = new(
        @"^\s*(?<pts>\d+)\s*/\s*\d+\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        RegexTimeout);

    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildState state,
        BuildAffixList affixList,
        Skill? selectedSkill = null,
        int selectedSkillLevel = 0)
    {
        ArgumentNullException.ThrowIfNull(state);
        BlessingSnapshot blessings = BlessingSnapshot.Capture(state);
        HeroTraitEffects traitEffects = HeroTraitEffectBuilder.Build(HeroTraitSnapshot.Capture(state), affixList, blessings);
        DamageLuckState luck = DamageLuckResolver.ResolveForState(state, affixList, traitEffects);
        return Calculate(
            affixList, state.Strength, state.Intelligence, state.Dexterity, selectedSkill, selectedSkillLevel,
            blessings, AttackWeaponSnapshot.Capture(BasicFlatDamageCalculator.SelectAttackWeapon(state)), traitEffects, luck);
    }

    /// <summary>不依赖可变 <see cref="BuildState"/> 的重载：全部输入为纯值与不可变对象，可在后台线程并行/异步执行。
    /// <paramref name="weapon"/> 为攻击武器快照（武器1 为空时取武器2），供「每秒攻击速度」「攻击暴击率」读取武器固有攻击速度与暴击值；未装备武器时传 <c>null</c>。
    /// <paramref name="traitEffects"/> 为英雄特性解析结果（见 <see cref="HeroTraitEffectBuilder"/>）；为 <c>null</c> 时不注入特性贡献，特性文本也不会被通用正则解析。
    /// <paramref name="luck"/> 为伤害幸运状态（用于暴击幸运折算）；为 <c>null</c> 时按词缀列表自动解析暴击幸运（不含配置项）。</summary>
    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> Calculate(
        BuildAffixList affixList,
        double strength,
        double intelligence,
        double dexterity,
        Skill? selectedSkill = null,
        int selectedSkillLevel = 0,
        BlessingSnapshot? blessings = null,
        AttackWeaponSnapshot? weapon = null,
        HeroTraitEffects? traitEffects = null,
        DamageLuckState? luck = null,
        double supportProjectileCountBonus = 0,
        IReadOnlyList<StatAffixContribution>? supportProjectileContributions = null,
        SupportDamageResult? supportDamage = null,
        bool isTangleSkill = false,
        double spellBurstTriggersPerSecond = 0,
        IReadOnlyList<StatAffixContribution>? supportSpeedContributions = null,
        StatusConfig? statuses = null,
        bool hasCurseSource = false,
        bool isNearEnemy = true, bool isFrostbitten = false, int excitementStacks = 0,
        MovementAffixEffects? movement = null,
        BlockStats? block = null,
        double swiftExtraSpeedPercent = 0,
        double multistrikeAttackSpeedPercent = 0,
        bool isShieldNotFull = false,
        SkillInnateAffixResult? skillInnate = null,
        double comboPointTotal = 0,
        IReadOnlyDictionary<CalcAffixStatRow, IReadOnlyList<StatAffixContribution>>? supportRowContributions = null,
        AttackWeaponSnapshot? offhandWeapon = null)
    {
        ArgumentNullException.ThrowIfNull(affixList);

        luck ??= DamageLuckResolver.Resolve(affixList, traitEffects, configLucky: false, configSuperLucky: false);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings, traitEffects);
        bool frozen = isFrostbitten && CalcFrostbiteValueRow(segments, traitEffects).ResultValue >= GameConstants.FreezeThresholdFrostbiteValue;
        segments = FilterHitConditions(segments, isNearEnemy, frozen, excitementStacks, selectedSkill);
        segments = AppendNonFullShieldSpeedSegments(segments, isShieldNotFull);
        TangleSnapshot tangle = TangleResolver.Resolve(affixList, traitEffects);
        List<StatAffixContribution> doubleChanceContribs = CollectDoubleDamageChance(segments, out double doubleRawSum);
        List<StatAffixContribution> taggedCooldownContribs = CollectTaggedCooldownRecovery(segments, selectedSkill);
        if (traitEffects is { DoubleChance.Count: > 0 })
        {
            doubleChanceContribs.AddRange(traitEffects.DoubleChance);
            doubleRawSum += traitEffects.DoubleChanceSum;
        }

        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> synthetic = BuildBlessingBaseContributions(blessings, CoreTalentRules.HasCoreTalent(affixList, "聚气凝神"));
        var blessingRows = new HashSet<CalcAffixStatRow>(synthetic.Keys);
        MergeTraitContributions(synthetic, traitEffects, doubleRawSum);
        if (supportRowContributions is { Count: > 0 })
        {
            foreach ((CalcAffixStatRow row, IReadOnlyList<StatAffixContribution> contribs) in supportRowContributions)
            {
                if (!IsSpecialStatRow(row) && contribs.Count > 0) AddSyntheticContributions(synthetic, row, contribs);
            }
        }
        int supportExtraCount = MergeSupportExtraDamage(synthetic, supportDamage);
        double finalStrengthForDouble = CalcAttributeRow(CalcAffixStatRow.Strength, "力量", Math.Max(0, strength), segments).ResultValue;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("点力量", StringComparison.Ordinal) || !item.Segment.Contains("双倍伤害", StringComparison.Ordinal)) continue;
            foreach (Match sm in StrengthDoubleChanceRegex.Matches(item.Segment))
            {
                if (!double.TryParse(sm.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                    || !double.TryParse(sm.Groups["pctLo"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pctLo)) continue;
                double pct = sm.Groups["pctHi"].Success ? double.Parse(sm.Groups["pctHi"].Value, CultureInfo.InvariantCulture) : pctLo;
                double cap = 0;
                if (sm.Groups["capLo"].Success)
                {
                    cap = sm.Groups["capHi"].Success ? double.Parse(sm.Groups["capHi"].Value, CultureInfo.InvariantCulture) : double.Parse(sm.Groups["capLo"].Value, CultureInfo.InvariantCulture);
                }
                double bonus = Math.Floor(finalStrengthForDouble / step) * pct;
                if (cap > 0) bonus = Math.Min(bonus, cap);
                if (bonus <= 0) continue;
                double scaled = bonus * item.Mult * item.StackScale;
                doubleRawSum += scaled;
                doubleChanceContribs.Add(CreateContribution(item, StatAffixContributionKind.Percent, bonus));
            }
        }
        if (segments.Any(s => AilmentChanceConversionRegex.IsMatch(s.Segment)))
        {
            AilmentChanceResult chances = AilmentChanceCalculator.Calculate(affixList);
            AilmentChanceProfile role = chances.Role;
            void AddConversion(CalcAffixStatRow row, AilmentChanceValue value, string label)
            {
                double bonus = Math.Floor(Math.Max(0, value.TotalPercent) / 2.0);
                if (bonus == 0) return;
                AddSyntheticContributions(synthetic, row, new[]
                {
                    new StatAffixContribution("天赋", "每拥有 +2% 异常几率 → 对应伤害", "天赋", "异常几率换算", "", "每拥有 +2% 异常几率",
                        $"每拥有 +2% {label}几率，分别 +1% {label}伤害（当前几率 {Num(value.TotalPercent)}% → +{Num(bonus)}%）",
                        StatAffixContributionKind.Percent, bonus, 1, CustomLabel: "异常几率转化伤害"),
                });
            }
            AddConversion(CalcAffixStatRow.IgniteDamage, role.Ignite, "点燃");
            AddConversion(CalcAffixStatRow.TraumaDamage, role.Bleed, "创伤");
            AddConversion(CalcAffixStatRow.WitherDamage, role.Wither, "凋零");
        }
        if (supportSpeedContributions is { Count: > 0 })
        {
            // 辅助技能提供的攻击/施法速度（如速决辅助）计入当前所选技能速度。
            AddSyntheticContributions(synthetic, CalcAffixStatRow.AttackSpeed, supportSpeedContributions);
            AddSyntheticContributions(synthetic, CalcAffixStatRow.CastsPerSecond, supportSpeedContributions);
            List<StatAffixContribution> extraSpeed = supportSpeedContributions
                .Where(c => c.Kind == StatAffixContributionKind.Extra).ToList();
            if (extraSpeed.Count > 0)
                AddSyntheticContributions(synthetic, CalcAffixStatRow.ExtraCastSpeedBonus, extraSpeed);
        }

        // 移动类词缀触发效果（2027-01-01）：静止时触发瞄准（-16% 攻击和施法速度）、开始移动时触发迅疾之风（+N 闪避值 / +N% 移动速度）。
        if (movement is not null)
        {
            if (movement.SpeedContributions.Count > 0)
            {
                AddSyntheticContributions(synthetic, CalcAffixStatRow.AttackSpeed, movement.SpeedContributions);
                AddSyntheticContributions(synthetic, CalcAffixStatRow.CastsPerSecond, movement.SpeedContributions);
            }

            if (movement.EvasionContributions.Count > 0)
            {
                AddSyntheticContributions(synthetic, CalcAffixStatRow.Evasion, movement.EvasionContributions);
            }

            if (movement.MoveSpeedContributions.Count > 0)
            {
                AddSyntheticContributions(synthetic, CalcAffixStatRow.MoveSpeed, movement.MoveSpeedContributions);
            }
        }
        // 技能自带词缀（2027-01-01）：所选主动技能描述中的无条件自指修饰行（「该技能额外 +N% 攻击速度」「该技能 +N% 伤害」等）
        // 以「技能自带」合成贡献注入对应行：攻击 / 施法速度、伤害加成（普通增伤，与通用 / 类型增伤同池加算）、
        // 额外伤害加成（额外乘区；仅展示与持续伤害读取，直击由 DpsCalculator 按同值逐元素计入）、技能范围、技能效果持续时间、冷却回复速度。
        // 异常几率 / 附加异常点伤 / 异常额外伤害由 DotDamageCalculator 直接代入；斩击几率由 AdditionalStatCalculator 读取所选技能文本。
        if (skillInnate is { HasAnyEffect: true } innate)
        {
            AddInnateContributions(synthetic, CalcAffixStatRow.AttackSpeed,
                innate.ContributionsOf(SkillInnateEffect.NormalAttackSpeed, SkillInnateEffect.ExtraAttackSpeed));
            AddInnateContributions(synthetic, CalcAffixStatRow.CastsPerSecond,
                innate.ContributionsOf(SkillInnateEffect.NormalCastSpeed, SkillInnateEffect.ExtraCastSpeed));
            AddInnateContributions(synthetic, CalcAffixStatRow.DamageBonus,
                innate.ContributionsOf(SkillInnateEffect.NormalDamage));
            AddInnateContributions(synthetic, CalcAffixStatRow.ExtraDamageBonus,
                innate.ContributionsOf(SkillInnateEffect.ExtraDamage));
            AddInnateContributions(synthetic, CalcAffixStatRow.SkillRange,
                innate.ContributionsOf(SkillInnateEffect.SkillRange));
            AddInnateContributions(synthetic, CalcAffixStatRow.SkillEffectDuration,
                innate.ContributionsOf(SkillInnateEffect.SkillEffectDuration));
            IReadOnlyList<StatAffixContribution> innateCooldown = innate.ContributionsOf(SkillInnateEffect.CooldownRecovery);
            if (innateCooldown.Count > 0) taggedCooldownContribs.AddRange(innateCooldown);
            // 2027-01-01 第三批（同名词缀共用）：「该技能 +N 穿透次数 / 弹射次数」「该技能发射的投射物永久穿透」→ 投射物次数行；
            // 「该技能引导时， -N% 移动速度」→ 移动速度行（普通百分比，负值为降低）。
            AddInnateContributions(synthetic, CalcAffixStatRow.ProjectilePenetration,
                innate.ContributionsOf(SkillInnateEffect.ProjectilePenetration, SkillInnateEffect.PermanentPenetration));
            AddInnateContributions(synthetic, CalcAffixStatRow.ProjectileBounce,
                innate.ContributionsOf(SkillInnateEffect.ProjectileBounce));
            AddInnateContributions(synthetic, CalcAffixStatRow.MoveSpeed,
                innate.ContributionsOf(SkillInnateEffect.ChannelMoveSpeed, SkillInnateEffect.MoveSpeed));
            // 第六批（2027-01-01）：通用暴击伤害（「每层增益 +N% 暴击伤害」满层折算）同时并入攻击与法术暴击伤害行；
            // 「每影响一个敌人，自身受到伤害额外 -N%」转为正向减伤百分点并入通用减伤行。
            IReadOnlyList<StatAffixContribution> innateCritDamage = innate.ContributionsOf(SkillInnateEffect.CritDamage);
            AddInnateContributions(synthetic, CalcAffixStatRow.SpellCritDamage, innateCritDamage);
            AddInnateContributions(synthetic, CalcAffixStatRow.AttackCritDamage, innateCritDamage);
            AddInnateContributions(synthetic, CalcAffixStatRow.DamageReduction,
                innate.ContributionsOf(SkillInnateEffect.DamageTakenReduction));
        }

        // 角色状态「迅捷」：拥有迅捷时，额外提高 N% 攻击速度、施法速度、移动速度与位移技能冷却回复速度（N = 8 × 迅捷效果倍率）。
        // 以独立额外乘区计入对应速度行（DPS 的速度因子不再重复乘迅捷），位移技能冷却回复速度仅在所选技能带「位移」标签时计入。
        if (swiftExtraSpeedPercent > 0)
        {
            var swiftContribution = new StatAffixContribution(
                "状态", "迅捷", "状态", "角色状态", string.Empty, "迅捷",
                $"拥有迅捷时，额外提高 {Num(swiftExtraSpeedPercent)}% 攻击速度、施法速度、移动速度与位移技能冷却回复速度",
                StatAffixContributionKind.Extra, swiftExtraSpeedPercent, 1, CustomLabel: "迅捷");
            AddSyntheticContributions(synthetic, CalcAffixStatRow.AttackSpeed, new[] { swiftContribution });
            AddSyntheticContributions(synthetic, CalcAffixStatRow.CastsPerSecond, new[] { swiftContribution });
            AddSyntheticContributions(synthetic, CalcAffixStatRow.MoveSpeed, new[] { swiftContribution });
            if (selectedSkill?.HasTag("位移") == true)
            {
                taggedCooldownContribs.Add(swiftContribution with { CustomLabel = "迅捷·位移技能冷却回复速度" });
            }
        }

        // 连续攻击攻速（2027-01-02 口径修正）：连续攻击不提供频率倍率，默认 +20% 攻击速度（及词缀 / 技能自带的连续攻击攻速）
        // 作为普通提高（inc）注入「每秒攻击速度」行，与「攻击速度」「攻击与施法速度」词缀同池加算。
        if (multistrikeAttackSpeedPercent > 0)
        {
            var multistrikeSpeedContribution = new StatAffixContribution(
                "技能", "连续攻击", "连续攻击", "辅助 / 词缀", string.Empty, "连续攻击",
                $"连续攻击时，攻击速度提高 {Num(multistrikeAttackSpeedPercent)}%（普通提高，计入「攻击速度加成」；不提供频率倍率）",
                StatAffixContributionKind.Percent, multistrikeAttackSpeedPercent, 1, CustomLabel: "连续攻击");
            AddSyntheticContributions(synthetic, CalcAffixStatRow.AttackSpeed, new[] { multistrikeSpeedContribution });
        }

        // 「XX技能范围 / 幻影索敌范围」：按所选技能标签计入专用技能范围（幻影索敌范围视为影袭技能专用）。
        List<StatAffixContribution> taggedSkillRangeContribs = CollectTaggedSkillRangeContributions(segments, selectedSkill);
        if (taggedSkillRangeContribs.Count > 0)
        {
            AddSyntheticContributions(synthetic, CalcAffixStatRow.SkillRange, taggedSkillRangeContribs);
        }

        // 「每 N% 攻击 / 法术格挡 → +X% 暴击值和暴击伤害 / 攻击和移动速度 / 施法速度和技能范围」：按计算页格挡行数值折算。
        foreach ((CalcAffixStatRow blockRow, List<StatAffixContribution> blockContribs) in CollectBlockConversionContributions(segments, block))
        {
            AddSyntheticContributions(synthetic, blockRow, blockContribs);
        }

        // 「淘汰」词条理论收益：100 / (100 − N) − 1 直接折算为通用额外增伤，作用于「额外伤害加成」与「输出」行
        List<StatAffixContribution> eliminationContribs = EliminationCalculator.CollectContributions(segments);
        if (eliminationContribs.Count > 0)
        {
            AddSyntheticContributions(synthetic, CalcAffixStatRow.ExtraDamageBonus, eliminationContribs);
            AddSyntheticContributions(synthetic, CalcAffixStatRow.CoreOutput, eliminationContribs);
        }

        List<StatAffixContribution>? tangleDeepenSources = isTangleSkill ? CollectTangleDeepenContributions(affixList) : null;
        StatAffixContribution? tangleHarmony = TangleResolver.ResolveHarmonyContribution(affixList, tangle);
        IReadOnlyList<ScopedDefenseBonus> scopedDefense = SlotDefenseAffixes.Collect(affixList);
        bool quadConversion = traitEffects?.HasQuadConversion == true;
        bool critLucky = luck.CritLucky;

        // 「你拥有 N 级烈焰充能」（2027-01-01）：光环技能文本「额外 +X% 火焰伤害」→ 通用额外伤害行（仅展示；DPS 由 ComputeExtraDamageByElement 单独计入火焰元素额外乘区）。
        double chargedFlamesExtra = LegendaryAffixResolver.ResolveChargedFlamesExtraFirePercent(affixList);
        if (chargedFlamesExtra != 0)
        {
            var cfContrib = new StatAffixContribution("汇总", "烈焰充能", "光环技能", "火焰充能", "等级换算", "烈焰充能",
                $"你拥有 N 级烈焰充能：额外 {Signed(chargedFlamesExtra)}% 火焰伤害（仅火焰元素额外乘区）",
                StatAffixContributionKind.Extra, chargedFlamesExtra, 1, CustomLabel: "烈焰充能");
            AddSyntheticContributions(synthetic, CalcAffixStatRow.ExtraDamageBonus, new[] { cfContrib });
            AddSyntheticContributions(synthetic, CalcAffixStatRow.CoreOutput, new[] { cfContrib });
        }

        // 「如果装备了鞋子，额外 N% 伤害和召唤物伤害」（2027-01-01）：装备鞋子时计入额外伤害（全部元素）；召唤物侧由召唤物计算器计入。
        double bootsEquippedExtra = LegendaryAffixResolver.ResolveBootsDamageExtraPercent(affixList);
        if (bootsEquippedExtra != 0)
        {
            var bootsContrib = new StatAffixContribution("汇总", "装备鞋子", "传奇装备", "鞋子", "已装备", "装备鞋子增伤",
                $"如果装备了鞋子，额外 {Signed(bootsEquippedExtra)}% 伤害和召唤物伤害（角色侧计入额外伤害，召唤物侧另计）",
                StatAffixContributionKind.Extra, bootsEquippedExtra, 1, CustomLabel: "装备鞋子");
            AddSyntheticContributions(synthetic, CalcAffixStatRow.ExtraDamageBonus, new[] { bootsContrib });
            AddSyntheticContributions(synthetic, CalcAffixStatRow.CoreOutput, new[] { bootsContrib });
        }

        // 「灵药技能持续期间，额外 N% 伤害和召唤物伤害」（2027-01-01）：与「如果装备了鞋子，额外 N% 伤害和召唤物伤害」统一按
        // 「伤害和召唤物伤害」共享短语处理（角色侧计入额外伤害，召唤物侧由召唤物计算器计入）；条件按常驻口径计入。
        double elixirSharedExtra = LegendaryAffixResolver.ResolveElixirDamageAndSummonExtraPercent(affixList);
        if (elixirSharedExtra != 0)
        {
            var elixirContrib = new StatAffixContribution("汇总", "灵药技能", "传奇装备", "灵药技能", "已激活", "灵药技能增伤",
                $"灵药技能持续期间，额外 {Signed(elixirSharedExtra)}% 伤害和召唤物伤害（角色侧计入额外伤害，召唤物侧另计）",
                StatAffixContributionKind.Extra, elixirSharedExtra, 1, CustomLabel: "灵药技能");
            AddSyntheticContributions(synthetic, CalcAffixStatRow.ExtraDamageBonus, new[] { elixirContrib });
            AddSyntheticContributions(synthetic, CalcAffixStatRow.CoreOutput, new[] { elixirContrib });
        }

        // 「未拥有屏障时，额外 N% 护甲」（2027-01-01）：未拥有屏障时计入护甲额外乘区。
        if (!(statuses?.CharacterBarrier ?? false))
        {
            List<StatAffixContribution> unbarrierArmor = CollectUnbarrieredArmorContributions(segments);
            if (unbarrierArmor.Count > 0) AddSyntheticContributions(synthetic, CalcAffixStatRow.Armor, unbarrierArmor);
        }

        // 「+(30-50)% 地面技能持续时间」（2027-01-01）：与「技能效果持续时间」加算。
        List<StatAffixContribution> groundSkillDuration = CollectGroundSkillDurationContributions(segments);
        if (groundSkillDuration.Count > 0) AddSyntheticContributions(synthetic, CalcAffixStatRow.SkillEffectDuration, groundSkillDuration);

        // 「+(45-50)% 你和周围友军移动速度」（2027-01-01）：角色自身移动速度普通提高（同描述「移动速度」词缀口径统一）。
        List<StatAffixContribution> allyMoveSpeed = CollectAllyMoveSpeedContributions(segments);
        if (allyMoveSpeed.Count > 0) AddSyntheticContributions(synthetic, CalcAffixStatRow.MoveSpeed, allyMoveSpeed);

        double finalDexterityForConversion = CalcAttributeRow(CalcAffixStatRow.Dexterity, "敏捷", Math.Max(0, dexterity), segments).ResultValue;
        var result = new Dictionary<CalcAffixStatRow, StatAffixResult>();
        foreach (CalcAffixStatRow row in Enum.GetValues<CalcAffixStatRow>())
        {
            if (IsSpecialStatRow(row))
            {
                continue;
            }

            synthetic.TryGetValue(row, out List<StatAffixContribution>? additional);
            // 电光猫影·710021「野性电光」：每有 +1% 移动速度，额外 0.4% 麻痹效果（上限 80%~120%），
            // 取已结算的「移动速度」行最终总加成折算后并入「麻痹效果」行。
            if (row == CalcAffixStatRow.ParalysisEffect
                && traitEffects?.Erica is { WildParalysisPerMoveSpeedPercent: > 0 } ericaWild
                && result.TryGetValue(CalcAffixStatRow.MoveSpeed, out StatAffixResult? moveSpeedRow))
            {
                double moveBonusPercent = (moveSpeedRow.ResultValue / GameConstants.BaseMovementSpeed - 1.0) * 100.0;
                double wildBonus = EricaTraitCalculator.WildSparkParalysisBonusAt(ericaWild.WildSparkRank, moveBonusPercent);
                if (wildBonus > 0)
                {
                    var wildContribution = new StatAffixContribution(
                        "角色", $"英雄特性 · 艾瑞卡 · 电光猫影", "电光猫影", "60 级",
                        $"Lv.{ericaWild.WildSparkRank}", "野性电光",
                        $"每有 +1% 移动速度，额外 {Num(EricaTraitCalculator.WildSparkRatioPerMoveSpeedPercent)}% 麻痹效果" +
                        $"（移动速度总加成 {Num(moveBonusPercent)}% × 0.4% = +{Num(wildBonus)}%，上限 +{Num(ericaWild.WildParalysisCapPercent)}%）",
                        StatAffixContributionKind.Percent, wildBonus, 1, "野性电光");
                    additional = additional is null
                        ? new List<StatAffixContribution> { wildContribution }
                        : new List<StatAffixContribution>(additional) { wildContribution };
                }
            }
            // 「技能范围的增加和减少的 N% 同样作用于投射物速度」（2027-01-01）：按「技能范围」行已结算的普通提高%转换，
            // 转换值作为投射物速度普通提高%并入「投射物速度」行（枚举顺序中技能范围先于投射物速度）。
            if (row == CalcAffixStatRow.ProjectileSpeed
                && result.TryGetValue(CalcAffixStatRow.SkillRange, out StatAffixResult? skillRangeConvRow))
            {
                List<StatAffixContribution> rangeConv = CollectRangeToProjectileSpeedContributions(segments, skillRangeConvRow.PercentTotal);
                if (rangeConv.Count > 0)
                {
                    AddSyntheticContributions(synthetic, CalcAffixStatRow.ProjectileSpeed, rangeConv);
                    synthetic.TryGetValue(row, out additional);
                }
            }

            // 技能自带「对移动速度加成的 N% 同样作用于该技能的额外攻击速度，至多额外 +M% 攻击速度」（2027-01-01）：
            // 取已结算的「移动速度」行总加成（(1 + 普通提高%) × 额外乘区 − 1），按 N% 换算为该技能的额外攻击速度（封顶 M%）。
            if (row == CalcAffixStatRow.AttackSpeed && skillInnate is { HasMoveSpeedConversion: true }
                && result.TryGetValue(CalcAffixStatRow.MoveSpeed, out StatAffixResult? moveSpeedConvRow))
            {
                double moveBonusPct = Math.Max(0,
                    ((1 + moveSpeedConvRow.PercentTotal / 100.0) * Math.Max(0, moveSpeedConvRow.ExtraFactor) - 1.0) * 100.0);
                double converted = Math.Min(
                    moveBonusPct * skillInnate.MoveSpeedConversionRatioPercent / 100.0,
                    skillInnate.MoveSpeedConversionCapPercent);
                if (converted > 1e-9)
                {
                    var moveConv = new StatAffixContribution(
                        "技能", skillInnate.SkillName, "技能自带", "技能描述", $"Lv.{skillInnate.Level}",
                        "移速转换额外攻击速度",
                        $"对移动速度加成的 {Num(skillInnate.MoveSpeedConversionRatioPercent)}% 同样作用于该技能的额外攻击速度（移动速度加成 {Num(moveBonusPct)}% × {Num(skillInnate.MoveSpeedConversionRatioPercent)}% = 额外 +{Num(converted)}% 攻击速度，至多 +{Num(skillInnate.MoveSpeedConversionCapPercent)}%）",
                        StatAffixContributionKind.Extra, converted, 1, "移速转换攻速");
                    AddSyntheticContributions(synthetic, CalcAffixStatRow.AttackSpeed, new[] { moveConv });
                    synthetic.TryGetValue(row, out additional);
                }
            }
            StatAffixResult computed = CalculateRow(
                row, segments, strength, intelligence, dexterity,
                selectedSkill, selectedSkillLevel, doubleChanceContribs, doubleRawSum, additional, weapon, quadConversion, critLucky,
                supportProjectileCountBonus, supportProjectileContributions, tangle, tangleDeepenSources, tangleHarmony, scopedDefense, affixList, finalDexterityForConversion,
                statuses, hasCurseSource, taggedCooldownContribs, comboPointTotal, traitEffects, supportDamage, offhandWeapon);
            if (blessingRows.Contains(row))
            {
                computed = computed with
                {
                    FormulaHint = computed.FormulaHint + " 已叠加配置项勾选祝福的基础效果（聚能每层额外 +5% 伤害；灵动每层 +4% 攻击和施法速度、额外 +2% 伤害；坚韧每层额外 -4% 受到的伤害按 0.96^层数 叠乘）。",
                };
            }

            if (row == CalcAffixStatRow.ExtraDamageBonus && supportExtraCount > 0)
            {
                computed = computed with
                {
                    FormulaHint = computed.FormulaHint + " 已计入当前主技能辅助技能提供的额外伤害词条（各辅助与词缀独立相乘，并按当前主技能标签过滤适用性；明细中「辅助 · …」项即为辅助贡献）。",
                };
            }

            if (row == CalcAffixStatRow.ExtraDamageBonus && tangleDeepenSources is { Count: > 0 })
            {
                computed = computed with
                {
                    FormulaHint = computed.FormulaHint + " 当前主技能为纠缠技能（被法术纠缠辅助），已计入「纠缠伤害加深」独立乘区（同类加深百分点相加后作为一个乘区 ×(1 + 加深合计% ÷ 100)，仅对纠缠技能生效；下方「纠缠伤害加深」分组合计为加深百分点之和）。",
                };
            }

            if (row == CalcAffixStatRow.ExtraDamageBonus && tangleHarmony is not null)
            {
                computed = computed with
                {
                    FormulaHint = computed.FormulaHint + $" 已拥有「纠缠同调」：按（纠缠数量上限 {tangle.Cap} − 敌人可附身纠缠数量 {tangle.AttachLimitPerEnemy}）× 40% = 额外 +{Num(tangleHarmony.TotalValue)}% 计入独立额外乘区。",
                };
            }

            if (row == CalcAffixStatRow.ExtraDamageBonus && eliminationContribs.Count > 0)
            {
                computed = computed with
                {
                    FormulaHint = computed.FormulaHint + " 已计入「淘汰」词条的理论收益：淘汰生命低于 N% 的敌人折算为 100 / (100 − N) − 1 的额外增伤百分点（区间取上限；召唤物 / 魔灵 / 智械等归属不计入；每条淘汰按独立额外乘区相乘）。",
                };
            }

            result[row] = computed;
        }

        // 「至少拥有 N 点闪避值时，暴击值增加 M」（2027-01-01）：按本表「闪避」行结算值判定阈值，达标时把固定暴击值
        // 加到法术暴击值与攻击暴击值（与「+N 暴击值」同口径，计入固定暴击值合计）。
        if (result.TryGetValue(CalcAffixStatRow.Evasion, out StatAffixResult? evasionSettledRow))
        {
            List<StatAffixContribution> evasionCrit = CollectEvasionThresholdCritValueContributions(segments, evasionSettledRow.ResultValue);
            if (evasionCrit.Count > 0)
            {
                foreach (CalcAffixStatRow critRow in new[] { CalcAffixStatRow.SpellCritChance, CalcAffixStatRow.AttackCritChance })
                {
                    AddSyntheticContributions(synthetic, critRow, evasionCrit);
                    synthetic.TryGetValue(critRow, out List<StatAffixContribution>? critAdditional);
                    result[critRow] = CalculateRow(
                        critRow, segments, strength, intelligence, dexterity,
                        selectedSkill, selectedSkillLevel, doubleChanceContribs, doubleRawSum, critAdditional, weapon, quadConversion, critLucky,
                        supportProjectileCountBonus, supportProjectileContributions, tangle, tangleDeepenSources, tangleHarmony, scopedDefense, affixList, finalDexterityForConversion,
                        statuses, hasCurseSource, taggedCooldownContribs, comboPointTotal, traitEffects, supportDamage);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 2027-01-01 菜单重构：从已结算的「每秒攻击速度」「攻击暴击率」「法术暴击率」行派生
    /// 「攻击速度加成 / 额外攻击速度加成 / 攻击基础暴击值 / 法术基础暴击值」4 行。
    /// 这 4 行属于专项行（<see cref="IsSpecialStatRow"/>），不进入普通 Calculate 的非专项行结果，
    /// 由 <see cref="CalculatorComputation"/> 并入 combinedStats。
    /// </summary>
    public static IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> BuildMenuDerivedRows(
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> settled)
    {
        var derived = new Dictionary<CalcAffixStatRow, StatAffixResult>();
        if (settled.TryGetValue(CalcAffixStatRow.AttackSpeed, out StatAffixResult? attackSpeedSettled))
        {
            derived[CalcAffixStatRow.AttackSpeedBonus] = BuildAttackSpeedBonusRow(attackSpeedSettled);
            derived[CalcAffixStatRow.ExtraAttackSpeedBonus] = BuildExtraAttackSpeedBonusRow(attackSpeedSettled);
        }

        if (settled.TryGetValue(CalcAffixStatRow.AttackCritChance, out StatAffixResult? attackCritSettled))
        {
            derived[CalcAffixStatRow.AttackBaseCritValue] = BuildBaseCritValueRow(
                CalcAffixStatRow.AttackBaseCritValue, attackCritSettled.ActualValue ?? 0, attackCritSettled, isAttack: true);
        }

        if (settled.TryGetValue(CalcAffixStatRow.SpellCritChance, out StatAffixResult? spellCritSettled))
        {
            derived[CalcAffixStatRow.SpellBaseCritValue] = BuildBaseCritValueRow(
                CalcAffixStatRow.SpellBaseCritValue, spellCritSettled.ActualValue ?? 0, spellCritSettled, isAttack: false);
        }

        return derived;
    }

    /// <summary>「攻击速度加成」行：取「每秒攻击速度」行的普通提高%合计（不含该装备局部攻速与额外乘区）。</summary>
    private static StatAffixResult BuildAttackSpeedBonusRow(StatAffixResult attackSpeed)
    {
        double pct = attackSpeed.PercentTotal;
        List<StatAffixContribution> contribs = attackSpeed.Contributions
            .Where(c => c.Kind == StatAffixContributionKind.Percent
                && c.CustomLabel is not ("该装备攻击速度" or "主手武器攻击速度"))
            .ToList();
        return new StatAffixResult(
            CalcAffixStatRow.AttackSpeedBonus, "攻击速度加成", Signed(pct) + "%", pct,
            0, pct, 1,
            "基础", "0%", "攻击速度加成为普通提高%合计，与「额外攻击速度加成」独立相乘",
            "普通提高合计", "「攻击速度」「攻击与施法速度 / 攻击和施法速度」非额外词缀相加（不含该装备局部攻速）", Signed(pct) + "%",
            "额外乘区", "不由本行结算，见「额外攻击速度加成」", "×1",
            "攻击速度加成", "行值显示普通提高%合计",
            "公式：攻击速度加成 = Σ「+N% 攻击速度 / 攻击与施法速度」普通提高词缀（不含「该装备攻击速度」「主手武器攻击速度」局部攻速与额外乘区）；与「每秒攻击速度」行的普通提高合计一致。",
            "当前词缀列表中暂无影响攻击速度的词缀（如「+15% 攻击速度」）。", contribs);
    }

    /// <summary>「额外攻击速度加成」行：取「每秒攻击速度」行的额外乘区折算 Π(1 + 额外%) − 1。</summary>
    private static StatAffixResult BuildExtraAttackSpeedBonusRow(StatAffixResult attackSpeed)
    {
        double extraFactor = Math.Max(0, attackSpeed.ExtraFactor);
        double extraPct = (extraFactor - 1.0) * 100.0;
        List<StatAffixContribution> contribs = attackSpeed.Contributions
            .Where(c => c.Kind == StatAffixContributionKind.Extra
                && c.CustomLabel is not ("该装备攻击速度" or "主手武器攻击速度"))
            .ToList();
        return new StatAffixResult(
            CalcAffixStatRow.ExtraAttackSpeedBonus, "额外攻击速度加成", Signed(extraPct) + "%", extraPct,
            0, extraPct, extraFactor,
            "基础", "0%", "额外攻击速度加成 = Π(1 + 额外攻击速度% ÷ 100) − 1",
            "额外词缀条数", "每条「额外 +N% 攻击速度」独立相乘", contribs.Count + " 条",
            "额外乘区", "额外攻击速度词缀独立相乘", "×" + Num(extraFactor),
            "额外攻击速度加成", "行值显示额外乘区折算后的净增益%",
            "公式：额外攻击速度加成 = [Π（1 + 额外攻击速度% ÷ 100）− 1] × 100%；不含「该装备攻击速度」局部攻速与普通提高%（见「攻击速度加成」）。",
            "当前词缀列表中暂无额外攻击速度词缀（如「额外 +10% 攻击速度」）。", contribs);
    }

    /// <summary>「基础暴击值」行：取攻击 / 法术暴击率行的基础暴击值（暴击值提高前）。</summary>
    private static StatAffixResult BuildBaseCritValueRow(
        CalcAffixStatRow row, double baseCritValue, StatAffixResult critChanceRow, bool isAttack)
    {
        string caliber = isAttack ? "攻击" : "法术";
        return new StatAffixResult(
            row, "基础暴击值", Num(baseCritValue), baseCritValue,
            baseCritValue, 0, 1,
            "基础暴击值（暴击值提高前）", Num(baseCritValue),
            isAttack
                ? "武器固有暴击值（经武器局部「该装备攻击暴击值 / 主手武器暴击值」修正）+ 固定攻击 / 通用暴击值合计"
                : "默认基础暴击值 500 + 固定法术 / 通用暴击值合计",
            "暴击值提高%", "不计入本行，见「暴击率」行", "—",
            "额外乘区", "不计入本行，见「暴击率」行", "—",
            $"{caliber}基础暴击值", "100 暴击值 = 1% " + caliber + "暴击率",
            $"公式：{caliber}基础暴击值 = "
                + (isAttack ? "（武器固有暴击值 ×（1 + 武器局部暴击值%）+ 武器局部暴击值固定）" : "默认 500")
                + " + 固定" + caliber + "/通用暴击值合计；为「暴击率」行乘以（1 + 暴击值提高%）与额外乘区、除以 100 前的基础值。",
            "当前词缀列表中暂无影响" + caliber + "暴击值的词缀。",
            critChanceRow.Contributions);
    }

    /// <summary>把额外合成贡献追加到指定计算行（已存在时复用列表，避免覆盖同行的祝福 / 特性贡献）。</summary>
    private static void AddInnateContributions(
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> synthetic,
        CalcAffixStatRow row,
        IReadOnlyList<StatAffixContribution> contributions)
    {
        if (contributions.Count > 0) AddSyntheticContributions(synthetic, row, contributions);
    }

    private static void AddSyntheticContributions(
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> synthetic,
        CalcAffixStatRow row,
        IReadOnlyList<StatAffixContribution> contributions)
    {
        if (!synthetic.TryGetValue(row, out List<StatAffixContribution>? list))
        {
            list = new List<StatAffixContribution>();
            synthetic[row] = list;
        }

        list.AddRange(contributions);
    }

    /// <summary>
    /// 把当前主技能辅助的额外伤害贡献（<see cref="SupportDamageResult.ElementExtraContributions"/>）按词条去重后并入「额外伤害加成」合成表。
    /// 仅作用于展示行 <see cref="CalcAffixStatRow.ExtraDamageBonus"/>，不参与 DPS 计算（DPS 已通过 SupportDamageResult 逐元素叠乘，避免重复）。
    /// </summary>
    private static int MergeSupportExtraDamage(
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> synthetic,
        SupportDamageResult? supportDamage)
    {
        if (supportDamage is null)
        {
            return 0;
        }

        var merged = new List<StatAffixContribution>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (IReadOnlyList<StatAffixContribution> elementList in supportDamage.ElementExtraContributions)
        {
            foreach (StatAffixContribution c in elementList)
            {
                if (c.Kind != StatAffixContributionKind.Extra || c.TotalValue == 0) continue;
                string key = string.Join("|", c.ItemTitle, c.Text, c.TotalValue.ToString("R", CultureInfo.InvariantCulture));
                if (seen.Add(key))
                {
                    merged.Add(c);
                }
            }
        }

        if (merged.Count == 0)
        {
            return 0;
        }

        if (!synthetic.TryGetValue(CalcAffixStatRow.ExtraDamageBonus, out List<StatAffixContribution>? list))
        {
            list = new List<StatAffixContribution>();
            synthetic[CalcAffixStatRow.ExtraDamageBonus] = list;
        }

        list.AddRange(merged);
        return merged.Count;
    }

    /// <summary>爆裂专用行由 <see cref="BurstSkillCalculator"/> 填充，不在通用词缀计算循环里生成。</summary>
    public static bool IsBurstStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.BurstSkillLevel
            or CalcAffixStatRow.BurstDamage
            or CalcAffixStatRow.BurstCooldown
            or CalcAffixStatRow.BurstTriggerRate
            or CalcAffixStatRow.BurstDps
            or CalcAffixStatRow.BurstArea
            or CalcAffixStatRow.BurstRageFlow;

    /// <summary>狂人2·怒影专用行由 <see cref="SeethingSpiritCalculator"/> 填充，不在通用词缀计算循环里生成。</summary>
    public static bool IsSeethingStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.SeethingPlayerDps
            or CalcAffixStatRow.SeethingSpiritDps
            or CalcAffixStatRow.SeethingTotalDps
            or CalcAffixStatRow.SeethingSpiritUptime
            or CalcAffixStatRow.SeethingSpiritAttackSpeed
            or CalcAffixStatRow.SeethingRageFlow;

    /// <summary>枪1·荣光游侠专用行由 <see cref="RangerOfGloryCalculator"/> 填充，不在通用词缀计算循环里生成。</summary>
    public static bool IsRangerStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.RangerFinalDps
            or CalcAffixStatRow.RangerDamageMultiplier
            or CalcAffixStatRow.RangerSpecialAmmoChance
            or CalcAffixStatRow.RangerMagicShotUptime
            or CalcAffixStatRow.RangerReloadTime
            or CalcAffixStatRow.RangerFireUptime
            or CalcAffixStatRow.RangerSpecialAmmoPerShot
            or CalcAffixStatRow.RangerRevival;

    /// <summary>枪2·至暗掠影专用行由 <see cref="LethalFlashCalculator"/> 填充，不在通用词缀计算循环里生成。</summary>
    public static bool IsLethalFlashStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.LethalFlashFinalDps
            or CalcAffixStatRow.LethalFlashDamageMultiplier
            or CalcAffixStatRow.LethalFlashReloadTime
            or CalcAffixStatRow.LethalFlashReloadCount
            or CalcAffixStatRow.LethalFlashFireUptime
            or CalcAffixStatRow.LethalFlashProjectileSpeed
            or CalcAffixStatRow.LethalFlashDefense
            or CalcAffixStatRow.LethalFlashRevival;

    public static bool IsZealotStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.ZealotFinalDps
            or CalcAffixStatRow.ZealotDamageMultiplier
            or CalcAffixStatRow.ZealotMagazineCapacity
            or CalcAffixStatRow.ZealotHeat
            or CalcAffixStatRow.ZealotFireUptime
            or CalcAffixStatRow.ZealotKnockback
            or CalcAffixStatRow.ZealotRevival;

    public static bool IsWindStalkerStatRow(CalcAffixStatRow row)
        => row is CalcAffixStatRow.WindStalkerFinalDps
            or CalcAffixStatRow.WindStalkerDamageMultiplier
            or CalcAffixStatRow.WindStalkerStalker
            or CalcAffixStatRow.WindStalkerMerry
            or CalcAffixStatRow.WindStalkerEye
            or CalcAffixStatRow.WindStalkerClaw
            or CalcAffixStatRow.WindStalkerRevival;

    /// <summary>所有由专项计算器填充、不由通用词缀循环生成的行。</summary>
    public static bool IsSpecialStatRow(CalcAffixStatRow row)
        => IsBurstStatRow(row) || IsSeethingStatRow(row) || IsRangerStatRow(row) || IsLethalFlashStatRow(row)
           || IsZealotStatRow(row) || IsWindStalkerStatRow(row)
           || row is CalcAffixStatRow.Block or CalcAffixStatRow.Multistrike or CalcAffixStatRow.SpellBurstChargeSpeed
               or CalcAffixStatRow.LifeRegenPerSecond or CalcAffixStatRow.ManaRegenPerSecond or CalcAffixStatRow.ShieldRegenPerSecond
               or CalcAffixStatRow.DotPhysicalFlat or CalcAffixStatRow.DotFireFlat or CalcAffixStatRow.DotColdFlat
               or CalcAffixStatRow.DotLightningFlat or CalcAffixStatRow.DotErosionFlat
               or CalcAffixStatRow.DotTraumaFlat or CalcAffixStatRow.DotIgniteFlat or CalcAffixStatRow.DotWitherFlat
               or CalcAffixStatRow.DotTotalFlat or CalcAffixStatRow.DotAggravationPerSecond
               or CalcAffixStatRow.DotAggravationEffect or CalcAffixStatRow.DotExtraAggravationEffect
               or CalcAffixStatRow.DotAggravationExtraDamage or CalcAffixStatRow.DotBaseReapSecondsPerSecond
               or CalcAffixStatRow.DotReapTime or CalcAffixStatRow.DotReapCooldownRecovery or CalcAffixStatRow.DotReapCoefficient
               or CalcAffixStatRow.DotTraumaStackCap or CalcAffixStatRow.DotIgniteStackCap or CalcAffixStatRow.DotWitherStackCap
               or CalcAffixStatRow.DotIgniteDuration or CalcAffixStatRow.DotTraumaDuration
               or CalcAffixStatRow.DotWitherDuration or CalcAffixStatRow.DotAilmentDuration
               or CalcAffixStatRow.GroundChargeRecoverySpeed or CalcAffixStatRow.GroundChargeStackCap
               or CalcAffixStatRow.DotDamageBonus or CalcAffixStatRow.DotElementDamageBonus or CalcAffixStatRow.DotExtraDamageBonus
               or CalcAffixStatRow.SpacetimeElapseBonus
               or CalcAffixStatRow.IgniteChance or CalcAffixStatRow.BleedChance or CalcAffixStatRow.WitherChance
               or CalcAffixStatRow.ContinuousDps
               or CalcAffixStatRow.SummonBaseFlat or CalcAffixStatRow.SummonSkillMultiplier
               or CalcAffixStatRow.SummonSpeed or CalcAffixStatRow.SummonDamageBonus
               or CalcAffixStatRow.SummonExtraDamageBonus or CalcAffixStatRow.SummonCritChance
               or CalcAffixStatRow.SummonCritDamage or CalcAffixStatRow.SummonCount
               or CalcAffixStatRow.SummonDps
               or CalcAffixStatRow.SummonMaxLife or CalcAffixStatRow.SummonMoveSpeed
               or CalcAffixStatRow.SummonSkillRange or CalcAffixStatRow.MagusInitialGrowth
               or CalcAffixStatRow.ImmuneFrostbite or CalcAffixStatRow.ImmuneFreeze
               or CalcAffixStatRow.ImmuneStun or CalcAffixStatRow.ImmuneKnockback
               or CalcAffixStatRow.ImmuneWeakness or CalcAffixStatRow.ImmuneSlow
               or CalcAffixStatRow.ImmuneTaunt or CalcAffixStatRow.ImmuneBlind
               or CalcAffixStatRow.ImmuneIgnite or CalcAffixStatRow.ImmuneParalysis
               or CalcAffixStatRow.ImmuneWither or CalcAffixStatRow.ImmuneTrauma
               or CalcAffixStatRow.ImmuneCurse
               or CalcAffixStatRow.SpiritSourceEffect or CalcAffixStatRow.ChannelSpeed
               or CalcAffixStatRow.OmenAccumulationEfficiency or CalcAffixStatRow.DeteriorationChance
               or CalcAffixStatRow.DeteriorationDamage or CalcAffixStatRow.DeteriorationDuration or CalcAffixStatRow.DeteriorationDps
               or CalcAffixStatRow.KnockbackDistance or CalcAffixStatRow.BreakChargeRecoverySpeed
               or CalcAffixStatRow.SlashChance or CalcAffixStatRow.ComboPoint or CalcAffixStatRow.ComboFinisherAmp or CalcAffixStatRow.CurseEffect
               or CalcAffixStatRow.ElixirChargeProgressPerSecond or CalcAffixStatRow.ManaDamagePriority
               or CalcAffixStatRow.DominancePerSecond or CalcAffixStatRow.EnhancedSkillChance
               or CalcAffixStatRow.UltimateSkillCooldownRecoverySpeed or CalcAffixStatRow.UltimateSkillDamage
               or CalcAffixStatRow.UltimateSkillAilmentDamage or CalcAffixStatRow.DeflectionCap
               or CalcAffixStatRow.FortitudeCap
               or CalcAffixStatRow.DamageBuffer or CalcAffixStatRow.AvoidDamageChance
               or CalcAffixStatRow.DamageTransferToSummon or CalcAffixStatRow.MagusMaxCount or CalcAffixStatRow.BombardmentWaves
               or CalcAffixStatRow.ChargePointCap
               or CalcAffixStatRow.CritDamageReduction or CalcAffixStatRow.MarkEffect or CalcAffixStatRow.ElixirSkillEffect or CalcAffixStatRow.ProjectileSplitCount
               or CalcAffixStatRow.RayCount
               or CalcAffixStatRow.CoreSpellExtraCastChance or CalcAffixStatRow.GuideLayerUpper
               or CalcAffixStatRow.GuideLayerLower
               // 2027-01-01 菜单重构新增行：均由专项计算 / CalculatorComputation 填充
               or CalcAffixStatRow.HitDamage or CalcAffixStatRow.ArmorPenetration or CalcAffixStatRow.ResistancePenetration
               or CalcAffixStatRow.AttackSpeedBonus or CalcAffixStatRow.ExtraAttackSpeedBonus
               or CalcAffixStatRow.AttackBaseCritValue or CalcAffixStatRow.SpellBaseCritValue
               or CalcAffixStatRow.SpellBurstCapStacks or CalcAffixStatRow.SpellBurstExtraDamage
               or CalcAffixStatRow.TangleAttachCount or CalcAffixStatRow.TangleMaxCount or CalcAffixStatRow.TangleExtraDamage
               or CalcAffixStatRow.MultistrikeChance or CalcAffixStatRow.MultistrikeDamageIncrement
               or CalcAffixStatRow.MultistrikeExtraIncrement or CalcAffixStatRow.MultistrikeCount or CalcAffixStatRow.MultistrikeDamage
               or CalcAffixStatRow.ParalysisPerStackExtra or CalcAffixStatRow.PhantomCount
               or CalcAffixStatRow.GroundChargePerStackExtra or CalcAffixStatRow.ElixirSkillDuration
               // 2027-01-02「贯注」菜单 5 行：由 FocusChannelCalculator 填充
               or CalcAffixStatRow.FocusChannelSpeedSum or CalcAffixStatRow.FocusExtraChannelSpeedFactor
               or CalcAffixStatRow.FocusExtraTriggerChance or CalcAffixStatRow.FocusChargePerGain
               or CalcAffixStatRow.FocusTriggersPerSecond;

    /// <summary>
    /// 枪3 弹匣容量换算：统计词缀列表中非「技能」来源的 +投射物数量 与 +投射物分裂数量/次数；
    /// 技能本身与其连接的辅助技能不在此列表口径内；基础特性自带的 +2 由枪3计算器另行加入。
    /// </summary>
    public static (double ProjectileCount, double SplitCount) CalculateMagazineCapacityBonuses(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings: null, traitEffects: null);
        double projectileCount = 0;
        double splitCount = 0;
        foreach (SegmentItem item in segments)
        {
            if (string.Equals(item.Group.SourceTab, "技能", StringComparison.Ordinal))
            {
                continue;
            }

            if (HasProjectileCountText(item.Segment))
            {
                foreach (Match m in ProjectileCountRegex.Matches(item.Segment))
                {
                    if (MatchGenericProjectileCount(item.Segment, m, out double value, out _) && value != 0)
                    {
                        projectileCount += value * item.Mult;
                    }
                }
            }

            if (item.Segment.Contains("投射物分裂", StringComparison.Ordinal))
            {
                foreach (Match m in ProjectileSplitRegex.Matches(item.Segment))
                {
                    if (item.Segment.Contains("每", StringComparison.Ordinal)
                        || item.Segment.Contains("该技能", StringComparison.Ordinal)
                        || item.Segment.Contains("被辅助技能", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    string txt = m.Groups["hi"].Success ? m.Groups["hi"].Value : m.Groups["num"].Value;
                    if (double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value != 0)
                    {
                        double signed = m.Groups["outer"].Success && m.Groups["outer"].Value == "-" ? -Math.Abs(value) : value;
                        splitCount += signed * item.Mult;
                    }
                }
            }
        }

        return (projectileCount, splitCount);
    }

    /// <summary>解析词缀列表中的击退距离净增益（%）；条件“每…”与转换说明不计入。</summary>
    public static double CalculateKnockbackDistancePercent(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings: null, traitEffects: null);
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("击退距离", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in KnockbackDistanceRegex.Matches(item.Segment))
            {
                if (!MatchGenericOtherStat(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(
                    item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        return (100 + pct) * extraFactor - 100;
    }

    /// <summary>
    /// 解析词缀列表中的投射物速度净增益（%）：(100 + 普通提高合计) × Π(1 + 额外提高%) − 100；
    /// 供枪2「掠影弹匣」的装填速度 / 装填数量换算使用；不新增展示行。
    /// </summary>
    public static double CalculateProjectileSpeedPercent(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings: null, traitEffects: null);
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("投射物速度", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in ProjectileSpeedRegex.Matches(item.Segment))
            {
                if (!MatchGenericOtherStat(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(
                    item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        return (100 + pct) * extraFactor - 100;
    }

    /// <summary>
    /// 核心天赋「狂风」专属投射物速度口径：只统计角色本身的普通投射物速度提高百分点
    /// （装备 / 天赋 / 追忆 / 契灵 / 光环提供的速度均计入），**排除额外投射物速度与辅助技能带来的投射物速度**。
    /// 供 <see cref="Calculation.CalculatorComputation.ResolveGaleExtraFactor"/> 按 60% 转为投射物额外伤害。
    /// </summary>
    public static double CalculateGaleProjectileSpeedPercent(
        BuildAffixList affixList, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null,
        double skillRangeNormalPct = 0)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings, traitEffects);
        double pct = 0;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("投射物速度", StringComparison.Ordinal)) continue;
            // 排除挂载辅助技能带来的速度；被动光环技能（如「精准投射」）提供的速度属于角色本身，保留
            if (IsSupportSkillSource(item.Group)) continue;
            foreach (Match m in ProjectileSpeedRegex.Matches(item.Segment))
            {
                if (!MatchGenericOtherStat(item.Segment, m, out double value, out bool isExtra)
                    || isExtra || value == 0)
                {
                    continue;
                }

                pct += value * item.StackScale * item.Mult;
            }
        }

        // 「技能范围的增加和减少的 N% 同样作用于投射物速度」（2027-01-01）：转换出的投射物速度属于角色本身普通投射物速度提高，
        // 一并纳入狂风口径（狂风再按比例转为额外投射物伤害）。
        double rangeToProjectileRatio = LegendaryAffixResolver.ResolveSkillRangeToProjectileSpeedRatio(affixList);
        if (rangeToProjectileRatio != 0 && Math.Abs(skillRangeNormalPct) > 1e-9)
        {
            pct += skillRangeNormalPct * rangeToProjectileRatio / 100.0;
        }

        return double.IsNaN(pct) || double.IsInfinity(pct) ? 0 : pct;
    }

    /// <summary>是否为挂载在主技能上的辅助技能词缀来源（区别于被动光环技能）。</summary>
    private static bool IsSupportSkillSource(BuildAffixGroup group)
        => string.Equals(group.SourceBadge, "辅助", StringComparison.Ordinal)
            || group.ItemTitle.StartsWith("辅助 ·", StringComparison.Ordinal);

    /// <summary>供配置页摘要快速读取「麻痹效果」行结果（仅解析该行，不做整表计算）；不叠加祝福 / 特性合成贡献。</summary>
    public static StatAffixResult CalculateParalysisEffect(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings: null, traitEffects: null);
        return CalcOtherPercentRow(
            CalcAffixStatRow.ParalysisEffect, "麻痹效果", segments,
            ParalysisEffectRegex, HasParalysisEffectText, ParalysisEffectCapRegex, MatchParalysisEffect);
    }

    /// <summary>
    /// 仅解析「光环效果」行（通用非专属词缀口径），供光环技能按实际光环效果放大其效果数值时读取
    /// （<see cref="AuraEffectBonus"/>）；不叠加祝福 / 特性合成贡献，与整表计算中该行口径一致。
    /// </summary>
    public static StatAffixResult CalculateAuraEffect(BuildAffixList affixList)
    {
        ArgumentNullException.ThrowIfNull(affixList);
        SegmentItem[] segments = MaterializeSegments(affixList, blessings: null, traitEffects: null);
        return CalcOtherPercentRow(
            CalcAffixStatRow.AuraEffect, "光环效果", segments,
            AuraEffectRegex, HasAuraEffectText, AuraEffectCapRegex);
    }

    /// <summary>把英雄特性解析出的贡献并入指定计算行的合成贡献表（与配置项祝福合成贡献同链路）。</summary>
    private static void MergeTraitContributions(
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> map,
        HeroTraitEffects? traits,
        double rawDoubleChanceSum)
    {
        if (traits is null)
        {
            return;
        }

        static void Add(Dictionary<CalcAffixStatRow, List<StatAffixContribution>> target, CalcAffixStatRow row, IReadOnlyList<StatAffixContribution> items)
        {
            if (items.Count == 0)
            {
                return;
            }

            if (!target.TryGetValue(row, out List<StatAffixContribution>? list))
            {
                list = new List<StatAffixContribution>();
                target[row] = list;
            }

            list.AddRange(items);
        }

        Add(map, CalcAffixStatRow.CoreOutput, traits.GenericExtraDamage);

        var extraDamage = new List<StatAffixContribution>(traits.GenericExtraDamage.Count + traits.ExtraDamageOnly.Count + 1);
        extraDamage.AddRange(traits.GenericExtraDamage);
        extraDamage.AddRange(traits.ExtraDamageOnly);
        if (traits.CreateQuadConversionContribution(rawDoubleChanceSum) is { } quad)
        {
            extraDamage.Add(quad);
        }

        Add(map, CalcAffixStatRow.ExtraDamageBonus, extraDamage);
        Add(map, CalcAffixStatRow.Armor, traits.DefenseValueExtra);
        Add(map, CalcAffixStatRow.Evasion, traits.DefenseValueExtra);
        Add(map, CalcAffixStatRow.MoveSpeed, traits.MoveSpeedPercent);
        Add(map, CalcAffixStatRow.AttackSpeed, traits.AttackSpeedPercent);
        Add(map, CalcAffixStatRow.AttackDamage, traits.AttackDamageExtra);
        Add(map, CalcAffixStatRow.AttackCritChance, traits.AttackCritChancePercent);
        Add(map, CalcAffixStatRow.SpellCritChance, traits.SpellCritChancePercent);
        Add(map, CalcAffixStatRow.SkillRange, traits.SkillRangePercent);
        Add(map, CalcAffixStatRow.SkillEffectDuration, traits.SkillEffectDurationPercent);
        Add(map, CalcAffixStatRow.DivineGiftCooldownRecoverySpeed, traits.DivineGiftCooldownRecoveryExtra);
        Add(map, CalcAffixStatRow.DamageReduction, traits.DamageReduction);
        Add(map, CalcAffixStatRow.HitDamageReduction, traits.StatusHitReduction);
        Add(map, CalcAffixStatRow.ProjectileCount, traits.ProjectileCountBonus);
        if (traits.Gemma is { } gemma)
        {
            // 冰焰特性：元素额外伤害 / 淘汰增伤 / 机制说明展示到「额外伤害加成」行；冰结效果行；持续减伤行（甜痛魔灵之源）。
            Add(map, CalcAffixStatRow.ExtraDamageBonus, gemma.ExtraDamageRowContributions);
            Add(map, CalcAffixStatRow.FrostbiteEffect, gemma.FrostbiteEffectContributions);
            Add(map, CalcAffixStatRow.DotDamageReduction, gemma.DotReductionContributions);
        }
        if (traits.Oracle is { } oracle)
        {
            // 神谕者特性：额外伤害 / 机制说明展示到「额外伤害加成」行；攻击和施法速度同时作用于攻击速度与施法速度行。
            Add(map, CalcAffixStatRow.ExtraDamageBonus, oracle.ExtraDamageRowContributions);
        }
        if (traits.UltimateOne is { } ultimateOne)
        {
            // 最终之人：机制说明 / 追忆复苏明细展示到「额外伤害加成」行（0 值额外贡献不改变乘区）。
            Add(map, CalcAffixStatRow.ExtraDamageBonus, ultimateOne.SummaryContributions);
        }
        Add(map, CalcAffixStatRow.CooldownRecoverySpeed, traits.CooldownRecoverySpeedPercent);
        Add(map, CalcAffixStatRow.ParalysisEffect, traits.ParalysisEffectContributions);
        Add(map, CalcAffixStatRow.GroundChargeRecoverySpeed, traits.GroundChargeRecoverySpeedPercent);
        Add(map, CalcAffixStatRow.ManaSealCompensation, traits.ManaSealCompensationPercent);
        if (traits.AttackAndCastSpeedPercent.Count > 0)
        {
            Add(map, CalcAffixStatRow.AttackSpeed, traits.AttackAndCastSpeedPercent);
            Add(map, CalcAffixStatRow.CastsPerSecond, traits.AttackAndCastSpeedPercent);
        }
    }

    /// <summary>构造已勾选祝福的基础效果合成贡献（供对应计算行并入普通百分比 / 额外乘区 / 减伤乘区）。</summary>
    private static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> BuildBlessingBaseContributions(BlessingSnapshot? blessings, bool focusConverted = false)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        if (blessings is null)
        {
            return map;
        }

        var extraDamage = new List<StatAffixContribution>();
        if (!focusConverted && blessings.IsFocusEnabled && blessings.FocusStacks > 0)
        {
            double val = GameConstants.FocusBlessingExtraDamagePerStackPercent * blessings.FocusStacks;
            extraDamage.Add(new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "聚能祝福", $"{blessings.FocusStacks} 层", "聚能祝福",
                $"每层额外 +{Num(GameConstants.FocusBlessingExtraDamagePerStackPercent)}% 伤害 × {blessings.FocusStacks} 层",
                StatAffixContributionKind.Extra, val, 1, CustomLabel: "祝福"));
        }

        if (blessings.IsAgilityEnabled && blessings.AgilityStacks > 0)
        {
            double val = GameConstants.AgilityBlessingExtraDamagePerStackPercent * blessings.AgilityStacks;
            extraDamage.Add(new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "灵动祝福", $"{blessings.AgilityStacks} 层", "灵动祝福",
                $"每层额外 +{Num(GameConstants.AgilityBlessingExtraDamagePerStackPercent)}% 伤害 × {blessings.AgilityStacks} 层",
                StatAffixContributionKind.Extra, val, 1, CustomLabel: "祝福"));
        }

        if (extraDamage.Count > 0)
        {
            map[CalcAffixStatRow.ExtraDamageBonus] = new List<StatAffixContribution>(extraDamage);
            map[CalcAffixStatRow.CoreOutput] = new List<StatAffixContribution>(extraDamage);
        }

        if (blessings.IsAgilityEnabled && blessings.AgilityStacks > 0)
        {
            double speed = GameConstants.AgilityBlessingSpeedPerStackPercent * blessings.AgilityStacks;
            var speedContribution = new StatAffixContribution(
                "配置项", "自身祝福", "祝福", "灵动祝福", $"{blessings.AgilityStacks} 层", "灵动祝福",
                $"每层 +{Num(GameConstants.AgilityBlessingSpeedPerStackPercent)}% 攻击和施法速度 × {blessings.AgilityStacks} 层",
                StatAffixContributionKind.Percent, speed, 1, CustomLabel: "祝福");
            map[CalcAffixStatRow.CastSpeedBonus] = new List<StatAffixContribution> { speedContribution };
            map[CalcAffixStatRow.CastsPerSecond] = new List<StatAffixContribution>(map[CalcAffixStatRow.CastSpeedBonus]);
            map[CalcAffixStatRow.AttackSpeed] = new List<StatAffixContribution>(map[CalcAffixStatRow.CastSpeedBonus]);
        }

        if (blessings.IsTenacityEnabled && blessings.TenacityStacks > 0)
        {
            map[CalcAffixStatRow.DamageReduction] = new List<StatAffixContribution>
            {
                new StatAffixContribution(
                    "配置项", "自身祝福", "祝福", "坚韧祝福", $"{blessings.TenacityStacks} 层", "坚韧祝福",
                    $"每层额外 -{Num(GameConstants.TenacityBlessingDamageReductionPerStackPercent)}% 受到的伤害（叠乘）× {blessings.TenacityStacks} 层，承伤系数 0.96^{blessings.TenacityStacks} = {blessings.TenacityDamageTakenFactor.ToString("0.####", CultureInfo.InvariantCulture)}",
                    StatAffixContributionKind.Reduction, blessings.TenacityDamageReductionPercent, 1, CustomLabel: "祝福"),
            };
        }

        return map;
    }

    /// <summary>计算树「核心 - 生存」行使用的有效生命池词缀明细（把生命与护盾专项计算器的明细合并并标注归属）。</summary>
    public static IReadOnlyList<StatAffixContribution> CombinePoolContributions(
        LifeCalculationResult life,
        ShieldCalculationResult shield)
    {
        ArgumentNullException.ThrowIfNull(life);
        ArgumentNullException.ThrowIfNull(shield);

        var list = new List<StatAffixContribution>(life.Contributions.Count + shield.Contributions.Count);
        foreach (LifeAffixContribution c in life.Contributions)
        {
            list.Add(new StatAffixContribution(
                c.SourceTab, c.ItemTitle, c.SourceBadge, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
                c.Kind == LifeAffixKind.Extra ? StatAffixContributionKind.Extra
                    : c.Kind == LifeAffixKind.Percent ? StatAffixContributionKind.Percent
                    : StatAffixContributionKind.Flat,
                c.Value, c.Multiplier, CustomLabel: "生命"));
        }

        foreach (ShieldAffixContribution c in shield.Contributions)
        {
            list.Add(new StatAffixContribution(
                c.SourceTab, c.ItemTitle, c.SourceBadge, c.SlotLabel, c.TierBadge, c.AffixName, c.Text,
                c.Kind == ShieldAffixKind.Extra ? StatAffixContributionKind.Extra
                    : c.Kind == ShieldAffixKind.Percent ? StatAffixContributionKind.Percent
                    : StatAffixContributionKind.Flat,
                c.Value, c.Multiplier, CustomLabel: "护盾"));
        }

        return list;
    }

    private static StatAffixResult CalculateRow(
        CalcAffixStatRow row,
        SegmentItem[] segments,
        double strength,
        double intelligence,
        double dexterity,
        Skill? selectedSkill,
        int selectedSkillLevel,
        List<StatAffixContribution> doubleChanceContribs,
        double doubleRawSum,
        IReadOnlyList<StatAffixContribution>? additional,
        AttackWeaponSnapshot? weapon,
        bool quadConversion,
        bool critLucky,
        double supportProjectileCountBonus = 0,
        IReadOnlyList<StatAffixContribution>? supportProjectileContributions = null,
        TangleSnapshot? tangle = null,
        IReadOnlyList<StatAffixContribution>? tangleDeepenSources = null,
        StatAffixContribution? tangleHarmonyContribution = null,
        IReadOnlyList<ScopedDefenseBonus>? scopedDefense = null,
        BuildAffixList? affixList = null,
        double finalDexterity = 0,
        StatusConfig? statuses = null,
        bool hasCurseSource = false,
        IReadOnlyList<StatAffixContribution>? taggedCooldown = null,
        double comboPointTotal = 0,
        HeroTraitEffects? traitEffects = null,
        SupportDamageResult? supportDamage = null,
        AttackWeaponSnapshot? offhandWeapon = null)
    {
        return row switch
        {
            CalcAffixStatRow.CoreOutput => CalcCoreOutput(segments, additional),
            CalcAffixStatRow.MoveSpeed => CalcFlatPercentRow(
                row, "移动速度", "%", segments, MatchMoveSpeed, HasMoveSpeedText,
                baseValue: GameConstants.BaseMovementSpeed, baseLabel: "基础移动速度", baseFormula: "角色基础移动速度 6.5 米/秒",
                resultUnit: " 米/秒", roundResult: false,
                formulaHint: "公式：最终移动速度 = 基础值合计（米/秒）×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计为角色基础移动速度 6.5 米/秒；百分比合计为普通移动速度提高% 相加；额外词缀独立相乘。含条件触发词缀，天赋节点按点数放大。",
                unifiedSummaryCards: true, resultLabelOverride: "最终移动速度",
                summaryBaseFormula: $"基础移动速度 {Num(GameConstants.BaseMovementSpeed)} 米/秒",
                summaryPercentSubText: "普通移动速度提高% 相加",
                additional: additional),
            CalcAffixStatRow.SkillRange => CalcFlatPercentRow(
                row, "技能范围", "%", segments, MatchSkillRange, HasSkillRangeText,
                baseValue: 100, baseLabel: "基础技能范围", baseFormula: "基础技能范围视为 100%",
                resultUnit: "%", roundResult: false,
                formulaHint: "公式：技能范围 = 100% ×（1 + 技能范围提高% ÷ 100）× Π（1 + 额外技能范围% ÷ 100）；计入通用「技能范围」词缀，以及与所选技能 tag 匹配的「XX技能范围」（如「火焰技能范围」「地面技能范围」）和「幻影索敌范围」（视为影袭技能专用）。",
                additional: additional),
            CalcAffixStatRow.Armor => CalcDefenseRow(
                row, "护甲", segments, MatchArmor, HasArmorText, DefenseChannel.Armor, scopedDefense,
                formulaHint: "公式：最终护甲值 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础护甲 0 + 全局固定护甲词缀合计 + 各装备自身固定护甲（「+N 该装备护甲值」等，经该装备局部普通百分比与局部额外乘区放大后的合计）；百分比合计计入全局护甲值%、「防御值%」等普通百分比，不含「该装备 +N%」与「从<部位>获得」局部百分比；额外词缀（含全局「额外 +N% 防御值」）独立相乘。不含护甲减伤穿透与护甲有效率。",
                additional),
            CalcAffixStatRow.Evasion => CalcDefenseRow(
                row, "闪避", segments, MatchEvasion, HasEvasionText, DefenseChannel.Evasion, scopedDefense,
                formulaHint: "公式：最终闪避值 = 基础值合计 ×（1 + 百分比合计 ÷ 100）×（1 + 额外合计 ÷ 100）。基础值合计 = 基础闪避 0 + 全局固定闪避词缀合计 + 各装备自身固定闪避（「+N 该装备闪避值」等，经该装备局部普通百分比与局部额外乘区放大后的合计）；百分比合计计入全局闪避值%、「防御值%」、每 N 点敏捷 +X% 闪避等普通百分比，不含「该装备 +N%」与「从<部位>获得」局部百分比；额外词缀（含全局「额外 +N% 防御值」）独立相乘。不含闪避上限。",
                additional, finalDexterity),
            CalcAffixStatRow.DamageReduction => CalcReductionRow(
                row, "减伤", segments, MatchGeneralDamageReduction, s => s.Contains("受到的伤害", StringComparison.Ordinal),
                "受到的伤害（无类型限定）",
                "公式：有效减伤率 = [1 − Π（1 − 减伤词缀百分点 ÷ 100）] × 100%。统计通用「受到的伤害」为负值的词缀（转为正向减伤百分点），各减伤词缀独立乘区折算。",
                additional),
            CalcAffixStatRow.HitDamageReduction => CalcReductionRow(
                row, "击中减伤", segments, MatchHitDamageReduction, s => s.Contains("受到", StringComparison.Ordinal),
                "受到的物理 / 元素 / 攻击 / 法术等类型伤害",
                "公式：有效减伤率 = [1 − Π（1 − 减伤词缀百分点 ÷ 100）] × 100%。统计「受到的物理/元素/火焰/冰冷/闪电/腐蚀/攻击/法术伤害」负向词缀（排除持续伤害专属与伤害转化/转移）；通用「受到的伤害」见「减伤」行。",
                additional),
            CalcAffixStatRow.DotDamageReduction => CalcReductionRow(
                row, "持续减伤", segments, MatchDotDamageReduction, s => s.Contains("受到的持续伤害", StringComparison.Ordinal),
                "受到的持续伤害",
                "公式：有效减伤率 = [1 − Π（1 − 减伤词缀百分点 ÷ 100）] × 100%。统计「受到的持续伤害」为负值的词缀（如「额外 -15% 受到的持续伤害」）。",
                additional),

            CalcAffixStatRow.SpellDamage => CalcDamageBonusRow(
                row, "法术伤害", segments, MatchCommonPercent, HasSpellDamageText,
                includeBaseKeyword: null,
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%。仅统计标签为「法术伤害」的词缀（元素/属性专项增伤与通用伤害加成不含在内）。",
                additional: additional),
            CalcAffixStatRow.AttackDamage => CalcDamageBonusRow(
                row, "攻击伤害", segments, MatchCommonPercent, HasAttackDamageText,
                includeBaseKeyword: null,
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%。仅统计标签为「攻击伤害」的词缀。",
                additional: additional),
            CalcAffixStatRow.WitherDamage => CalcDamageBonusRow(
                row, "凋零伤害", segments, MatchCommonPercent, HasWitherText,
                includeBaseKeyword: "凋零",
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%，统计「凋零伤害」增伤词缀；同时关联「基础凋零伤害」点伤词缀（均值合计显示在左上卡片，不计入增伤% 加法）。",
                additional: additional),
            CalcAffixStatRow.IgniteDamage => CalcDamageBonusRow(
                row, "点燃伤害", segments, MatchCommonPercent, HasIgniteText,
                includeBaseKeyword: "点燃",
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%，统计「点燃伤害」增伤词缀；同时关联「基础点燃伤害」点伤词缀（均值合计显示在左上卡片，不计入增伤% 加法）。",
                additional: additional),
            CalcAffixStatRow.TraumaDamage => CalcDamageBonusRow(
                row, "创伤伤害", segments, MatchCommonPercent, HasTraumaText,
                includeBaseKeyword: "创伤",
                formulaHint: "公式：综合增伤% = [(1 + 普通增伤% ÷ 100) × Π（1 + 额外增伤% ÷ 100） − 1] × 100%，统计「创伤伤害」增伤词缀；同时关联「基础创伤伤害」点伤词缀（均值合计显示在左上卡片，不计入增伤% 加法）。",
                additional: additional),

            CalcAffixStatRow.Strength => CalcAttributeRow(CalcAffixStatRow.Strength, "力量", Math.Max(0, strength), segments),
            CalcAffixStatRow.Intelligence => CalcAttributeRow(CalcAffixStatRow.Intelligence, "智慧", Math.Max(0, intelligence), segments),
            CalcAffixStatRow.Dexterity => CalcAttributeRow(CalcAffixStatRow.Dexterity, "敏捷", Math.Max(0, dexterity), segments),

            CalcAffixStatRow.DamageBonus => CalcAdditivePercentRow(
                row, "伤害加成", segments, MatchCommonPercent, HasPercentDamageText,
                includeExtra: false, resultName: "总伤害加成",
                formulaHint: "公式：伤害加成 = 所有通用「伤害」非额外百分比词缀的百分点之和（如「+9% 伤害」「+18% 伤害」，不含特定伤害类型或带「额外」前缀的词缀）。已并入所选技能自带「该技能 +N% 伤害」（合成贡献，仅作用于当前所选技能）。",
                additional: additional),
            CalcAffixStatRow.ExtraDamageBonus => CalcExtraDamageBonusRow(segments, doubleChanceContribs, doubleRawSum, additional, tangleDeepenSources, tangleHarmonyContribution, CollectTaggedDeepenContributions(affixList, selectedSkill, comboPointTotal), statuses, hasCurseSource),
            CalcAffixStatRow.DoubleDamageChance => CalcDoubleDamageChance(doubleChanceContribs, doubleRawSum, quadConversion),
            CalcAffixStatRow.BuffChargePoints or CalcAffixStatRow.BuffDuration or CalcAffixStatRow.BuffCooldown
                or CalcAffixStatRow.BuffLifeRegenPerSecond or CalcAffixStatRow.BuffManaRegenPerSecond => new StatAffixResult(
                    row, "增益", "--", 0, 0, 0, 1,
                    "说明", "--", "由 BuffCalculationCalculator 在增益模式填充",
                    "基础值", "--", "--", "百分比", "--", "--",
                    "结果", "--", "由 BuffCalculationCalculator 填充", "仅增益模式显示",
                    Array.Empty<StatAffixContribution>()),

            CalcAffixStatRow.CastsPerSecond => CalcCastsPerSecond(segments, selectedSkill, selectedSkillLevel, additional),
            CalcAffixStatRow.CastSpeedBonus => CalcAdditivePercentRow(
                row, "施法速度加成", segments, MatchCastSpeed, HasCastSpeedText,
                includeExtra: false, resultName: "施法速度加成合计",
                formulaHint: "公式：施法速度加成 = 非「额外」的「施法速度」「攻击与施法速度」百分比词缀百分点之和（不含额外乘区与固定次数）。",
                additional),
            CalcAffixStatRow.ExtraCastSpeedBonus => CalcExtraOnlyRow(
                row, "额外施法速度加成", segments, MatchCastSpeed, HasCastSpeedText,
                formulaHint: "公式：额外施法速度总加成 = [Π（1 + 各额外词缀% ÷ 100） − 1] × 100%。统计带「额外」的施法速度 / 攻击与施法速度词缀（含「额外 +N% 施法速度」与「+N% 额外施法速度」写法），各自独立相乘。",
                additional: additional),

            CalcAffixStatRow.SpellCritChance => CalcSpellCritChance(segments, critLucky, additional, selectedSkill),
            CalcAffixStatRow.SpellCritDamage => CalcSpellCritDamage(segments, selectedSkill, additional),
            CalcAffixStatRow.AttackSpeed => CalcAttackSpeedRow(segments, weapon, additional, selectedSkill, affixList, offhandWeapon),
            CalcAffixStatRow.AttackCritChance => CalcAttackCritChance(segments, weapon, critLucky, additional, selectedSkill),
            CalcAffixStatRow.AttackCritDamage => CalcAttackCritDamage(segments, selectedSkill, additional),

            CalcAffixStatRow.AuraEffect => CalcOtherPercentRow(
                row, "光环效果", segments, AuraEffectRegex, HasAuraEffectText, AuraEffectCapRegex),
            CalcAffixStatRow.ManaSealCompensation => CalcOtherPercentRow(
                row, "魔力封印补偿", segments, ManaSealCompensationRegex, HasManaSealCompensationText, ManaSealCompensationCapRegex,
                additional: additional),
            CalcAffixStatRow.SkillEffectDuration => CalcOtherPercentRow(
                row, "技能效果持续时间", segments, SkillEffectDurationRegex, HasSkillEffectDurationText, SkillEffectDurationCapRegex, additional: additional),
            CalcAffixStatRow.CooldownRecoverySpeed => CalcOtherPercentRow(
                row, "冷却回复速度", segments, CooldownRecoverySpeedRegex, HasCooldownRecoverySpeedText, CooldownRecoverySpeedCapRegex,
                additional: taggedCooldown is { Count: > 0 }
                    ? (additional is { Count: > 0 } ? taggedCooldown.Concat(additional).ToList() : taggedCooldown)
                    : additional),
            CalcAffixStatRow.DivineGiftCooldownRecoverySpeed => CalcOtherPercentRow(
                row, "神赐冷却回复速度", segments, DivineGiftCooldownRecoverySpeedRegex, HasDivineGiftCooldownRecoverySpeedText, DivineGiftCooldownRecoverySpeedCapRegex, additional: additional),
            CalcAffixStatRow.ProjectileCount => CalcProjectileCountRow(segments, selectedSkill, selectedSkillLevel, additional, supportProjectileCountBonus, supportProjectileContributions, supportDamage),
            CalcAffixStatRow.ProjectileSpeed => CalcProjectileSpeedRow(segments, additional),
            CalcAffixStatRow.ProjectilePenetration => CalcProjectileStackCountRow(
                CalcAffixStatRow.ProjectilePenetration, "穿透次数", segments, ProjectilePenetrationRegex, additional),
            CalcAffixStatRow.ProjectileBounce => CalcProjectileStackCountRow(
                CalcAffixStatRow.ProjectileBounce, "弹射次数", segments, ProjectileBounceRegex, additional),
            CalcAffixStatRow.TangleCount => CalcTangleCountRow(tangle ?? TangleSnapshot.Empty),
            CalcAffixStatRow.FrostbiteEffect => CalcOtherPercentRow(
                row, "冰结效果", segments, FrostbiteEffectRegex, HasFrostbiteEffectText, FrostbiteEffectCapRegex, MatchFrostbiteEffect,
                additional: additional),
            CalcAffixStatRow.FrostbiteValue => CalcFrostbiteValueRow(segments, traitEffects),
            CalcAffixStatRow.ParalysisEffect => CalcOtherPercentRow(
                row, "麻痹效果", segments, ParalysisEffectRegex, HasParalysisEffectText, ParalysisEffectCapRegex, MatchParalysisEffect,
                additional: additional),
            CalcAffixStatRow.WarcryCooldownRecoverySpeed => CalcOtherPercentRow(
                row, "战吼技能冷却回复速度", segments, WarcryCooldownRecoverySpeedRegex,
                HasWarcryCooldownRecoverySpeedText, null, MatchWarcryOtherStat),
            CalcAffixStatRow.WarcryEffect => CalcOtherPercentRow(
                row, "战吼技能的效果", segments, WarcryEffectRegex,
                HasWarcryEffectText, null, MatchWarcryOtherStat),
            CalcAffixStatRow.WarcryMinEnemyCount => CalcWarcryMinEnemyCountRow(segments),

            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "未知词缀关联行。"),
        };
    }

    // ==================== 各口径实现 ====================

    private static StatAffixResult CalcCoreOutput(SegmentItem[] segments, IReadOnlyList<StatAffixContribution>? additional)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment)) continue;
            foreach (Match m in GeneralDamagePercentRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        AccumulateKinds(contributions, out _, out double incSum, out double extraFactor, out _);
        double mult = (1 + incSum / 100.0) * extraFactor;
        if (double.IsNaN(mult) || mult < 0) mult = 0;
        string multText = mult.ToString("0.00", CultureInfo.InvariantCulture);

        return new StatAffixResult(
            CalcAffixStatRow.CoreOutput, "输出", multText + " 倍", mult, incSum, 0, extraFactor,
            "基础伤害倍率", "1", "无增伤词缀时基础伤害倍率为 1",
            "普通增伤合计", "通用「伤害」非额外词缀相加", Signed(incSum) + "%",
            "额外伤害乘区", "额外「伤害」词缀各自相乘", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "综合输出倍率", "增伤乘区 × 额外乘区",
            "公式：综合输出倍率 =（1 + 通用伤害提高% ÷ 100）× Π（1 + 额外通用伤害% ÷ 100）。统计标签为「伤害」的普通与额外词缀；特定伤害类型、攻速/暴击等专项收益见「输出」分类各行。",
            "当前词缀列表中暂无通用「伤害」或「额外 …伤害」词缀（如「+18% 伤害」「额外 +30% 伤害」）。",
            contributions);
    }

    private delegate bool SegmentMatcher(string segment, Match match, out double value, out bool isExtra);

    private static StatAffixResult CalcFlatPercentRow(
        CalcAffixStatRow row, string name, string flatUnit, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        double baseValue, string baseLabel, string baseFormula, string resultUnit, bool roundResult, string formulaHint,
        string? baseValueText = null, bool unifiedSummaryCards = false, string? resultLabelOverride = null,
        string? summaryBaseFormula = null, string? summaryPercentSubText = null,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                StatAffixContributionKind kind = isExtra
                    ? StatAffixContributionKind.Extra
                    : m.Groups["pct"].Value == "%" ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat;
                contributions.Add(CreateContribution(item, kind, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out int extraCount);
        double result = (baseValue + flat) * (1 + pct / 100.0) * extraFactor;
        if (double.IsNaN(result) || result < 0) result = 0;
        double shownResult = roundResult ? Math.Round(result + 1e-7, MidpointRounding.AwayFromZero) : result;
        string resultText = Num(shownResult) + resultUnit;

        if (unifiedSummaryCards)
        {
            // 四块统一为：基础值合计 / 百分比合计 / 额外合计 / 最终属性值（ResultValue 公式不变）
            double extraGain = (extraFactor - 1) * 100;
            return new StatAffixResult(
                row, name, resultText, result, flat, pct, extraFactor,
                "基础值合计", Num(baseValue + flat), summaryBaseFormula ?? $"基础 {Num(baseValue)} + 固定值合计 {Signed(flat)}",
                "百分比合计", summaryPercentSubText ?? "普通百分比提高相加（含防御值%）", Signed(pct) + "%",
                "额外合计", extraCount == 0 ? "无额外词缀时乘区为 ×1" : $"各额外词缀独立相乘的净增益（共 {extraCount} 条，乘区 ×{extraFactor.ToString("0.###", CultureInfo.InvariantCulture)}）",
                Signed(extraGain) + "%",
                resultLabelOverride ?? ("最终" + name), roundResult ? "四舍五入取整" : "按词缀加成折算",
                formulaHint,
                $"当前词缀列表中暂无影响{name}的词缀。",
                contributions);
        }

        return new StatAffixResult(
            row, name, resultText, result, flat, pct, extraFactor,
            baseLabel, baseValueText ?? Num(baseValue), baseFormula,
            "基础值合计", "固定值词缀相加（含复合词缀对应部分）", Signed(flat) + flatUnit,
            "百分比合计", extraCount > 0 ? "普通提高相加（额外词缀另按乘区折算）" : "所有百分比提高相加",
            Signed(pct) + "%",
            resultLabelOverride ?? name, roundResult ? "四舍五入取整" : "按词缀加成折算",
            formulaHint,
            $"当前词缀列表中暂无影响{name}的词缀。",
            contributions);
    }

    private sealed class DefenseLocalAccumulator
    {
        public double Flat;
        public double Percent;
        public double ExtraFactor = 1.0;
    }

    /// <summary>
    /// 护甲 / 闪避行：全局词缀按 (基础 + 固定) × (1 + 普通%) × 额外乘区；「该装备 +N 护甲值 / 闪避值」「该装备 +N% …」
    /// 按装备分组局部结算（该装备自身基础值 ×（1 + 该装备局部普通% + 从部位获得局部普通%）× 局部额外乘区），不进全局百分比 / 全局额外乘区（T-10 / A2 / A3）。
    /// </summary>
    private static StatAffixResult CalcDefenseRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        DefenseChannel channel, IReadOnlyList<ScopedDefenseBonus>? scoped,
        string formulaHint, IReadOnlyList<StatAffixContribution>? additional = null, double finalDexterity = 0)
    {
        var contributions = new List<StatAffixContribution>();
        var local = new Dictionary<BuildAffixGroup, DefenseLocalAccumulator>(ReferenceEqualityComparer.Instance);
        double globalFlat = 0;
        double globalPercent = 0;
        double globalExtraFactor = 1.0;
        int globalExtraCount = 0;
        Regex regex = MatcherRegexFor(row);

        // 「每 N 点敏捷，+X% 闪避」：按最终敏捷折算全局闪避百分比。
        if (channel == DefenseChannel.Evasion && finalDexterity > 0)
        {
            foreach (SegmentItem item in segments)
            {
                if (!item.Segment.Contains("点敏捷", StringComparison.Ordinal)) continue;
                foreach (Match dm in DexEvasionConversionRegex.Matches(item.Segment))
                {
                    if (!double.TryParse(dm.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                        || !double.TryParse(dm.Groups["gain"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double gain)
                        || step <= 0 || gain <= 0) continue;
                    double addPct = Math.Floor(finalDexterity / step) * gain * item.Mult * item.StackScale;
                    if (addPct <= 0) continue;
                    globalPercent += addPct;
                    contributions.Add(new StatAffixContribution(
                        item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel,
                        item.Line.TierBadge, item.Line.Name, item.Line.Text,
                        StatAffixContributionKind.Percent, addPct, 1, CustomLabel: "每点敏捷闪避"));
                }
            }
        }

        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment))
            {
                continue;
            }

            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                bool isPercent = m.Groups["pct"].Value == "%";
                bool isLocal = item.Group.SourceTab == "装备"
                    && m.Groups["label"].Value.StartsWith("该装备", StringComparison.Ordinal);
                if (isLocal)
                {
                    if (!local.TryGetValue(item.Group, out DefenseLocalAccumulator? acc))
                    {
                        acc = new DefenseLocalAccumulator();
                        local[item.Group] = acc;
                    }

                    if (isPercent)
                    {
                        if (isExtra)
                        {
                            acc.ExtraFactor *= Math.Max(0.0, 1.0 + value * item.Mult * item.StackScale / 100.0);
                        }
                        else
                        {
                            acc.Percent += value * item.Mult * item.StackScale;
                        }
                    }
                    else
                    {
                        acc.Flat += value * item.Mult * item.StackScale;
                    }

                    contributions.Add(CreateContribution(
                            item,
                            !isPercent ? StatAffixContributionKind.Flat
                                : isExtra ? StatAffixContributionKind.Extra
                                : StatAffixContributionKind.Percent,
                            value)
                        with { CustomLabel = !isPercent ? "装备基础值" : isExtra ? "该装备额外%" : "该装备%" });
                    continue;
                }

                StatAffixContributionKind kind = isExtra
                    ? StatAffixContributionKind.Extra
                    : isPercent ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat;
                StatAffixContribution contribution = CreateContribution(item, kind, value);
                contributions.Add(contribution);
                AccumulateGlobal(contribution, ref globalFlat, ref globalPercent, ref globalExtraFactor, ref globalExtraCount);
            }
        }

        if (scoped is not null)
        {
            foreach (ScopedDefenseBonus bonus in scoped)
            {
                if (bonus.Channel != channel)
                {
                    continue;
                }

                if (!local.TryGetValue(bonus.TargetGroup, out DefenseLocalAccumulator? acc))
                {
                    acc = new DefenseLocalAccumulator();
                    local[bonus.TargetGroup] = acc;
                }

                if (bonus.IsExtra)
                {
                    acc.ExtraFactor *= Math.Max(0.0, 1.0 + bonus.TotalValue / 100.0);
                }
                else
                {
                    acc.Percent += bonus.TotalValue;
                }

                contributions.Add(new StatAffixContribution(
                    bonus.SourceGroup.SourceTab,
                    bonus.SourceGroup.ItemTitle,
                    bonus.SourceGroup.SourceBadge,
                    bonus.SourceLine.SlotLabel,
                    bonus.SourceLine.TierBadge,
                    bonus.SourceLine.Name,
                    bonus.SourceLine.Text,
                    bonus.IsExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent,
                    bonus.Value,
                    bonus.Multiplier,
                    bonus.CustomLabel));
            }
        }

        if (additional is { Count: > 0 })
        {
            foreach (StatAffixContribution c in additional)
            {
                contributions.Add(c);
                AccumulateGlobal(c, ref globalFlat, ref globalPercent, ref globalExtraFactor, ref globalExtraCount);
            }
        }

        double equipmentLocalTotal = 0;
        foreach (DefenseLocalAccumulator acc in local.Values)
        {
            double effective = acc.Flat * Math.Max(0.0, 1.0 + acc.Percent / 100.0) * acc.ExtraFactor;
            if (!double.IsNaN(effective) && !double.IsInfinity(effective) && effective > 0)
            {
                equipmentLocalTotal += effective;
            }
        }

        double baseTotal = globalFlat + equipmentLocalTotal;
        double result = baseTotal * (1.0 + globalPercent / 100.0) * globalExtraFactor;
        if (double.IsNaN(result) || result < 0)
        {
            result = 0;
        }

        double shown = Math.Round(result + 1e-7, MidpointRounding.AwayFromZero);
        string resultText = Num(shown);
        double extraGain = (globalExtraFactor - 1.0) * 100.0;

        // 法术闪避惩罚豁免：对法术伤害，闪避值不再默认额外降低（闪避率 / 法术闪避计算先生效于旧 SurvivalCalculator；此处同步计入计算页闪避行明细）。
        if (channel == DefenseChannel.Evasion
            && segments.Any(s => s.Segment.Contains("闪避值不再默认额外降低", StringComparison.Ordinal)))
        {
            formulaHint += " 已拥有「对法术伤害，闪避值不再默认额外降低」：对法术伤害的闪避值不再默认额外降低 40% 惩罚。";
        }

        return new StatAffixResult(
            row, name, resultText, result, baseTotal, globalPercent, globalExtraFactor,
            "基础值合计", Num(baseTotal), "基础 0 + 全局固定值合计 + 各装备自身防御（局部结算）",
            "百分比合计", "全局普通百分比提高相加（不含「该装备」与「从<部位>获得」局部百分比）", Signed(globalPercent) + "%",
            "额外合计",
            globalExtraCount == 0
                ? "无额外词缀时乘区为 ×1"
                : $"各额外词缀独立相乘的净增益（共 {globalExtraCount} 条，乘区 ×{globalExtraFactor.ToString("0.###", CultureInfo.InvariantCulture)}）",
            Signed(extraGain) + "%",
            "最终" + name + "值", "四舍五入取整",
            formulaHint,
            $"当前词缀列表中暂无影响{name}的词缀。",
            contributions);
    }

    private static void AccumulateGlobal(
        StatAffixContribution contribution, ref double flat, ref double percent, ref double extraFactor, ref int extraCount)
    {
        double total = contribution.TotalValue;
        switch (contribution.Kind)
        {
            case StatAffixContributionKind.Flat:
                flat += total;
                break;
            case StatAffixContributionKind.Percent:
                percent += total;
                break;
            case StatAffixContributionKind.Extra:
                extraFactor *= Math.Max(0.0, 1.0 + total / 100.0);
                extraCount++;
                break;
        }
    }

    private static StatAffixResult CalcReductionRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, Func<string, Match, double?> matcher, Func<string, bool> prefilter,
        string scopeDescription, string formulaHint, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (matcher(item.Segment, m) is not { } value || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Reduction, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        double rawSum = 0;
        double remainFactor = 1.0;
        foreach (StatAffixContribution c in contributions)
        {
            rawSum += c.TotalValue;
            remainFactor *= Math.Max(0.0, 1.0 - c.TotalValue / 100.0);
        }

        double rate = (1.0 - remainFactor) * 100.0;
        rate = Math.Clamp(rate, 0, 100);
        string rateText = Num(rate) + "%";

        return new StatAffixResult(
            row, name, rateText, rate, rawSum, rate, 1 - remainFactor,
            "基础" + name, "0%", "无词缀时基础减伤为 0%",
            "原始加总", scopeDescription + "百分点之和（未乘算）", Signed(rawSum) + "%",
            "乘区折算减伤", "各减伤词缀独立相乘后的有效减伤", rateText,
            "有效" + name, rate == 0 ? "暂无减伤词缀" : "受减伤乘区限制，小于 100%",
            formulaHint,
            $"当前词缀列表中暂无减少{name}相关承受伤害的词缀（如「额外 -15% 受到的伤害」形式的负值词缀）。",
            contributions);
    }

    private static StatAffixResult CalcDamageBonusRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        string? includeBaseKeyword, string formulaHint, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        double baseMeanSum = 0;
        Regex regex = MatcherRegexFor(row);

        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (m.Groups["baseLo"].Success)
                {
                    if (includeBaseKeyword is null || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                    {
                        continue;
                    }

                    double lo = ParseDouble(m.Groups["baseLo"].Value);
                    double hi = ParseDouble(m.Groups["baseHi"].Value);
                    double mean = (lo + hi) / 2.0;
                    baseMeanSum += mean * item.Mult * item.StackScale;
                    contributions.Add(CreateContribution(item, StatAffixContributionKind.BaseDamage, mean));
                    continue;
                }

                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional);
        }

        AccumulateKinds(contributions, out _, out double incSum, out double extraFactor, out int extraCount);
        double extraGain = (extraFactor - 1) * 100;
        double totalBonus = ((1 + incSum / 100.0) * extraFactor - 1) * 100;
        if (double.IsNaN(totalBonus)) totalBonus = 0;
        string totalText = Signed(totalBonus) + "%";

        return new StatAffixResult(
            row, name, totalText, totalBonus, incSum, totalBonus, extraFactor,
            includeBaseKeyword is null ? "基础伤害增益" : "基础点伤均值合计",
            includeBaseKeyword is null ? "0%" : Num(baseMeanSum),
            includeBaseKeyword is null ? "无词缀时基础增伤为 0%" : $"已关联基础{includeBaseKeyword}点伤词缀均值之和（不并入增伤%）",
            includeBaseKeyword is null ? "普通增伤合计" : "普通增伤合计",
            "「" + name + "」普通百分比词缀加总", Signed(incSum) + "%",
            "额外乘区增益", "额外词缀独立相乘后的增益（共 " + extraCount + " 条）", Signed(extraGain) + "%",
            "综合" + name + "增益", "增伤乘区与额外乘区合并",
            formulaHint,
            $"当前词缀列表中暂无匹配{name}的增伤或基础点伤词缀。",
            contributions);
    }

    private static StatAffixResult CalcAttributeRow(CalcAffixStatRow row, string attrName, double baseValue, SegmentItem[] segments)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            string seg = item.Segment;
            bool hasAttrText = attrName switch
            {
                "力量" => seg.Contains("力量", StringComparison.Ordinal),
                "智慧" => seg.Contains("智慧", StringComparison.Ordinal),
                _ => seg.Contains("敏捷", StringComparison.Ordinal),
            };
            if (!hasAttrText && !seg.Contains("全属性", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in AttributePattern.Matches(seg))
            {
                string label = m.Groups["label"].Value;
                bool isAllAttribute = label.Contains("全属性", StringComparison.Ordinal);
                string[] parts = label.Split(new[] { '与', '和', '、', ',', '，' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (!isAllAttribute && !parts.Contains(attrName, StringComparer.Ordinal))
                {
                    continue;
                }

                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isPct = m.Groups["pct"].Value == "%";
                StatAffixContributionKind kind = !isPct
                    ? StatAffixContributionKind.Flat
                    : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                contributions.Add(CreateContribution(item, kind, value));
            }
        }

        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out _);
        double result = (baseValue + flat) * (1 + pct / 100.0) * extraFactor;
        if (double.IsNaN(result) || result < 0) result = 0;
        long rounded = (long)Math.Round(result + 1e-7, MidpointRounding.AwayFromZero);

        return new StatAffixResult(
            row, attrName, rounded.ToString(CultureInfo.InvariantCulture), result, flat, pct, extraFactor,
            "基础" + attrName, Num(baseValue), "角色基础属性字段（BuildState 输入值；追忆词条已由词缀列表计入，不重复叠加）",
            "固定值合计", "固定属性点词缀相加（含力量与智慧等复合词缀）", Signed(flat),
            "百分比合计", "属性百分比提高词缀相加", Signed(pct) + "%",
            "最终" + attrName, "四舍五入取整",
            $"公式：最终{attrName} =（基础{attrName} + 固定值合计）×（1 + 百分比合计 ÷ 100）× Π（1 + 额外% ÷ 100）。计入「+8 力量」「+16% 力量」及「+85 点力量与智慧」等复合词缀；不计入「每 24 点敏捷」等换算条件分母。",
            $"当前词缀列表中暂无影响{attrName}的词缀（如「+16 力量」「+8% {attrName}」）。",
            contributions);
    }

    private static StatAffixResult CalcAdditivePercentRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter,
        bool includeExtra, string resultName, string formulaHint,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || value == 0 || isExtra != includeExtra)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        double pct = contributions.Sum(c => c.TotalValue);
        string text = Signed(pct) + "%";
        return new StatAffixResult(
            row, name, text, pct, 0, pct, 1,
            "基础加成", "0%", "无词缀时基础加成为 0%",
            "词缀条数", "匹配的已选词缀条数（含天赋按点数放大前条数）", contributions.Count + " 条",
            "百分比合计", "所有匹配词缀百分点相加", text,
            resultName, "普通百分比直接相加",
            formulaHint,
            $"当前词缀列表中暂无匹配{name}的词缀。",
            contributions);
    }

    private static StatAffixResult CalcExtraOnlyRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, SegmentMatcher matcher, Func<string, bool> prefilter, string formulaHint,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        Regex regex = MatcherRegexFor(row);
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!matcher(item.Segment, m, out double value, out bool isExtra) || !isExtra || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Extra, value));
            }
        }

        double factor = ProductFactor(contributions);
        double bonus = (factor - 1) * 100;
        if (double.IsNaN(bonus)) bonus = 0;
        string text = Signed(bonus) + "%";
        return new StatAffixResult(
            row, name, text, bonus, 0, bonus, factor,
            "基础乘区", "×1", "无额外词缀时乘区为 1",
            "词缀条数", "匹配到的「额外」词缀条数", contributions.Count + " 条",
            "乘区总增益", "各额外词缀独立相乘后的净增益", text,
            "合计" + name, "相乘折算而非简单相加",
            formulaHint,
            $"当前词缀列表中暂无带「额外」的对应词缀（如「额外 +30% …」）。",
            contributions);
    }

    private static List<StatAffixContribution> CollectDoubleDamageChance(SegmentItem[] segments, out double rawSum)
    {
        var contributions = new List<StatAffixContribution>();
        rawSum = 0;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("双倍伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in DoubleChancePattern.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value <= 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵", "智械"))
                {
                    continue;
                }

                // 排除「每 N 点力量…上限 N%」等带转化率上限的分句及四倍伤害溢出换算分句
                if (item.Segment.Contains("上限", StringComparison.Ordinal) || item.Segment.Contains("四倍", StringComparison.Ordinal))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Percent, value));
                rawSum += value * item.StackScale * item.Mult;
            }
        }

        return contributions;
    }

    private static StatAffixResult CalcDoubleDamageChance(List<StatAffixContribution> contributions, double rawSum, bool quadConversion = false)
    {
        double chance = Math.Clamp(rawSum, 0, 100);
        double factor = 1 + chance / 100.0;
        string text = FormatCappedProbability(rawSum, 100);
        double overflow = quadConversion && rawSum > 100 ? rawSum - 100 : 0;
        string capSubText = overflow > 0
            ? $"双倍几率最大值 100%，超出部分不计为双倍；溢出 {Num(overflow)}% 按「每 1% 溢出有 1% 几率转为四倍伤害」折算，相对双倍上限额外乘区 ×(1 + {Num(overflow)} / 100)"
            : "双倍几率最大值 100%，超出不计";

        return new StatAffixResult(
            CalcAffixStatRow.DoubleDamageChance, "双倍几率", text, chance, 0, rawSum, factor,
            "基础几率", "0%", "基础双倍伤害几率为 0%",
            "词缀合计", "双倍几率词缀百分点相加（未封顶）", Signed(rawSum) + "%",
            "当前上限", capSubText, "100%",
            "最终双倍几率", $"独立伤害乘区 ×{Num(factor)}（1 + 双倍几率 ÷ 100）",
            "公式：双倍几率 = min(100%, 所有双倍几率词缀百分点之和)（如「+30% 几率造成双倍伤害」「+8% 双倍伤害几率」「神赐每消耗一层聚能祝福 +N% 双倍伤害几率」，区间取上限并乘天赋投入点数，排除召唤物/魔灵/智械与四倍换算）。伤害独立乘区 = 1 + 双倍几率 ÷ 100（最高 ×2）；该乘区同时计入「额外伤害加成」（双倍几率折算增益最大 +100%）。持有「告别预言：每 1% 溢出的双倍伤害几率，有 1% 几率转而造成四倍伤害」时，溢出 o% 使期望额外乘区变为 (1 + o/100)（总计 ×2 ×(1 + o/100)）。",
            "当前词缀列表中暂无双倍伤害几率词缀（如「+30% 几率造成双倍伤害」「+8% 双倍伤害几率」）。",
            contributions);
    }

    private static StatAffixResult CalcExtraDamageBonusRow(
        SegmentItem[] segments, List<StatAffixContribution> doubleChanceContribs, double doubleRawSum,
        IReadOnlyList<StatAffixContribution>? additional = null,
        IReadOnlyList<StatAffixContribution>? tangleDeepenSources = null,
        StatAffixContribution? tangleHarmonyContribution = null,
        IReadOnlyList<StatAffixContribution>? taggedDeepenSources = null,
        StatusConfig? statuses = null,
        bool hasCurseSource = false)
    {
        var contributions = new List<StatAffixContribution>();
        Regex regex = ExtraDamageBonusRegex;
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment) || SpellBurstCalculator.IsExcludedFromGenericExtraDamage(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!MatchExtraDamageBonus(item.Segment, m, out double value, out bool isExtra) || !isExtra || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Extra, value));
            }
        }

        contributions.AddRange(CollectConditionalExtraDamage(segments, statuses, hasCurseSource));

        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        int extraCount = contributions.Count;
        double extraFactor = ProductFactor(contributions);
        double doubleChance = Math.Clamp(doubleRawSum, 0, 100);
        double doubleFactor = 1 + doubleChance / 100.0;
        if (doubleChance > 0)
        {
            contributions.Add(new StatAffixContribution(
                SourceTab: "汇总", SourceBadge: "独立乘区", ItemTitle: "双倍几率",
                SlotLabel: "双倍几率", TierBadge: doubleRawSum > 100 ? $"合计 {Num(doubleRawSum)}%（已封顶）" : $"合计 {Num(doubleRawSum)}%",
                AffixName: "双倍几率",
                Text: $"双倍几率独立乘区 ×{doubleFactor.ToString("0.##", CultureInfo.InvariantCulture)}（折算增益最多 +100%）",
                Kind: StatAffixContributionKind.Extra, Value: doubleChance, Multiplier: 1, CustomLabel: "双倍几率"));
        }

        // 纠缠伤害加深：同类加深百分点相加后作为一个独立乘区（仅对纠缠技能生效）。
        // 来源行以 Kind=Percent + CustomLabel=「纠缠伤害加深」加入展示明细，使明细合并分组按合计（+N%）展示并可展开各来源；
        // 乘区总增益单独乘 deepenFactor 一次，避免把各来源逐条相乘。
        int deepenSourceCount = tangleDeepenSources?.Count ?? 0;
        double deepenSum = tangleDeepenSources is { Count: > 0 } ? tangleDeepenSources.Sum(c => c.TotalValue) : 0.0;
        double deepenFactor = deepenSourceCount > 0 ? Math.Max(0.0, 1.0 + deepenSum / 100.0) : 1.0;
        if (tangleDeepenSources is { Count: > 0 }) contributions.AddRange(tangleDeepenSources);

        // 关注 / 连携 / 地面伤害加深：同名加深百分点相加后各为一个独立乘区（仅对应标签技能生效）。
        double taggedDeepenFactor = 1.0;
        if (taggedDeepenSources is { Count: > 0 })
        {
            contributions.AddRange(taggedDeepenSources);
            foreach (IGrouping<string, StatAffixContribution> grp in taggedDeepenSources
                         .GroupBy(c => c.CustomLabel ?? "伤害加深"))
            {
                taggedDeepenFactor *= Math.Max(0.0, 1.0 + grp.Sum(c => c.TotalValue) / 100.0);
            }
        }

        // 纠缠同调：拥有「纠缠同调」时按（上限 − 可附身）× 40% 提供独立额外伤害乘区
        double harmonyPercent = tangleHarmonyContribution is { TotalValue: > 0 } ? tangleHarmonyContribution.TotalValue : 0.0;
        double harmonyFactor = harmonyPercent > 0 ? Math.Max(0.0, 1.0 + harmonyPercent / 100.0) : 1.0;
        if (tangleHarmonyContribution is not null) contributions.Add(tangleHarmonyContribution);

        double totalFactor = extraFactor * doubleFactor * deepenFactor * taggedDeepenFactor * harmonyFactor;
        double bonus = (totalFactor - 1) * 100;
        if (double.IsNaN(bonus)) bonus = 0;
        string text = Signed(bonus) + "%";
        string factorSubText = $"额外词缀乘区 ×{Num(extraFactor)} × 双倍几率乘区 ×{Num(doubleFactor)}"
            + (deepenSourceCount > 0 ? $" × 纠缠伤害加深乘区 ×{Num(deepenFactor)}" : string.Empty)
            + (taggedDeepenFactor != 1.0 ? $" × 标签伤害加深乘区 ×{Num(taggedDeepenFactor)}" : string.Empty)
            + (harmonyPercent > 0 ? $" × 纠缠同调乘区 ×{Num(harmonyFactor)}" : string.Empty);

        return new StatAffixResult(
            CalcAffixStatRow.ExtraDamageBonus, "额外伤害加成", text, bonus, 0, bonus, totalFactor,
            "基础乘区", "×1", "无额外词缀与双倍几率时乘区为 ×1",
            "额外词缀条数", "匹配到的「额外」伤害词缀条数（不含下方双倍几率汇总项" + (deepenSourceCount > 0 ? $"与 {deepenSourceCount} 条纠缠伤害加深来源" : string.Empty) + "）", extraCount + " 条",
            "乘区总增益", factorSubText, text,
            "合计额外伤害加成",
            (deepenSourceCount > 0 ? "额外词缀、双倍几率与纠缠伤害加深" : "额外词缀与双倍几率")
                + (harmonyPercent > 0 ? "、纠缠同调" : string.Empty) + "乘区独立相乘折算",
            "公式：总额外伤害加成 = [Π（1 + 各额外词缀% ÷ 100） ×（1 + 有效双倍几率% ÷ 100）"
                + (deepenSourceCount > 0 ? " ×（1 + 纠缠伤害加深合计% ÷ 100）" : string.Empty)
                + (harmonyPercent > 0 ? " ×（1 + 纠缠同调额外% ÷ 100）" : string.Empty)
                + " − 1] × 100%。统计带「额外」的伤害词缀（含激发/光环技能与普通词缀中的通用/类型「额外 …伤害」，不含暴击伤害、双倍几率词缀本身与召唤物/魔灵词缀）以及「双倍几率」独立乘区（双倍几率百分点相加并封顶 100%，故双倍几率带来的折算增益最大为 +100%）；「纠缠同调」按（纠缠数量上限 − 可附身纠缠数量）× 40% 提供额外伤害乘区。",
            "当前词缀列表中暂无带「额外」的伤害词缀或双倍几率词缀。",
            contributions);
    }

    // ==================== 其他：通用百分比行与投射物数量 ====================

    /// <summary>
    /// 通用「其他」百分比行：基础 100% + 普通提高% 相加 × 额外乘区 Π(1+额外%/100)，数据中声明上限时封顶；
    /// 行值 = 实际效果 − 100%（只展示超出基础值的净增益，如 +50% 与额外 +50% → 实际 225%、行值 125%）。
    /// </summary>
    private delegate bool OtherStatMatcher(string segment, Match m, out double value, out bool isExtra);

    private static StatAffixResult CalcOtherPercentRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, Regex regex, Func<string, bool> prefilter, Regex? capRegex,
        OtherStatMatcher? matcher = null, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        OtherStatMatcher effectiveMatcher = matcher ?? MatchGenericOtherStat;
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!prefilter(item.Segment)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (!effectiveMatcher(item.Segment, m, out double value, out bool isExtra) || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(
                    item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional);
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out int extraCount);
        double actual = Math.Max(0, (100 + pct) * extraFactor);

        double? cap = capRegex is null ? null : FindOtherCap(segments, capRegex);
        bool capped = cap is { } limit && actual > limit;
        if (capped) actual = cap!.Value;
        double net = actual - 100;

        string capNote = capped ? $" 已按数据中「{name}上限为 {Num(cap!.Value)}%」封顶。" : string.Empty;
        string formulaHint =
            $"公式：实际{name} = (100% + 通用「{name}」普通提高% 合计) × Π（1 + 额外「{name}」% ÷ 100），" +
            $"行值 = 实际{name} − 基础 100%（仅显示超出基础值的净增益）。" +
            $"仅统计通用「{name}」词缀，专属光环 / 特定技能 / 召唤物归属与条件、几率文本不计入；区间取上限并乘天赋点数。{capNote}";

        return new StatAffixResult(
            row, name, Num(net) + "%", net, pct, net, extraFactor,
            "基础效果", "100%", $"基础{name}视为 100%（行值已扣除该基础值）",
            "普通提高合计", $"通用「{name}」非额外百分点相加（共 {contributions.Count - extraCount} 条）", Signed(pct) + "%",
            "额外乘区", $"额外「{name}」词缀独立相乘（共 {extraCount} 条）", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            $"实际{name}",
            $"行值 = 实际{name} − 100%" + (capped ? $"（已按上限 {Num(cap!.Value)}% 封顶）" : string.Empty),
            formulaHint,
            $"当前词缀列表中暂无通用「{name}」词缀（基础 100%，行值显示 0%）。",
            contributions);
    }

    private static double? FindOtherCap(SegmentItem[] segments, Regex capRegex)
    {
        double? best = null;
        foreach (SegmentItem item in segments)
        {
            foreach (Match m in capRegex.Matches(item.Segment))
            {
                if (double.TryParse(m.Groups["cap"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double cap)
                    && (best is null || cap < best.Value))
                {
                    best = cap;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// 投射物数量：基础投射物数量 = 技能描述的基础发射数量 + 技能自身无条件「该技能 +N 投射物数量」；
    /// 再累加通用「+N 投射物数量」词缀与当前主技能辅助「被辅助技能 +N 投射物数量」，
    /// 按数据中的「上限为 N / 固定为 N / 不受投射物数量加成影响」封顶；
    /// 行值显示**实际投射物总数**（含技能基础、技能自身与辅助技能本身提供的数量及词缀增量），同时写入 <see cref="StatAffixResult.ActualValue"/>。
    /// </summary>
    private static StatAffixResult CalcProjectileCountRow(
        SegmentItem[] segments, Skill? selectedSkill, int selectedSkillLevel,
        IReadOnlyList<StatAffixContribution>? additional = null,
        double supportProjectileCountBonus = 0,
        IReadOnlyList<StatAffixContribution>? supportProjectileContributions = null,
        SupportDamageResult? supportDamage = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!HasProjectileCountText(item.Segment)) continue;
            foreach (Match m in ProjectileCountRegex.Matches(item.Segment))
            {
                if (!MatchGenericProjectileCount(item.Segment, m, out double value, out _) || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Flat, value));
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional.Where(c => c.Kind == StatAffixContributionKind.Flat));
        }

        if (supportProjectileContributions is { Count: > 0 })
        {
            contributions.AddRange(supportProjectileContributions);
        }

        double baseCount = 1;
        string baseSource = "未选择技能时按基础发射 1 个投射物计";
        double? cap = null;
        string? capSource = null;
        if (selectedSkill is not null)
        {
            baseSource = $"「{selectedSkill.Name}」Lv.{selectedSkillLevel} 描述中未解析到基础投射物数量，按 1 计";
            string skillText = selectedSkill.TextAt(selectedSkillLevel);
            foreach (string line in skillText.Split('\n'))
            {
                Match baseMatch = SkillBaseProjectilePattern.Match(line);
                if (baseMatch.Success)
                {
                    baseCount = ParseChineseOrDigit(baseMatch.Groups["n"].Value);
                    baseSource = $"「{selectedSkill.Name}」Lv.{selectedSkillLevel} · {line.Trim()}";
                    break;
                }
            }

            // 技能自身无条件「该技能 +N 投射物数量」计入基础投射物数量（条件 / 每点 / 受击 / 上限等文本不计入）
            var intrinsicLines = new List<string>();
            double intrinsic = 0;
            foreach (string line in skillText.Split('\n'))
            {
                Match intrinsicMatch = SkillIntrinsicProjectilePattern.Match(line);
                if (intrinsicMatch.Success
                    && double.TryParse(intrinsicMatch.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double intrinsicValue))
                {
                    intrinsic += intrinsicValue;
                    intrinsicLines.Add(line.Trim());
                }
            }

            if (intrinsic > 0)
            {
                baseCount += intrinsic;
                baseSource += " + " + string.Join(" + ", intrinsicLines);
            }

            foreach (string line in skillText.Split('\n'))
            {
                Match fixedMatch = SkillFixedProjectilePattern.Match(line);
                if (fixedMatch.Success && double.TryParse(fixedMatch.Groups["n"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double fixedCount))
                {
                    cap = fixedCount;
                    capSource = $"「{selectedSkill.Name}」· {line.Trim()}";
                    break;
                }
            }

            // 「该技能发射的投射物不受投射物数量加成影响」「投射物数量不会增加」：通用「+N 投射物数量」不生效，按技能基础数量封顶
            if (cap is null && SkillNoProjectileBonusPattern.IsMatch(skillText))
            {
                cap = baseCount;
                capSource = $"「{selectedSkill.Name}」· 投射物数量不受加成影响";
            }
        }

        foreach (SegmentItem item in segments)
        {
            foreach (Match m in ProjectileCapPattern.Matches(item.Segment))
            {
                if (!double.TryParse(m.Groups["cap"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double declaredCap))
                {
                    continue;
                }

                if (cap is null || declaredCap < cap.Value)
                {
                    cap = declaredCap;
                    capSource = $"{item.Group.ItemTitle} · {item.Line.Text.Replace("\n", " / ")}";
                }
            }
        }

        // 崇高辅助「被辅助技能发射的投射物数量固定为 N」（炽炎穿弹：双响 / 爆裂燧星：引爆）：按固定值封顶投射物数量
        if (supportDamage?.NobleMechanics is { Count: > 0 } nobleMechanics)
        {
            foreach (NobleMechanicEffect mech in nobleMechanics)
            {
                if (!string.Equals(mech.Kind, "投射物数量固定", StringComparison.Ordinal)) continue;
                if (cap is null || mech.Value < cap.Value)
                {
                    cap = mech.Value;
                    capSource = $"辅助「{mech.SupportName}」· {mech.Text}";
                }
            }
        }

        // 辅助「被辅助技能 +N 投射物数量」（如散射）作为额外固定加成并入 flat（若未通过明细传入则直接加数值），同样受技能/词缀上限封顶
        double flat = contributions.Sum(c => c.TotalValue);
        if (supportProjectileContributions is not { Count: > 0 } && Math.Abs(supportProjectileCountBonus) > 1e-9)
        {
            flat += supportProjectileCountBonus;
        }

        if (selectedSkill?.Id == HomingFrostBolt.Id)
        {
            double raw = flat;
            flat = HomingFrostBolt.Count(raw) - 1;
            baseCount = 1;
            baseSource = $"追迹冰矢：基础 1 支，每 +2 投射物数量多生成 1 支，最多多 2 支（原始加成 {Signed(raw)}）";
        }
        double actual = Math.Max(baseCount, baseCount + flat);
        bool capped = cap is { } limit && actual > limit;
        if (capped) actual = cap!.Value;
        // 行显示值 = 实际投射物总数（含技能基础、技能自身与辅助技能本身的投射物数量 + 通用词缀），不再扣减技能基础数量
        double display = actual;

        string formulaHint =
            "公式：实际投射物数量 = clamp(技能基础投射物数量 + 通用「+N 投射物数量」词缀合计 + 当前主技能辅助「被辅助技能 +N 投射物数量」合计, 基础数量, 上限)；" +
            "技能基础投射物数量 = 技能描述的基础发射数量 + 技能自身无条件「该技能 +N 投射物数量」。" +
            "行值直接显示实际投射物总数（含技能基础、技能自身与辅助技能本身提供的数量，不只显示词缀增量）。" +
            "通用词缀只统计通用「+N 投射物数量」（区间取上限并乘天赋点数），不计入「分裂数量」「穿透次数」「技能等级」与条件 / 几率 / 专属归属文本；" +
            "若词缀列表或所选技能中出现「投射物数量上限为 N」「投射物数量固定为 N」则按 N 封顶；" +
            "技能声明「不受投射物数量加成影响 / 投射物数量不会增加」时通用词缀与辅助数量不生效（按技能基础数量封顶）。" +
            (cap is not null && capSource is not null && capSource.Contains("投射物数量固定", StringComparison.Ordinal)
                ? $" 当前投射物数量由辅助固定为 {Num(cap.Value)}（{capSource}）。" : string.Empty);

        return new StatAffixResult(
            CalcAffixStatRow.ProjectileCount, "投射物数量", Num(display), display, flat, display, 1,
            "技能基础投射物数量", Num(baseCount), baseSource,
            "固定加成合计", "通用「+N 投射物数量」词缀 + 当前主技能辅助投射物数量相加", Signed(flat),
            "数量上限", cap is null ? "无上限声明" : $"来源：{capSource}", cap is null ? "无" : Num(cap.Value),
            "实际投射物数量",
            $"行值 = 技能基础 {Num(baseCount)} + 词缀与辅助增量 {Signed(flat)} = 实际 {Num(display)}" + (capped ? $"（已按上限 {Num(cap!.Value)} 封顶）" : string.Empty),
            formulaHint,
            "当前仅显示技能基础投射物数量（无通用词缀与辅助投射物数量增量）。",
            contributions,
            ActualValue: actual);
    }

    /// <summary>
    /// 冰结值：最终冰结值 = min(基础 10 + 通用「+N 冰结值上限」词缀合计, 冰结值上限)；
    /// 上限默认 120，词缀列表中持有「冰结值可以突破最大上限，最高 200 点」时取 200；行值直接显示最终冰结值。
    /// </summary>
    private static StatAffixResult CalcFrostbiteValueRow(SegmentItem[] segments, HeroTraitEffects? traitEffects = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!HasFrostbiteValueText(item.Segment)) continue;
            foreach (Match m in FrostbiteValueGainRegex.Matches(item.Segment))
            {
                if (!MatchFrostbiteValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Flat, value));
            }
        }

        double baseValue = GameConstants.BaseFrostbiteValue;
        double cap = GameConstants.DefaultFrostbiteValueCap;
        string capSource = $"默认最大上限 {Num(GameConstants.DefaultFrostbiteValueCap)}（未持有突破上限词缀）";
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("突破最大上限", StringComparison.Ordinal)) continue;
            Match bm = FrostbiteBreakthroughPattern.Match(item.Segment);
            if (bm.Success
                && double.TryParse(bm.Groups["cap"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double declared)
                && declared > cap)
            {
                cap = declared;
                capSource = $"{item.Group.ItemTitle} · {item.Line.Text.Replace("\n", " / ")}";
            }
        }

        double flat = contributions.Sum(c => c.TotalValue);
        // 冰焰·冰结之心：基础 / 雪上加霜 / 冰花盛放 / 追忆复苏「第一片畸雪飘落时」的冰结值上限加成与突破上限。
        if (traitEffects?.Gemma is { } gemma && Math.Abs(gemma.FrostbiteValueFlatBonus) > 1e-9)
        {
            flat += gemma.FrostbiteValueFlatBonus;
            contributions.Add(new StatAffixContribution(
                "角色", "英雄特性 · 冰焰·吉玛", "特性", "冰结值上限", "特性加成", "冰结值上限加成",
                $"冰焰特性冰结值上限合计 {Signed(gemma.FrostbiteValueFlatBonus)}",
                StatAffixContributionKind.Flat, gemma.FrostbiteValueFlatBonus, 1, "冰焰冰结值"));
        }
        if (traitEffects?.Gemma is { FrostbiteCapOverride: double capOverride })
        {
            cap = Math.Max(cap, capOverride);
            capSource = $"冰焰特性突破上限（最高 {Num(cap)} 点）";
        }

        double raw = baseValue + flat;
        double actual = Math.Clamp(raw, 0, cap);
        bool capped = raw > cap;
        bool frozen = actual >= GameConstants.FreezeThresholdFrostbiteValue;

        string formulaHint =
            $"公式：最终冰结值 = min(基础 {Num(baseValue)} + 通用「+N 冰结值上限」词缀合计, 冰结值上限)。" +
            $"被冰结的敌人基础拥有 {Num(baseValue)} 点冰结值，可通过养成冰结值上限增加，最大上限默认 {Num(GameConstants.DefaultFrostbiteValueCap)}；" +
            $"若词缀列表中存在「冰结值可以突破最大上限，最高 {Num(GameConstants.BreakthroughFrostbiteValueCap)} 点」则上限提高到 {Num(GameConstants.BreakthroughFrostbiteValueCap)}；" +
            $"冰结值达到 {Num(GameConstants.FreezeThresholdFrostbiteValue)} 点时敌人被冰封。" +
            "只统计通用「+N 冰结值上限」（区间取上限并乘天赋点数），不计入「每有…最多叠加」条件、召唤物归属与「每 +1 冰结值上限」换算文本；行值直接显示最终冰结值。";

        return new StatAffixResult(
            CalcAffixStatRow.FrostbiteValue, "冰结值", Num(actual), actual, flat, actual, 1,
            "基础冰结值", Num(baseValue), "被冰结的敌人基础拥有 10 点冰结值",
            "词缀合计", $"通用「+N 冰结值上限」词缀相加（共 {contributions.Count} 条）", Signed(flat),
            "冰结值上限", $"来源：{capSource}", Num(cap),
            "最终冰结值",
            $"行值直接显示最终冰结值 = min(基础 {Num(baseValue)} + 词缀合计 {Signed(flat)}, 上限 {Num(cap)})"
            + (capped ? "（已封顶）" : string.Empty)
            + (frozen && actual == GameConstants.FreezeThresholdFrostbiteValue ? "；已达到 100 点，敌人被冰封" : frozen ? $"；已超过 {Num(GameConstants.FreezeThresholdFrostbiteValue)} 点，敌人被冰封" : string.Empty),
            formulaHint,
            $"当前词缀列表中暂无通用「+N 冰结值上限」词缀（最终冰结值按基础 {Num(baseValue)} 点计）。",
            contributions);
    }

    private static double ParseChineseOrDigit(string text)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double digit))
        {
            return digit;
        }

        return text switch
        {
            "一" => 1, "二" => 2, "两" => 2, "三" => 3, "四" => 4, "五" => 5,
            "六" => 6, "七" => 7, "八" => 8, "九" => 9, "十" => 10,
            _ => 1,
        };
    }

    internal static bool MatchGenericOtherStat(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(segment, m, out value))
        {
            value = 0;
            return false;
        }

        if (IsExcludedClause(segment, m, "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人",
                "不受", "每", "几率", "上限", "固定为", "该技能", "被辅助技能", "黑暗之门", "转化", "转移"))
        {
            value = 0;
            return false;
        }

        isExtra = IsExtraMatch(segment, m);
        return true;
    }

    /// <summary>
    /// 战吼技能冷却回复速度 / 战吼技能的效果：统计「+N% / 额外 +N% 战吼技能…」通用与非额外叠加；
    /// 排除召唤物 / 魔灵等归属与受到 / 免疫文本；「每释放一个不同的战吼…持续 N 秒」按词面计入（区间取上限、天赋按点数放大）。
    /// </summary>
    private static bool MatchWarcryOtherStat(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(segment, m, out value))
        {
            value = 0;
            return false;
        }

        if (IsExcludedClause(segment, m, "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "受到", "免疫"))
        {
            value = 0;
            return false;
        }

        isExtra = IsExtraMatch(segment, m);
        return true;
    }

    /// <summary>战吼至少影响的敌人数量：固定加值合计（不含 %），区间取上限、天赋按点数放大；条件句按词面计入。</summary>
    private static bool MatchWarcryMinEnemyCount(string segment, Match m, out double value)
    {
        value = 0;
        if (m.Groups["pct"].Value.Length != 0 || !TryGetSignedValue(segment, m, out value))
        {
            value = 0;
            return false;
        }

        if (IsExcludedClause(segment, m, "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "受到", "免疫"))
        {
            value = 0;
            return false;
        }

        return true;
    }

    private static bool MatchGenericProjectileCount(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["pct"].Value.Length != 0 || !TryGetSignedValue(segment, m, out value))
        {
            value = 0;
            return false;
        }

        if (IsExcludedClause(segment, m, "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人",
                "不受", "每", "几率", "上限", "固定为", "该技能", "被辅助技能", "分裂", "穿透", "等级", "最大", "转化"))
        {
            value = 0;
            return false;
        }

        return true;
    }

    /// <summary>
    /// 麻痹效果专用匹配：在通用其他匹配基础上排除条件 / 技能专属 / 范围内光环 / 受击等文本
    /// （如「如果最近消耗过灵动祝福，+50% 麻痹效果」「闪电伤害暴击时，额外 +X% 麻痹效果」「猫猫灵影施加麻痹时…」
    /// 「范围内…还获得：+15% 麻痹效果」「每有 +1% 移动速度，额外 0.4% 麻痹效果，最多 +80%」）。
    /// </summary>
    private static bool MatchParalysisEffect(string segment, Match m, out double value, out bool isExtra)
    {
        if (!MatchGenericOtherStat(segment, m, out value, out isExtra))
        {
            return false;
        }

        if (segment.Contains("受到", StringComparison.Ordinal)
            || segment.Contains("最近", StringComparison.Ordinal)
            || segment.Contains("暴击时", StringComparison.Ordinal)
            || segment.Contains("猫猫灵影", StringComparison.Ordinal)
            || segment.Contains("艾瑞卡", StringComparison.Ordinal)
            || segment.Contains("施加麻痹", StringComparison.Ordinal)
            || segment.Contains("范围内", StringComparison.Ordinal)
            || segment.Contains("移动速度", StringComparison.Ordinal)
            || segment.Contains("基础效果", StringComparison.Ordinal)
            || segment.Contains("最多", StringComparison.Ordinal))
        {
            value = 0;
            isExtra = false;
            return false;
        }

        return true;
    }

    /// <summary>冰结效果专用匹配：在通用其他匹配基础上排除友军 / 周围光环 / 英雄特性限定（畸雪）等归属与条件文本。</summary>
    private static bool MatchFrostbiteEffect(string segment, Match m, out double value, out bool isExtra)
    {
        if (!MatchGenericOtherStat(segment, m, out value, out isExtra))
        {
            return false;
        }

        string clause = ClauseAround(segment, m);
        if (clause.Contains("友军", StringComparison.Ordinal)
            || clause.Contains("周围", StringComparison.Ordinal)
            || clause.Contains("畸雪", StringComparison.Ordinal)
            || clause.Contains("第一片", StringComparison.Ordinal)
            || clause.Contains("冰封", StringComparison.Ordinal))
        {
            value = 0;
            isExtra = false;
            return false;
        }

        return true;
    }

    /// <summary>
    /// 冰结值专用匹配：只收通用固定值「+N 冰结值上限」（允许棱镜校准词缀这类无显式符号的数值），
    /// 排除「每有…最多叠加」条件、召唤物归属与「每 +1 冰结值上限」换算文本。
    /// </summary>
    private static bool MatchFrostbiteValue(string segment, Match m, out double value)
    {
        value = 0;
        if (m.Groups["pct"].Value.Length != 0)
        {
            return false;
        }

        if (segment.Contains("最多叠加", StringComparison.Ordinal) || segment.Contains("每有", StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryGetSignedValue(segment, m, out value))
        {
            string numText = m.Groups["num"].Success ? m.Groups["num"].Value
                : m.Groups["hi"].Success ? m.Groups["hi"].Value
                : string.Empty;
            if (!double.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                value = 0;
                return false;
            }
        }

        if (value == 0)
        {
            return false;
        }

        if (IsExcludedClause(segment, m, "召唤物", "魔灵", "智械", "幻影", "哨卫", "宠物", "敌人",
                "召唤者", "每", "几率", "固定为", "该技能", "被辅助技能", "转化", "转移"))
        {
            value = 0;
            return false;
        }

        return true;
    }

    private static StatAffixResult CalcCastsPerSecond(
        SegmentItem[] segments, Skill? selectedSkill, int selectedSkillLevel, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        double baseSpeed = 0;
        if (selectedSkill is not null && double.TryParse(selectedSkill.Stat("施法速度"), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            baseSpeed = Math.Max(0, parsed);
        }

        // 哨卫技能：速度由「哨卫技能释放频率」控制，而非施法速度；拥有核心天赋「同频共振」时才同时计入施法速度词缀。
        if (selectedSkill is not null && selectedSkill.HasTag("哨卫"))
        {
            return CalcSentrySpeedRow(
                CalcAffixStatRow.CastsPerSecond, "每秒施法速度", segments, baseSpeed,
                "技能基础施法速度",
                $"{selectedSkill.Name}（Lv.{Math.Max(1, selectedSkillLevel)}）面板施法速度 {Num(baseSpeed)} 次/秒（哨卫释放频率基础速度）",
                attackSentry: false, includeAttackCastSpeed: HasSentryResonance(segments), additional, null);
        }

        var channelAdditional = new List<StatAffixContribution>();
        if (additional is { Count: > 0 }) channelAdditional.AddRange(additional);
        channelAdditional.AddRange(CollectChannelSkillSpeedContributions(segments, selectedSkill));
        StatAffixResult core = CalcFlatPercentRow(
            CalcAffixStatRow.CastsPerSecond, "每秒施法速度", "%", segments, MatchCastSpeed, HasCastSpeedText,
            baseValue: baseSpeed, baseLabel: "技能基础施法速度",
            baseFormula: selectedSkill is null
                ? "未选择主动技能时基础施法速度按 0 计（可在上方选择技能栏中的主动技能）"
                : $"{selectedSkill.Name}（Lv.{Math.Max(1, selectedSkillLevel)}）面板施法速度 {Num(baseSpeed)} 次/秒",
            resultUnit: " 次/秒", roundResult: false,
            formulaHint: "公式：每秒施法速度 = 技能基础施法速度 ×（1 + 施法速度提高% ÷ 100）× Π（1 + 额外施法速度% ÷ 100）。计入「施法速度」「攻击与施法速度 / 攻击和施法速度」词缀（含条件触发词缀，未选技能时基础速度为 0）。",
            additional: channelAdditional);

        return core;
    }

    private static StatAffixResult CalcSpellCritChance(
        SegmentItem[] segments, bool critLucky, IReadOnlyList<StatAffixContribution>? additional = null, Skill? selectedSkill = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击值", StringComparison.Ordinal)) continue;
            // 武器固有词条「N 暴击值」是武器自身的基础暴击值（只计入攻击暴击率），法术暴击率仍以基础 500 起算，不重复计入
            if (item.Line.Name == "固有词条" && WeaponInherentCritValuePattern.IsMatch(item.Segment))
            {
                continue;
            }

            foreach (Match m in CritValuePattern.Matches(item.Segment))
            {
                if (IsInsideBlockCritConversion(item.Segment, m.Index)) continue;
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isPct = m.Groups["pct"].Value == "%";
                StatAffixContributionKind kind = !isPct
                    ? StatAffixContributionKind.Flat
                    : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                contributions.Add(CreateContribution(item, kind, value));
            }

            // 哨卫技能暴击值：仅所选技能带「哨卫」标签时计入（哨卫属性继承玩家，暴击值词缀计入哨卫技能）。
            if (selectedSkill is not null && selectedSkill.HasTag("哨卫"))
            {
                foreach (Match m in SentryCritValuePattern.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                    bool isPct = m.Groups["pct"].Value == "%";
                    StatAffixContributionKind kind = !isPct
                        ? StatAffixContributionKind.Flat
                        : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                    contributions.Add(CreateContribution(item, kind, value) with { CustomLabel = "哨卫技能暴击值" });
                }
            }

            // 「近战技能 N% 暴击值」：仅所选技能带「近战」标签时计入（光环被动·狂猛 / 精密 狂猛）。
            if (selectedSkill is not null && selectedSkill.HasTag("近战"))
            {
                foreach (Match m in MeleeSkillCritValueRegex.Matches(item.Segment))
                {
                    if (!double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                    if (m.Groups["outer"].Value == "-") value = -value;
                    contributions.Add(CreateContribution(item, StatAffixContributionKind.Percent, value) with { CustomLabel = "近战技能暴击值" });
                }
            }

            // 法术投射物技能：投射物暴击值并入法术暴击值（仅对投射物技能生效，不影响非投射物法术）
            if (IsProjectileSkillOfKind(selectedSkill, isAttack: false))
            {
                foreach (Match m in ProjectileCritValuePattern.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                    {
                        continue;
                    }

                    bool isPct = m.Groups["pct"].Value == "%";
                    StatAffixContributionKind kind = !isPct
                        ? StatAffixContributionKind.Flat
                        : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                    contributions.Add(CreateContribution(item, kind, value));
                }
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional);
        }

        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out _);
        double finalCritValue = Math.Max(0, (GameConstants.DefaultBaseCritValue + flat) * (1 + pct / 100.0) * extraFactor);
        double rawChance = finalCritValue / 100.0;
        double baseChance = Math.Clamp(rawChance, 0, 100); // 10000 暴击值 = 100% → 100 暴击值 = 1%
        double chance = critLucky ? DamageLuckResolver.ApplyCritLuckyPercent(baseChance) : baseChance;
        string chanceText = FormatCappedProbability(rawChance, 100);

        return new StatAffixResult(
            CalcAffixStatRow.SpellCritChance, "法术暴击率", chanceText, chance, flat, pct, extraFactor,
            "基础暴击值", Num(GameConstants.DefaultBaseCritValue), "默认基础暴击值 500（100 暴击值 = 1% 暴击率）",
            "固定暴击值合计", "「+N 法术/通用暴击值」固定值相加", Signed(flat),
            "暴击值提高%", "「+N% 法术/通用暴击值」百分比相加", Signed(pct) + "%",
            "法术暴击率",
            critLucky
                ? $"最终暴击值 {Num(finalCritValue)} ÷ 100 → 基础暴击率 {Num(baseChance)}%；暴击幸运（roll 2 次取高）→ {Num(chance)}%"
                : $"最终暴击值 {Num(finalCritValue)} ÷ 100，上限 100%",
            "公式：最终暴击值 =（基础暴击值 500 + 固定暴击值合计）×（1 + 暴击值提高% ÷ 100）× 额外乘区；法术暴击率 = clamp(最终暴击值 ÷ 10000 × 100%, 0%, 100%)。计入法术暴击值与通用暴击值（含固定与百分比），排除攻击暴击值。"
                + (critLucky ? " 暴击幸运：暴击判定 roll 两次取高，暴击率 p 折算为 1 − (1 − p)²。" : string.Empty),
            "当前词缀列表中暂无影响法术暴击值的词缀（如「+15% 法术暴击值」「+100 暴击值」）。",
            contributions,
            // ActualValue 保存「基础暴击值（暴击值提高前）」= 默认 500 + 固定法术/通用暴击值，供「法术 · 基础暴击值」行读取。
            ActualValue: Math.Max(0, GameConstants.DefaultBaseCritValue + flat));
    }

    private static StatAffixResult CalcSpellCritDamage(
        SegmentItem[] segments, Skill? selectedSkill = null, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in CritDamagePattern.Matches(item.Segment))
            {
                if (IsInsideBlockCritConversion(item.Segment, m.Index)) continue;
                if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }

            if (IsProjectileSkillOfKind(selectedSkill, isAttack: false))
            {
                foreach (Match m in ProjectileCritDamagePattern.Matches(item.Segment))
                {
                    if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                    {
                        continue;
                    }

                    if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bool isExtra = IsExtraMatch(item.Segment, m);
                    contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }

            // 「XX技能暴击伤害」（法术行）：仅所选法术技能带对应 tag 时计入；哨卫等归属类标签不进角色暴击伤害
            foreach (Match m in TaggedCritDamagePattern.Matches(item.Segment))
            {
                if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                {
                    continue;
                }

                if (IsConditionalClauseBefore(item.Segment, m.Index)
                    || !TaggedCritDamageApplies(m.Groups["tag"].Value, selectedSkill, isAttack: false))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional);
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        double result = (GameConstants.DefaultCritDamagePercent + pct) * extraFactor;
        if (double.IsNaN(result) || result < 100) result = Math.Max(0, result);
        string text = Num(result) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.SpellCritDamage, "法术暴击伤害", text, result, 0, pct, extraFactor,
            "基础暴击伤害", GameConstants.DefaultCritDamagePercent.ToString("0.#", CultureInfo.InvariantCulture) + "%", "游戏基础暴击伤害为 150%",
            "词缀条数", "匹配的暴击伤害词缀条数", contributions.Count + " 条",
            "暴击伤害加成合计", "法术暴击伤害与通用暴击伤害百分点相加", Signed(pct) + "%",
            "法术暴击伤害", "基础 150% + 加成合计（额外词缀另乘）",
            "公式：法术暴击伤害 =（基础暴击伤害 150% + 暴击伤害加成合计）× Π（1 + 额外暴击伤害% ÷ 100）。计入「法术暴击伤害」「暴击伤害」「攻击与法术暴击伤害」百分比词缀，以及「XX技能暴击伤害」中与所选法术技能 tag 匹配的标签（如 +50% 物理技能暴击伤害对带「物理」tag 的法术技能生效，与技能实际造成伤害类型无关）；排除「暴击伤害减免」、攻击专属暴击伤害与哨卫 / 魔灵 / 智械等归属类标签。",
            "当前词缀列表中暂无影响法术暴击伤害的词缀（如「+20% 法术暴击伤害」「+15% 暴击伤害」）。",
            contributions);
    }

    // ==================== 攻击速度 / 攻击暴击（秒伤用） ====================

    private static readonly Regex WeaponInherentAttackSpeedPattern = new(
        @"^\s*(?<v>\d+(?:\.\d+)?)\s*攻击速度\s*$", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex WeaponInherentCritValuePattern = new(
        @"^\s*(?<v>\d+(?:\.\d+)?)\s*暴击值\s*$", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「该装备攻击速度」（武器局部）/「攻击速度」/「攻击与施法速度」/「攻击和施法速度」百分比
    /// <summary>投射物速度百分比：兼容「+12% 投射物速度」「额外 +20% 攻击直射投射物速度」等写法。</summary>
    private static readonly Regex ProjectileSpeedRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>(?:[\u4e00-\u9fff]{0,8})?投射物速度)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ProjectileCritValuePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>投射物暴击值)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ProjectileCritDamagePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>投射物暴击伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ProjectilePenetrationRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>直射投射物穿透次数|投射物穿透次数|穿透次数)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ProjectileBounceRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>弹射次数)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>投射物分裂数量 / 次数：用于枪3弹匣容量换算。</summary>
    private static readonly Regex ProjectileSplitRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<label>(?:抛射)?投射物分裂(?:数量|次数))(?!上限|固定|不受|[\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>击退距离百分比：用于枪3「狂战无止」换算。</summary>
    private static readonly Regex KnockbackDistanceRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>(?:[\u4e00-\u9fff]{0,8})?击退距离)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttackSpeedPercentRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>主手武器攻击速度|该装备攻击速度|攻击[与和]施法速度|攻击速度)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 哨卫技能释放频率（速度行专用；哨卫技能不再直接吃攻击/施法速度，除非拥有同频共振）
    private static readonly Regex SentryReleaseFrequencyRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>哨卫技能释放频率)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttackCritValuePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>攻击暴击值和暴击伤害|暴击值和暴击伤害|攻击暴击值|攻击[与和]法术暴击值|暴击值)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex RangedAttackCritValueRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*远程攻击暴击值(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「近战技能 N% 暴击值」（光环被动·狂猛 / 精密 狂猛）：仅所选技能带「近战」标签时计入暴击值（攻击 / 法术暴击率行均生效）
    private static readonly Regex MeleeSkillCritValueRegex = new(
        @"近战技能\s*(?:(?<outer>[+-])\s*)?(?<num>\d+(?:\.\d+)?)\s*(?<pct>%)\s*暴击值(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+N% 近战攻击速度」（光环被动·精密 狂猛）：仅所选技能带「近战」标签时计入攻击速度行
    private static readonly Regex MeleeAttackSpeedRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*近战攻击速度(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex MainHandWeaponCritValueRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*主手武器暴击值(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex LocalWeaponCritValueRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*该装备攻击暴击值(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttackCritDamagePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>攻击暴击值和暴击伤害|暴击值和暴击伤害|攻击暴击伤害|攻击[与和]法术暴击伤害|暴击伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 每秒攻击速度（攻击技能用）：武器基础攻击速度（所选武器固有「N 攻击速度」）×（1 + 武器局部「该装备攻击速度」% ÷ 100）
    /// ×（1 + 全局「攻击速度」「攻击与施法速度」普通提高% ÷ 100）× Π（1 + 额外攻击速度% ÷ 100）。
    /// 未装备武器时基础攻击速度按 0 计。
    /// </summary>
    private static StatAffixResult CalcAttackSpeedRow(
        SegmentItem[] segments, AttackWeaponSnapshot? weapon, IReadOnlyList<StatAffixContribution>? additional,
        Skill? selectedSkill = null, BuildAffixList? affixList = null, AttackWeaponSnapshot? offhandWeapon = null)
    {
        double inherentSpeed = 0;
        string weaponName = weapon?.WeaponName ?? string.Empty;
        if (weapon is not null)
        {
            foreach (string raw in weapon.InherentTexts)
            {
                foreach (string rawLine in raw.Split('\n'))
                {
                    Match m = WeaponInherentAttackSpeedPattern.Match(rawLine.Trim());
                    if (m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    {
                        inherentSpeed += v;
                    }
                }
            }
        }

        // 哨卫技能：速度由「哨卫技能释放频率」控制；攻击哨卫基础速度为武器基础攻击速度，
        // 仅在拥有核心天赋「同频共振」时计入攻击速度词缀。
        if (selectedSkill is not null && selectedSkill.HasTag("哨卫"))
        {
            double sentryLocalPct = 0;
            double sentryLocalExtra = 1.0;
            var sentryLocalContribs = new List<StatAffixContribution>();
            foreach (SegmentItem item in segments)
            {
                if (!item.Segment.Contains("该装备攻击速度", StringComparison.Ordinal)) continue;
                foreach (Match m in AttackSpeedPercentRegex.Matches(item.Segment))
                {
                    if (m.Groups["label"].Value != "该装备攻击速度") continue;
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                    if (weapon is null || !IsSelectedWeaponGroup(item, weaponName)) continue;
                    bool isExtra = IsExtraMatch(item.Segment, m);
                    if (isExtra) sentryLocalExtra *= Math.Max(0, 1 + value * item.StackScale * item.Mult / 100.0);
                    else sentryLocalPct += value * item.StackScale * item.Mult;
                    sentryLocalContribs.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                        with { CustomLabel = "该装备攻击速度" });
                }
            }

            double sentryBaseSpeed = Math.Max(0.0, inherentSpeed) * Math.Max(0.0, 1.0 + sentryLocalPct / 100.0) * sentryLocalExtra;
            return CalcSentrySpeedRow(
                CalcAffixStatRow.AttackSpeed, "每秒攻击速度", segments, sentryBaseSpeed,
                "武器基础攻击速度",
                weapon is null
                    ? "未装备武器（哨卫释放频率基础攻击速度按 0 计）"
                    : $"武器：{weaponName} 固有「攻击速度」{Num(inherentSpeed)} 次/秒（哨卫释放频率基础速度）",
                attackSentry: true, includeAttackCastSpeed: HasSentryResonance(segments), additional, sentryLocalContribs);
        }

        var combinedAttackAdditional = new List<StatAffixContribution>();
        if (additional is { Count: > 0 }) combinedAttackAdditional.AddRange(additional);
        combinedAttackAdditional.AddRange(CollectChannelSkillSpeedContributions(segments, selectedSkill));
        combinedAttackAdditional.AddRange(CollectMeleeAttackSpeedContributions(segments, selectedSkill));
        additional = combinedAttackAdditional;

        var localContribs = new List<StatAffixContribution>();
        var globalContribs = new List<StatAffixContribution>();
        double localPct = 0;
        double localExtraFactor = 1.0;

        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains('%') || !(item.Segment.Contains("攻击速度", StringComparison.Ordinal) || item.Segment.Contains("施法速度", StringComparison.Ordinal)))
            {
                continue;
            }

            foreach (Match m in AttackSpeedPercentRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                string label = m.Groups["label"].Value;
                if (label is "该装备攻击速度" or "主手武器攻击速度")
                {
                    // 武器局部「该装备攻击速度」只作用于所选武器自身的基础攻击速度（与基础点伤对武器局部「该装备物理伤害」的口径一致）；
                    // 「主手武器攻击速度」直接作用于主手武器基础攻速，不受词缀所在装备部位限制。
                    if (weapon is null || (label == "该装备攻击速度" && !IsSelectedWeaponGroup(item, weaponName)))
                    {
                        continue;
                    }

                    if (isExtra)
                    {
                        localExtraFactor *= Math.Max(0.0, 1.0 + value * item.StackScale * item.Mult / 100.0);
                    }
                    else
                    {
                        localPct += value * item.StackScale * item.Mult;
                    }

                    localContribs.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value) with { CustomLabel = label });
                    continue;
                }

                globalContribs.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 })
        {
            globalContribs.AddRange(additional);
        }

        AccumulateKinds(globalContribs, out _, out double pct, out double extraFactor, out _);
        double mainOwnBase = Math.Max(0.0, inherentSpeed) * Math.Max(0.0, 1.0 + localPct / 100.0) * localExtraFactor;
        double baseSpeed = mainOwnBase;
        bool alternatingDualWield = offhandWeapon is not null
            && DualWieldAttackRules.IsAlternatingDualWield(affixList ?? BuildAffixList.Empty, weapon, offhandWeapon);
        double offhandOwnBase = 0;
        string baseText;
        string formulaHint;
        if (alternatingDualWield)
        {
            // 双持主副手轮流攻击：一轮 = 主手 1 次 + 副手 1 次，轮耗时 = 1/主手自身基础攻速 + 1/副手自身基础攻速，
            // 总频率 = 2ab/(a+b)（调和平均 × 2）。局部「该装备攻击速度」已并入各自自身基础攻速，避免重复放大。
            offhandOwnBase = ComputeOwnWeaponAttackSpeed(segments, offhandWeapon!, localContribs);
            baseSpeed = DualWieldAttackRules.AlternatingBaseSpeed(mainOwnBase, offhandOwnBase);
            baseText = $"双持轮流：主手 {weaponName} {Num(mainOwnBase)} 次/秒 + 副手 {offhandWeapon!.WeaponName} {Num(offhandOwnBase)} 次/秒"
                + $" → 2ab/(a+b) = {Num(baseSpeed)} 次/秒";
            formulaHint = "公式：每秒攻击速度 = 双持轮流基础攻击速度（2ab/(a+b)）×（1 + 普通提高% ÷ 100）× Π（1 + 额外攻击速度% ÷ 100）；"
                + DualWieldAttackRules.AlternatingFormulaNote
                + " 未装备武器时基础攻击速度为 0。";
        }
        else
        {
            baseText = weapon is null
                ? "未装备武器（基础攻击速度按 0 计；可在装备页装备武器1 或武器2）"
                : $"武器：{weaponName} 固有「攻击速度」{Num(inherentSpeed)} 次/秒"
                    + (Math.Abs(localPct) > 1e-9 ? $" × 该装备攻击速度 {Signed(localPct)}% → {Num(baseSpeed)} 次/秒" : string.Empty);
            formulaHint = "公式：每秒攻击速度 = 武器基础攻击速度（武器1 固有「N 攻击速度」，为空取武器2）×（1 + 该装备攻击速度% ÷ 100）×（1 + 攻击速度提高% ÷ 100）× Π（1 + 额外攻击速度% ÷ 100）。计入「攻击速度」「攻击与施法速度 / 攻击和施法速度」词缀（含条件触发词缀，天赋按投入点数放大；武器局部的「该装备攻击速度」只作用于所选武器；未装备武器时基础攻击速度为 0）。";
        }

        double result = baseSpeed * (1 + pct / 100.0) * extraFactor;
        if (double.IsNaN(result) || result < 0) result = 0;
        string text = Num(result) + " 次/秒";

        var contributions = new List<StatAffixContribution>(localContribs.Count + globalContribs.Count);
        contributions.AddRange(localContribs);
        contributions.AddRange(globalContribs);

        return new StatAffixResult(
            CalcAffixStatRow.AttackSpeed, "每秒攻击速度", text, result, 0, pct, extraFactor,
            "武器基础攻击速度", Num(alternatingDualWield ? baseSpeed : inherentSpeed),
            baseText,
            "该装备攻击速度", "武器局部「该装备攻击速度」% 提高武器基础攻速", alternatingDualWield ? "并入轮流基础攻速" : Signed(localPct) + "%",
            "普通提高合计", "「攻击速度」「攻击与施法速度 / 攻击和施法速度」非额外词缀相加", Signed(pct) + "%",
            "每秒攻击速度", "基础攻击速度 ×（1 + 普通提高%）× 额外乘区",
            formulaHint,
            "当前词缀列表中暂无影响攻击速度的词缀（如「+15% 攻击速度」「+(10-12)% 攻击与施法速度」）。",
            contributions);
    }

    /// <summary>
    /// 副手武器自身基础攻速 = 固有「N 攻击速度」×（1 + 副手局部「该装备攻击速度」% ÷ 100）× 副手局部额外乘区；
    /// 供双持主副手轮流攻击调和平均使用，副手局部攻速贡献同步写入明细。
    /// </summary>
    private static double ComputeOwnWeaponAttackSpeed(
        SegmentItem[] segments, AttackWeaponSnapshot offhand, List<StatAffixContribution> localContribs)
    {
        double inherent = DualWieldAttackRules.InherentAttackSpeed(offhand);
        double localPct = 0;
        double localExtra = 1.0;
        string offhandName = offhand.WeaponName;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("该装备攻击速度", StringComparison.Ordinal)) continue;
            foreach (Match m in AttackSpeedPercentRegex.Matches(item.Segment))
            {
                if (m.Groups["label"].Value != "该装备攻击速度") continue;
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                if (!IsSelectedWeaponGroup(item, offhandName)) continue;
                bool isExtra = IsExtraMatch(item.Segment, m);
                if (isExtra)
                {
                    localExtra *= Math.Max(0.0, 1.0 + value * item.StackScale * item.Mult / 100.0);
                }
                else
                {
                    localPct += value * item.StackScale * item.Mult;
                }

                localContribs.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                    with { CustomLabel = "副手 · 该装备攻击速度" });
            }
        }

        return Math.Max(0.0, inherent) * Math.Max(0.0, 1.0 + localPct / 100.0) * localExtra;
    }

    private static bool HasSentryReleaseFrequencyText(string s) => s.Contains("哨卫技能释放频率", StringComparison.Ordinal);

    /// <summary>词缀列表是否拥有核心天赋「同频共振」：攻击/施法速度的普通与额外加成 100% 同样作用于对应哨卫释放频率。</summary>
    private static bool HasSentryResonance(SegmentItem[] segments)
    {
        foreach (SegmentItem item in segments)
        {
            if (item.Line.Name.Contains("同频共振", StringComparison.Ordinal)
                || item.Segment.Contains("同样作用于攻击哨卫的释放频率", StringComparison.Ordinal)
                || item.Segment.Contains("同样作用于法术哨卫的释放频率", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 哨卫释放频率行（哨卫技能使用）：基础速度 ×（1 + 哨卫技能释放频率普通% + 同频共振转换的攻击/施法速度%）× 额外乘区。
    /// 未拥有「同频共振」时不计入攻击速度 / 施法速度词缀；拥有时按哨卫类型（攻击 / 法术）计入对应速度词缀。
    /// </summary>
    private static StatAffixResult CalcSentrySpeedRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, double baseSpeed,
        string baseLabel, string baseFormula, bool attackSentry, bool includeAttackCastSpeed,
        IReadOnlyList<StatAffixContribution>? additional, IReadOnlyList<StatAffixContribution>? baseLocalContribs)
    {
        var applied = new List<StatAffixContribution>();
        var display = new List<StatAffixContribution>();
        if (baseLocalContribs is { Count: > 0 }) display.AddRange(baseLocalContribs);

        foreach (SegmentItem item in segments)
        {
            if (HasSentryReleaseFrequencyText(item.Segment))
            {
                foreach (Match m in SentryReleaseFrequencyRegex.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                    if (IsExcludedClause(item.Segment, m, "每", "敌人", "召唤物", "魔灵", "智械", "受到", "该技能", "被辅助技能")) continue;
                    bool isExtra = IsExtraMatch(item.Segment, m);
                    StatAffixContribution c = CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                        with { CustomLabel = "哨卫技能释放频率" };
                    applied.Add(c);
                    display.Add(c);
                }
            }

            if (!includeAttackCastSpeed) continue;

            if (attackSentry)
            {
                if (!item.Segment.Contains("攻击速度", StringComparison.Ordinal) && !item.Segment.Contains("施法速度", StringComparison.Ordinal)) continue;
                foreach (Match m in AttackSpeedPercentRegex.Matches(item.Segment))
                {
                    if (m.Groups["label"].Value == "该装备攻击速度") continue; // 已在基础速度中结算
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                    if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵")) continue;
                    bool isExtra = IsExtraMatch(item.Segment, m);
                    StatAffixContribution c = CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                        with { CustomLabel = "同频共振·攻击速度" };
                    applied.Add(c);
                    display.Add(c);
                }
            }
            else
            {
                if (!HasCastSpeedText(item.Segment)) continue;
                foreach (Match m in CastSpeedPercentRegex.Matches(item.Segment))
                {
                    if (!MatchCastSpeed(item.Segment, m, out double value, out bool isExtra) || value == 0) continue;
                    StatAffixContribution c = CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                        with { CustomLabel = "同频共振·施法速度" };
                    applied.Add(c);
                    display.Add(c);
                }
            }
        }

        if (includeAttackCastSpeed && additional is { Count: > 0 })
        {
            applied.AddRange(additional);
            display.AddRange(additional);
        }

        AccumulateKinds(applied, out _, out double pct, out double extraFactor, out _);
        double result = Math.Max(0, baseSpeed) * (1 + pct / 100.0) * extraFactor;
        if (double.IsNaN(result) || double.IsInfinity(result) || result < 0) result = 0;
        string text = Num(result) + " 次/秒";

        string resonanceNote = includeAttackCastSpeed
            ? (attackSentry ? "已拥有同频共振：计入攻击速度词缀" : "已拥有同频共振：计入施法速度词缀")
            : "未拥有同频共振：仅计入哨卫技能释放频率，不计入攻击/施法速度词缀";
        return new StatAffixResult(
            row, name, text, result, 0, pct, extraFactor,
            baseLabel, Num(baseSpeed), baseFormula,
            "哨卫技能释放频率 / 同频共振转换", $"哨卫技能释放频率普通% + 同频共振转换速度% 合计（{resonanceNote}）", Signed(pct) + "%",
            "额外乘区", "额外哨卫技能释放频率 / 额外速度词缀独立相乘", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            name, "哨卫释放频率 = 基础速度 ×（1 + 普通提高%）× 额外乘区",
            "公式：哨卫释放频率 = 基础速度 ×（1 +「哨卫技能释放频率」普通提高% +（拥有同频共振时）对应攻击/施法速度普通提高%）× 额外乘区；哨卫技能不使用攻击/施法速度控制释放，除非拥有核心天赋「同频共振」（攻击哨卫 → 攻击速度，法术哨卫 → 施法速度）；哨卫无法激活法术迸发或连续攻击。",
            "当前词缀列表中暂无「哨卫技能释放频率」词缀。",
            display);
    }

    private static bool IsSelectedWeaponGroup(SegmentItem item, string weaponName)
        => !string.IsNullOrEmpty(weaponName) && item.Group.ItemTitle.EndsWith(" · " + weaponName, StringComparison.Ordinal);

    /// <summary>
    /// 攻击暴击率：基础暴击值取所选武器固有「N 暴击值」（如 500），加固定攻击 / 通用暴击值（排除武器固有行，避免重复），
    /// 最终暴击值 =（基础暴击值 + 固定值）×（1 + 暴击值提高%）× 额外乘区；暴击率% = clamp(最终暴击值 ÷ 100, 0, 100)。
    /// </summary>
    private static StatAffixResult CalcAttackCritChance(
        SegmentItem[] segments, AttackWeaponSnapshot? weapon, bool critLucky, IReadOnlyList<StatAffixContribution>? additional = null, Skill? selectedSkill = null)
    {
        double baseCrit = 0;
        string weaponName = weapon?.WeaponName ?? string.Empty;
        if (weapon is not null)
        {
            foreach (string raw in weapon.InherentTexts)
            {
                foreach (string rawLine in raw.Split('\n'))
                {
                    Match m = WeaponInherentCritValuePattern.Match(rawLine.Trim());
                    if (m.Success && double.TryParse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    {
                        baseCrit += v;
                    }
                }
            }
        }

        var contributions = new List<StatAffixContribution>();
        double localCritFlat = 0;
        double localCritPct = 0;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击值", StringComparison.Ordinal))
            {
                continue;
            }

            // 武器局部「该装备攻击暴击值」：只作用于武器基础暴击值（基础值→最终值）
            if (weapon is not null && item.Group.SourceTab == "装备" && IsSelectedWeaponGroup(item, weaponName))
            {
                foreach (Match lm in LocalWeaponCritValueRegex.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, lm, out double lv) || lv == 0) continue;
                    bool isPctLocal = lm.Groups["pct"].Value == "%";
                    if (isPctLocal) localCritPct += lv * item.Mult * item.StackScale;
                    else localCritFlat += lv * item.Mult * item.StackScale;
                    contributions.Add(CreateContribution(item,
                        isPctLocal ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, lv)
                        with { CustomLabel = "该装备攻击暴击值" });
                }
            }

            // 「主手武器暴击值」：直接作用于主手武器基础暴击值，不受词缀所在装备部位限制
            if (weapon is not null)
            {
                foreach (Match lm in MainHandWeaponCritValueRegex.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, lm, out double lv) || lv == 0) continue;
                    bool isPctLocal = lm.Groups["pct"].Value == "%";
                    if (isPctLocal) localCritPct += lv * item.Mult * item.StackScale;
                    else localCritFlat += lv * item.Mult * item.StackScale;
                    contributions.Add(CreateContribution(item,
                        isPctLocal ? StatAffixContributionKind.Percent : StatAffixContributionKind.Flat, lv)
                        with { CustomLabel = "主手武器暴击值" });
                }
            }

            // 装备固有词条「N 暴击值」（武器固有暴击值）已计入基础暴击值，不再当作固定词缀重复相加
            if (item.Line.Name == "固有词条" && WeaponInherentCritValuePattern.IsMatch(item.Segment))
            {
                continue;
            }

            foreach (Match m in AttackCritValuePattern.Matches(item.Segment))
            {
                if (IsInsideBlockCritConversion(item.Segment, m.Index)) continue;
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                {
                    continue;
                }

                bool isPct = m.Groups["pct"].Value == "%";
                StatAffixContributionKind kind = !isPct
                    ? StatAffixContributionKind.Flat
                    : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                contributions.Add(CreateContribution(item, kind, value));
            }

            // 哨卫技能暴击值：仅所选技能带「哨卫」标签时计入。
            if (selectedSkill is not null && selectedSkill.HasTag("哨卫"))
            {
                foreach (Match m in SentryCritValuePattern.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                    bool isPct = m.Groups["pct"].Value == "%";
                    StatAffixContributionKind kind = !isPct
                        ? StatAffixContributionKind.Flat
                        : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                    contributions.Add(CreateContribution(item, kind, value) with { CustomLabel = "哨卫技能暴击值" });
                }
            }

            // 「近战技能 N% 暴击值」：仅所选技能带「近战」标签时计入（光环被动·狂猛 / 精密 狂猛）。
            if (selectedSkill is not null && selectedSkill.HasTag("近战"))
            {
                foreach (Match m in MeleeSkillCritValueRegex.Matches(item.Segment))
                {
                    if (!double.TryParse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                    if (m.Groups["outer"].Value == "-") value = -value;
                    contributions.Add(CreateContribution(item, StatAffixContributionKind.Percent, value) with { CustomLabel = "近战技能暴击值" });
                }
            }

            // 「远程攻击暴击值」：仅所选技能带「远程」标签时计入攻击暴击值
            if (selectedSkill is not null && selectedSkill.HasTag("远程"))
            {
                foreach (Match m in RangedAttackCritValueRegex.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                    bool isPct = m.Groups["pct"].Value == "%";
                    StatAffixContributionKind kind = !isPct
                        ? StatAffixContributionKind.Flat
                        : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                    contributions.Add(CreateContribution(item, kind, value) with { CustomLabel = "远程攻击暴击值" });
                }
            }

            // 攻击投射物技能：投射物暴击值并入攻击暴击值
            if (IsProjectileSkillOfKind(selectedSkill, isAttack: true))
            {
                foreach (Match m in ProjectileCritValuePattern.Matches(item.Segment))
                {
                    if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0 || IsExcludedClause(item.Segment, m, "召唤物", "魔灵"))
                    {
                        continue;
                    }

                    bool isPct = m.Groups["pct"].Value == "%";
                    StatAffixContributionKind kind = !isPct
                        ? StatAffixContributionKind.Flat
                        : IsExtraMatch(item.Segment, m) ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent;
                    contributions.Add(CreateContribution(item, kind, value));
                }
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional);
        }

        AccumulateKinds(contributions, out double flat, out double pct, out double extraFactor, out _);
        double weaponFinalCrit = (baseCrit + localCritFlat) * (1 + localCritPct / 100.0);
        double finalCritValue = Math.Max(0, (weaponFinalCrit + flat) * (1 + pct / 100.0) * extraFactor);
        double rawChance = finalCritValue / 100.0;
        double baseChance = Math.Clamp(rawChance, 0, 100); // 10000 暴击值 = 100% → 100 暴击值 = 1%
        double chance = critLucky ? DamageLuckResolver.ApplyCritLuckyPercent(baseChance) : baseChance;
        string chanceText = FormatCappedProbability(rawChance, 100);

        return new StatAffixResult(
            CalcAffixStatRow.AttackCritChance, "攻击暴击率", chanceText, chance, flat, pct, extraFactor,
            "武器基础暴击值", Num(baseCrit),
            weapon is null ? "未装备武器（武器基础暴击值按 0 计）" : $"武器：{weapon.WeaponName} 固有「暴击值」{Num(baseCrit)}",
            "固定暴击值合计", "「+N 攻击/通用暴击值」固定值相加（不含武器固有暴击值）", Signed(flat),
            "暴击值提高%", "「+N% 攻击/通用暴击值」百分比相加", Signed(pct) + "%",
            "攻击暴击率",
            critLucky
                ? $"最终暴击值 {Num(finalCritValue)} ÷ 100 → 基础暴击率 {Num(baseChance)}%；暴击幸运（roll 2 次取高）→ {Num(chance)}%"
                : $"最终暴击值 {Num(finalCritValue)} ÷ 100，上限 100%",
            "公式：最终暴击值 =（武器基础暴击值（所选武器固有「N 暴击值」）+ 固定攻击/通用暴击值合计）×（1 + 暴击值提高% ÷ 100）× 额外乘区；攻击暴击率 = clamp(最终暴击值 ÷ 10000 × 100%, 0%, 100%)（100 暴击值 = 1%）。计入攻击暴击值与通用暴击值，排除法术暴击值。"
                + (critLucky ? " 暴击幸运：暴击判定 roll 两次取高，暴击率 p 折算为 1 − (1 − p)²。" : string.Empty),
            "当前词缀列表中暂无影响攻击暴击值的词缀（如「+15% 攻击暴击值」「+100 暴击值」）。",
            contributions,
            // ActualValue 保存「基础暴击值（暴击值提高前）」= 武器基础暴击值经武器局部修正 + 固定攻击/通用暴击值，供「攻击 · 基础暴击值」行读取。
            ActualValue: Math.Max(0, weaponFinalCrit + flat));
    }

    /// <summary>攻击暴击伤害：（基础暴击伤害 150% + 攻击 / 通用暴击伤害百分点）× Π（1 + 额外暴击伤害% ÷ 100），排除「减免」与法术专属暴击伤害。</summary>
    private static StatAffixResult CalcAttackCritDamage(
        SegmentItem[] segments, Skill? selectedSkill = null, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("暴击伤害", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in AttackCritDamagePattern.Matches(item.Segment))
            {
                if (IsInsideBlockCritConversion(item.Segment, m.Index)) continue;
                if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }

            if (IsProjectileSkillOfKind(selectedSkill, isAttack: true))
            {
                foreach (Match m in ProjectileCritDamagePattern.Matches(item.Segment))
                {
                    if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                    {
                        continue;
                    }

                    if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bool isExtra = IsExtraMatch(item.Segment, m);
                    contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
                }
            }

            // 「XX技能暴击伤害」（攻击行）：仅所选攻击技能带对应 tag 时计入；哨卫等归属类标签不进角色暴击伤害
            foreach (Match m in TaggedCritDamagePattern.Matches(item.Segment))
            {
                if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵") || item.Segment.Contains("减免", StringComparison.Ordinal))
                {
                    continue;
                }

                if (IsConditionalClauseBefore(item.Segment, m.Index)
                    || !TaggedCritDamageApplies(m.Groups["tag"].Value, selectedSkill, isAttack: true))
                {
                    continue;
                }

                bool isExtra = IsExtraMatch(item.Segment, m);
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 })
        {
            contributions.AddRange(additional);
        }

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        double result = (GameConstants.DefaultCritDamagePercent + pct) * extraFactor;
        if (double.IsNaN(result) || result < 100) result = Math.Max(0, result);
        string text = Num(result) + "%";

        return new StatAffixResult(
            CalcAffixStatRow.AttackCritDamage, "攻击暴击伤害", text, result, 0, pct, extraFactor,
            "基础暴击伤害", GameConstants.DefaultCritDamagePercent.ToString("0.#", CultureInfo.InvariantCulture) + "%", "游戏基础暴击伤害为 150%",
            "词缀条数", "匹配的暴击伤害词缀条数", contributions.Count + " 条",
            "暴击伤害加成合计", "攻击暴击伤害与通用暴击伤害百分点相加", Signed(pct) + "%",
            "攻击暴击伤害", "基础 150% + 加成合计（额外词缀另乘）",
            "公式：攻击暴击伤害 =（基础暴击伤害 150% + 暴击伤害加成合计）× Π（1 + 额外暴击伤害% ÷ 100）。计入「攻击暴击伤害」「暴击伤害」「攻击与法术暴击伤害」百分比词缀，以及「XX技能暴击伤害」中与所选攻击技能 tag 匹配的标签（如 +50% 物理技能暴击伤害对带「物理」tag 的攻击技能生效，与技能实际造成伤害类型无关）；排除「暴击伤害减免」、法术专属暴击伤害与哨卫 / 魔灵 / 智械等归属类标签。",
            "当前词缀列表中暂无影响攻击暴击伤害的词缀（如「+20% 攻击暴击伤害」「+15% 暴击伤害」）。",
            contributions);
    }

    // ==================== 秒伤：按技能类型与元素筛选的额外伤害乘区 ====================

    /// <summary>按技能类型与元素筛选后的「额外 …伤害」乘区（秒伤用）：5 个元素各自的乘区 = Π（适用的额外伤害词缀）×（1 + 双倍几率%）。</summary>
    public sealed record ExtraDamageFilterResult(
        IReadOnlyList<double> Factors,
        IReadOnlyList<IReadOnlyList<StatAffixContribution>> ElementContributions,
        double DoubleChancePercent,
        double DoubleFactor,
        IReadOnlyList<StatAffixContribution> AllContributions);

    /// <summary>
    /// 秒伤用：把词缀列表里的「额外 …伤害」词缀按技能类型（攻击 / 法术）与元素（物理 / 火焰 / 冰霜 / 闪电 / 腐蚀）筛选，
    /// 得到 5 个元素各自的额外乘区（含双倍几率独立乘区与配置项已勾选祝福的通用额外伤害）。
    /// 例：「额外 +20% 法术伤害」只作用于法术技能；「额外 +25% 火焰伤害」只作用于火焰元素；「额外 +30% 攻击伤害」只作用于攻击技能；
    /// 「额外 +15% 元素伤害」作用于火焰 / 冰霜 / 闪电；「额外 +10% 伤害」作用于全部；「额外 +X% 近战伤害」等按所选技能标签判断。
    /// </summary>
    public static ExtraDamageFilterResult ComputeExtraDamageByElement(
        BuildAffixList list, Skill? selectedSkill, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null,
        bool isTangleSkill = false, double spellBurstTriggersPerSecond = 0,
        bool isNearEnemy = true, bool frozen = false, int excitementStacks = 0,
        double comboPointTotal = 0)
    {
        ArgumentNullException.ThrowIfNull(list);

        SegmentItem[] segments = MaterializeSegments(list, blessings, traitEffects);
        segments = FilterHitConditions(segments, isNearEnemy, frozen, excitementStacks, selectedSkill);
        CollectDoubleDamageChance(segments, out double doubleRawSum);
        if (traitEffects is not null)
        {
            doubleRawSum += traitEffects.DoubleChanceSum;
        }

        double doubleChance = Math.Clamp(doubleRawSum, 0, 100);
        double doubleFactor = 1 + doubleChance / 100.0;
        bool isAttack = selectedSkill is not null && OutputRowVisibility.IsAttackSkill(selectedSkill);

        var perElement = new List<StatAffixContribution>[BasicFlatElements.Count];
        for (int i = 0; i < perElement.Length; i++)
        {
            perElement[i] = new List<StatAffixContribution>();
        }

        var all = new List<StatAffixContribution>();

        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment) || SpellBurstCalculator.IsExcludedFromGenericExtraDamage(item.Segment))
            {
                continue;
            }

            foreach (Match m in ExtraDamageBonusRegex.Matches(item.Segment))
            {
                if (!MatchExtraDamageBonus(item.Segment, m, out double value, out bool isExtra) || !isExtra || value == 0)
                {
                    continue;
                }

                if (!ExtraDamageLabelApplies(m.Groups["label"].Value, selectedSkill, isAttack, out bool[] elements, isTangleSkill))
                {
                    continue;
                }

                StatAffixContribution c = CreateContribution(item, StatAffixContributionKind.Extra, value);
                for (int e = 0; e < BasicFlatElements.Count; e++)
                {
                    if (elements[e])
                    {
                        perElement[e].Add(c);
                    }
                }

                all.Add(c);
            }
        }

        // 配置项已勾选祝福的基础效果（聚能 / 灵动：每层额外 +X% 伤害）属于通用额外伤害，作用于全部元素
        Dictionary<CalcAffixStatRow, List<StatAffixContribution>> synthetic = BuildBlessingBaseContributions(blessings, CoreTalentRules.HasCoreTalent(list, "聚气凝神"));
        if (synthetic.TryGetValue(CalcAffixStatRow.ExtraDamageBonus, out List<StatAffixContribution>? blessingExtras))
        {
            foreach (StatAffixContribution c in blessingExtras)
            {
                for (int e = 0; e < BasicFlatElements.Count; e++)
                {
                    perElement[e].Add(c);
                }

                all.Add(c);
            }
        }

        // 英雄特性贡献（通用额外伤害 + 伤害幸运 / 最大伤害 / 双倍溢出转四倍）同样作用于全部元素
        // （冰焰特性的按元素额外伤害由 DpsCalculator 直接按元素乘入 GemmaTraitEffects.PlayerElementExtra，
        //   此处不重复加入 perElement，避免同一乘区被计算两次；展示明细由 ExtraDamageBonus 行提供）
        if (traitEffects is not null)
        {
            var traitExtras = new List<StatAffixContribution>(traitEffects.GenericExtraDamage.Count + traitEffects.ExtraDamageOnly.Count + 1);
            traitExtras.AddRange(traitEffects.GenericExtraDamage);
            traitExtras.AddRange(traitEffects.ExtraDamageOnly);
            if (traitEffects.CreateQuadConversionContribution(doubleRawSum) is { } quad)
            {
                traitExtras.Add(quad);
            }

            foreach (StatAffixContribution c in traitExtras)
            {
                for (int e = 0; e < BasicFlatElements.Count; e++)
                {
                    perElement[e].Add(c);
                }

                all.Add(c);
            }
        }

        // 「额外 +X% 攻击伤害」类特性贡献只在攻击技能上作为额外乘区；例如怒影·歇斯底里的已损生命攻击伤害。
        if (traitEffects is not null && isAttack && traitEffects.AttackDamageExtra.Count > 0)
        {
            foreach (StatAffixContribution c in traitEffects.AttackDamageExtra)
            {
                for (int e = 0; e < BasicFlatElements.Count; e++)
                {
                    perElement[e].Add(c);
                }

                all.Add(c);
            }
        }

        // 「淘汰」词条理论收益（100 / (100 − N) − 1）：通用额外增伤，作用于全部 5 个元素
        foreach (StatAffixContribution c in EliminationCalculator.CollectContributions(segments))
        {
            for (int e = 0; e < BasicFlatElements.Count; e++)
            {
                perElement[e].Add(c);
            }

            all.Add(c);
        }

        // 「你拥有 N 级烈焰充能」（2027-01-01）：光环文本「额外 +X% 火焰伤害」→ 仅火焰元素额外乘区。
        double chargedFlamesFireExtra = LegendaryAffixResolver.ResolveChargedFlamesExtraFirePercent(list);
        if (chargedFlamesFireExtra != 0)
        {
            var chargedFlamesContrib = new StatAffixContribution("汇总", "烈焰充能", "光环技能", "火焰充能", "等级换算", "烈焰充能",
                $"你拥有 N 级烈焰充能：额外 {Signed(chargedFlamesFireExtra)}% 火焰伤害（仅火焰元素额外乘区）",
                StatAffixContributionKind.Extra, chargedFlamesFireExtra, 1, CustomLabel: "烈焰充能");
            perElement[BasicFlatElements.Fire].Add(chargedFlamesContrib);
            all.Add(chargedFlamesContrib);
        }

        // 「如果装备了鞋子，额外 N% 伤害和召唤物伤害」（2027-01-01）：装备鞋子时计入额外伤害（全部元素）。
        double bootsEquippedExtraForHit = LegendaryAffixResolver.ResolveBootsDamageExtraPercent(list);
        if (bootsEquippedExtraForHit != 0)
        {
            var bootsContrib = new StatAffixContribution("汇总", "装备鞋子", "传奇装备", "鞋子", "已装备", "装备鞋子增伤",
                $"如果装备了鞋子，额外 {Signed(bootsEquippedExtraForHit)}% 伤害和召唤物伤害（角色侧计入额外伤害）",
                StatAffixContributionKind.Extra, bootsEquippedExtraForHit, 1, CustomLabel: "装备鞋子");
            for (int e = 0; e < BasicFlatElements.Count; e++)
            {
                perElement[e].Add(bootsContrib);
            }

            all.Add(bootsContrib);
        }

        // 「击中敌人时，触发 N 级狂猛战吼」（2027-01-01，默认常驻满层）：挥斩技能额外增伤（全部元素）。
        if (selectedSkill is not null && selectedSkill.HasTag("挥斩"))
        {
            LegendaryAffixResolver.WarcryExtra warcry = LegendaryAffixResolver.ResolveWarcry(list);
            if (warcry.HitExtraPercent > 0)
            {
                var warcryContrib = new StatAffixContribution("汇总", "狂猛战吼", "常驻战吼", $"Lv.{warcry.Level:0}", "上限 8 层", "狂猛战吼",
                    $"触发 {warcry.Level:0} 级狂猛战吼（常驻满层 8 层）：每影响一个敌人额外 +X% 挥斩技能伤害 × 8 层 = 额外 +{Signed(warcry.HitExtraPercent)}%",
                    StatAffixContributionKind.Extra, warcry.HitExtraPercent, 1, CustomLabel: "狂猛战吼");
                for (int e = 0; e < BasicFlatElements.Count; e++)
                {
                    perElement[e].Add(warcryContrib);
                }

                all.Add(warcryContrib);
            }
        }

        // 法术迸发（2027-01-01 技能模式改版）：旧「迸发理论收益（触发次数 × 层数 × 专有增伤乘区）」全局额外增伤已删除；
        // 现在仅法术技能「技能模式 = 迸发」时由 DpsCalculator 以 每秒迸发触发次数 替代施法速度并乘入 层数 × 专有增伤乘区。

        // 贯注 / 连携 / 地面伤害加深：同名相加后各为独立乘区，仅对应标签技能生效。
        if (selectedSkill is not null)
        {
            List<StatAffixContribution> taggedDeepenSources = CollectTaggedDeepenContributions(list, selectedSkill, comboPointTotal);
            foreach (IGrouping<string, StatAffixContribution> grp in taggedDeepenSources.GroupBy(c => c.CustomLabel ?? "伤害加深"))
            {
                double sum = grp.Sum(c => c.TotalValue);
                if (Math.Abs(sum) < 1e-9) continue;
                double factor = Math.Max(0.0, 1.0 + sum / 100.0);
                var summary = new StatAffixContribution(
                    "汇总", grp.Key, "独立乘区", $"{grp.Count()} 条词缀", $"合计 {Signed(sum)}%", grp.Key,
                    $"{grp.Key}独立乘区 ×{factor.ToString("0.##", CultureInfo.InvariantCulture)}（{grp.Count()} 条同名词缀相加 {Signed(sum)}%，仅对应标签技能生效）",
                    StatAffixContributionKind.Extra, sum, 1, CustomLabel: $"{grp.Key}乘区");
                for (int e = 0; e < BasicFlatElements.Count; e++) perElement[e].Add(summary);
                all.Add(summary);
            }
        }

        // 纠缠伤害加深：独立乘区，对单怪物可附着数量无关（数量只放大「每有 1 个激活纠缠」类词缀）；
        // 汇总成单条 Extra 贡献加入各元素乘区列表，确保同一独立乘区只叠乘一次（不逐条相乘）。
        if (isTangleSkill)
        {
            List<StatAffixContribution> deepenSources = CollectTangleDeepenContributions(list);
            double deepenSum = deepenSources.Sum(c => c.TotalValue);
            if (deepenSources.Count > 0 && Math.Abs(deepenSum) > 1e-9)
            {
                double deepenFactor = Math.Max(0.0, 1.0 + deepenSum / 100.0);
                var deepenSummary = new StatAffixContribution(
                    SourceTab: "汇总", SourceBadge: "独立乘区", ItemTitle: "纠缠伤害加深",
                    SlotLabel: $"{deepenSources.Count} 条加深词缀", TierBadge: $"合计 {Signed(deepenSum)}%",
                    AffixName: "纠缠伤害加深",
                    Text: $"纠缠伤害加深独立乘区 ×{deepenFactor.ToString("0.##", CultureInfo.InvariantCulture)}（{deepenSources.Count} 条加深词缀百分点相加 {Signed(deepenSum)}%，仅对纠缠技能生效）",
                    Kind: StatAffixContributionKind.Extra, Value: deepenSum, Multiplier: 1, CustomLabel: "纠缠伤害加深乘区");
                for (int e = 0; e < BasicFlatElements.Count; e++)
                {
                    perElement[e].Add(deepenSummary);
                }

                all.Add(deepenSummary);
            }
        }

        var factors = new double[BasicFlatElements.Count];
        for (int e = 0; e < factors.Length; e++)
        {
            factors[e] = ProductFactor(perElement[e]) * doubleFactor;
        }

        return new ExtraDamageFilterResult(factors, perElement, doubleChance, doubleFactor, all);
    }

    /// <summary>
    /// 「额外 …伤害」标签是否适用于当前技能与元素（<paramref name="elements"/> 按 BasicFlatElements 索引给出适用的元素）：
    /// 通用「伤害 / 击中伤害」全部适用；「攻击伤害」仅攻击技能、「法术伤害」仅法术技能；「物理 / 火焰 / 冰冷（冰霜）/ 闪电 / 腐蚀伤害」仅对应元素；
    /// 「元素伤害」适用于火 / 冰 / 电；「近战 / 投射物 / 范围 / 引导 / 直射…」等标签类伤害按所选技能的标签判断；
    /// 持续 / 点燃 / 凋零 / 创伤 / 恶化 / 异常等非击中伤害与召唤物 / 魔灵 / 智械 / 哨卫等归属伤害不适用；无法识别的标签保守不计入。
    /// </summary>
    public static bool ExtraDamageLabelApplies(string label, Skill? skill, bool isAttack, out bool[] elements, bool isTangleSkill = false)
    {
        bool[] mask = new bool[BasicFlatElements.Count];
        elements = mask;
        if (string.IsNullOrEmpty(label))
        {
            return false;
        }

        bool isSentrySkill = skill is not null && skill.HasTag("哨卫");
        if (label.Contains("受到", StringComparison.Ordinal)
            || label.Contains("召唤物", StringComparison.Ordinal)
            || label.Contains("魔灵", StringComparison.Ordinal)
            || label.Contains("智械", StringComparison.Ordinal)
            || label.Contains("幻影", StringComparison.Ordinal)
            || (label.Contains("哨卫", StringComparison.Ordinal) && !isSentrySkill)
            || label.Contains("宠物", StringComparison.Ordinal)
            || label.Contains("持续", StringComparison.Ordinal)
            || label.Contains("点燃", StringComparison.Ordinal)
            || label.Contains("凋零", StringComparison.Ordinal)
            || label.Contains("创伤", StringComparison.Ordinal)
            || label.Contains("恶化", StringComparison.Ordinal)
            || label.Contains("异常", StringComparison.Ordinal))
        {
            return false;
        }

        void SetAll()
        {
            for (int i = 0; i < mask.Length; i++)
            {
                mask[i] = true;
            }
        }

        void Set(params int[] indexes)
        {
            foreach (int i in indexes)
            {
                mask[i] = true;
            }
        }

        switch (label)
        {
            case "伤害":
            case "击中伤害":
                SetAll();
                return true;
            case "攻击伤害":
                if (!isAttack) return false;
                SetAll();
                return true;
            case "法术伤害":
                if (isAttack) return false;
                SetAll();
                return true;
            case "法术元素伤害":
                if (isAttack) return false;
                Set(BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning);
                return true;
            case "法术物理伤害":
                if (isAttack) return false;
                Set(BasicFlatElements.Physical);
                return true;
            case "法术火焰伤害":
                if (isAttack) return false;
                Set(BasicFlatElements.Fire);
                return true;
            case "法术冰冷伤害":
            case "法术冰霜伤害":
                if (isAttack) return false;
                Set(BasicFlatElements.Cold);
                return true;
            case "法术闪电伤害":
                if (isAttack) return false;
                Set(BasicFlatElements.Lightning);
                return true;
            case "法术腐蚀伤害":
                if (isAttack) return false;
                Set(BasicFlatElements.Erosion);
                return true;
            case "元素伤害":
                Set(BasicFlatElements.Fire, BasicFlatElements.Cold, BasicFlatElements.Lightning);
                return true;
            case "物理伤害":
                Set(BasicFlatElements.Physical);
                return true;
            case "火焰伤害":
                Set(BasicFlatElements.Fire);
                return true;
            case "冰冷伤害":
            case "冰霜伤害":
                Set(BasicFlatElements.Cold);
                return true;
            case "闪电伤害":
                Set(BasicFlatElements.Lightning);
                return true;
            case "腐蚀伤害":
                Set(BasicFlatElements.Erosion);
                return true;
            case "主手武器伤害":
                if (!isAttack) return false;
                SetAll();
                return true;
        }

        // 标签类伤害（近战伤害 / 投射物伤害 / 范围伤害 / 引导技能伤害 / 直射伤害 …）：所选技能带有对应标签时适用（全部元素）
        if (skill is not null)
        {
            string tag = label.EndsWith("技能伤害", StringComparison.Ordinal)
                ? label[..^"技能伤害".Length]
                : label.EndsWith("伤害", StringComparison.Ordinal) ? label[..^"伤害".Length] : string.Empty;
            if (tag.Length > 0 && (skill.HasTag(tag) || (isTangleSkill && tag == TangleResolver.TangleTag)))
            {
                SetAll();
                return true;
            }
        }

        return false;
    }

    // ==================== 文本匹配器与正则 ====================

    // 全部正则静态缓存一次，绝不在分句/匹配循环里 new Regex（尤其禁止循环内 RegexOptions.Compiled）
    private static readonly Regex MoveSpeedRegex = BuildPercentRegex("移动速度");
    private static readonly Regex SkillRangeRegex = BuildPercentRegex("技能范围");
    private static readonly Regex ArmorRegex = BuildArmorRegex();
    private static readonly Regex EvasionRegex = BuildEvasionRegex();
    private static readonly Regex GeneralDamageReductionRegex = BuildPercentRegex("受到的伤害");
    private static readonly Regex HitDamageReductionRegex = BuildPercentRegex(HitTakenLabel);
    private static readonly Regex DotDamageReductionRegex = BuildPercentRegex("受到的持续伤害");
    private static readonly Regex SpellDamageRegex = BuildPercentRegex("法术伤害");
    private static readonly Regex AttackDamageRegex = BuildPercentRegex("攻击伤害");
    private static readonly Regex WitherDamageRegex = BuildDamageRowRegex("凋零伤害", "凋零");
    private static readonly Regex IgniteDamageRegex = BuildDamageRowRegex("点燃伤害", "点燃");
    private static readonly Regex TraumaDamageRegex = BuildDamageRowRegex("创伤伤害", "创伤");
    private static readonly Regex GeneralDamagePercentRegex = BuildPercentRegex("伤害");
    private static readonly Regex ExtraDamageBonusRegex = BuildExtraDamageBonusRegex();

    /// <summary>「纠缠伤害加深」自定义分组标签与正则（后缀「加深」不匹配通用伤害正则，需单独识别）。</summary>
    public const string TangleDeepenCustomLabel = "纠缠伤害加深";
    private static readonly Regex TangleDeepenRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>纠缠伤害加深)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex TaggedDeepenRegex = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>贯注|关注|连携|地面)伤害加深(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>收集「贯注 / 连携 / 地面伤害加深」来源（仅对应技能标签生效；同名词缀相加）。</summary>
    public static List<StatAffixContribution> CollectTaggedDeepenContributions(BuildAffixList? list, Skill? selectedSkill, double comboPointTotal = 0)
    {
        var result = new List<StatAffixContribution>();
        if (list is null || selectedSkill is null) return result;
        SegmentItem[] segments = MaterializeSegments(list);
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment)) continue;
            foreach (Match m in TaggedDeepenRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵")) continue;
                // 第七批（2027-01-01）连携点口径：新增「连携点」行后，条件词缀「若最近释放的连携终结技至少消耗了 N 点连携点」
                // 仅当连携点行总值 ≥ N 时生效。
                if (item.Segment.Contains("连携终结技至少消耗了", StringComparison.Ordinal))
                {
                    Match need = Regex.Match(item.Segment, @"至少消耗了\s*(?<n>\d+)\s*点连携点");
                    if (need.Success
                        && int.TryParse(need.Groups["n"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int required)
                        && comboPointTotal + 1e-9 < required)
                    {
                        continue;
                    }
                }
                string rawLabel = m.Groups["label"].Value;
                string tag = rawLabel == "关注" ? "贯注" : rawLabel;
                if (!selectedSkill.HasTag(tag)) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Percent, value) with { CustomLabel = $"{tag}伤害加深" });
            }
        }
        return result;
    }

    /// <summary>
    /// 收集词缀列表中全部「+N% 纠缠伤害加深」来源贡献（区间取上限、天赋按点数放大、排除召唤物/魔灵）。
    /// 返回项 <see cref="StatAffixContribution.Kind"/> 为 <see cref="StatAffixContributionKind.Percent"/>、
    /// <see cref="StatAffixContribution.CustomLabel"/> 为「纠缠伤害加深」，供明细按同一分组求和展示与逐条展开；
    /// 乘区计算处将各来源 <see cref="StatAffixContribution.TotalValue"/> 相加后只乘一次 (1 + 合计%÷100)。
    /// </summary>
    public static List<StatAffixContribution> CollectTangleDeepenContributions(BuildAffixList list)
    {
        var result = new List<StatAffixContribution>();
        if (list is null) return result;

        SegmentItem[] segments = MaterializeSegments(list);
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment)) continue;
            foreach (Match m in TangleDeepenRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵")) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Percent, value) with { CustomLabel = TangleDeepenCustomLabel });
            }
        }

        return result;
    }
    private static readonly Regex CastSpeedPercentRegex = BuildPercentRegex("(?:额外)?" + CastSpeedLabel);

    // 「其他」分组：仅匹配通用标签（前后不得紧邻汉字，以排除「坚固魔力封印补偿」「战吼技能冷却回复速度」「地面技能持续时间」等专属词缀）
    private static readonly Regex AuraEffectRegex = BuildGenericOtherPercentRegex("光环效果");
    private static readonly Regex ManaSealCompensationRegex = BuildGenericOtherPercentRegex("魔力封印补偿");
    private static readonly Regex SkillEffectDurationRegex = BuildGenericOtherPercentRegex("技能效果持续时间");
    private static readonly Regex CooldownRecoverySpeedRegex = BuildGenericOtherPercentRegex("冷却回复速度");
    private static readonly Regex TaggedCooldownRecoveryRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\s*(?<tag>位移|回复)技能冷却回复速度(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex DivineGiftCooldownRecoverySpeedRegex = BuildGenericOtherPercentRegex("神赐冷却回复速度");
    private static readonly Regex ProjectileCountRegex = BuildGenericOtherCountRegex("投射物数量");
    private static readonly Regex AuraEffectCapRegex = BuildOtherCapRegex("光环效果");
    private static readonly Regex ManaSealCompensationCapRegex = BuildOtherCapRegex("魔力封印补偿");
    private static readonly Regex SkillEffectDurationCapRegex = BuildOtherCapRegex("技能效果持续时间");
    private static readonly Regex CooldownRecoverySpeedCapRegex = BuildOtherCapRegex("冷却回复速度");
    private static readonly Regex DivineGiftCooldownRecoverySpeedCapRegex = BuildOtherCapRegex("神赐冷却回复速度");
    private static readonly Regex ProjectileCapPattern = new(
        @"投射物数量(?:上限为|固定为)\s*(?<cap>\d+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex FrostbiteEffectRegex = BuildGenericOtherPercentRegex("冰结效果");
    private static readonly Regex FrostbiteEffectCapRegex = BuildOtherCapRegex("冰结效果");
    private static readonly Regex FrostbiteValueGainRegex = BuildGenericOtherCountRegex("冰结值上限");
    private static readonly Regex ParalysisEffectRegex = BuildGenericOtherPercentRegex("麻痹效果");
    private static readonly Regex ParalysisEffectCapRegex = BuildOtherCapRegex("麻痹效果");
    private static readonly Regex WarcryCooldownRecoverySpeedRegex = BuildGenericOtherPercentRegex("战吼技能冷却回复速度");
    private static readonly Regex WarcryEffectRegex = BuildGenericOtherPercentRegex("战吼技能的效果");
    private static readonly Regex WarcryMinEnemyCountRegex = BuildGenericOtherCountRegex("战吼至少影响的敌人数量");
    private static readonly Regex WarcryCapDoubleRegex = new(
        @"战吼技能的影响上限变为\s*2\s*倍",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex FrostbiteBreakthroughPattern = new(
        @"冰结值可以突破最大上限\s*[，,]?\s*最高\s*(?<cap>\d+(?:\.\d+)?)\s*点",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex SkillBaseProjectilePattern = new(
        @"(?:基础发射|基础分叉出|每波基础发射|连续发射|基础向)\s*(?<n>\d+|[一二两三四五六七八九十])\s*(?:个|名)?(?:目标)?(?:发射)?(?:的)?投射物",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex SkillFixedProjectilePattern = new(
        @"投射物数量固定为\s*(?<n>\d+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>技能自身无条件加成行，如「该技能 +2 投射物数量」「该技能 +14 投射物数量」。</summary>
    private static readonly Regex SkillIntrinsicProjectilePattern = new(
        @"^\s*该技能\s*[+＋]\s*(?<n>\d+)\s*投射物数量\s*[。；;]?\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>技能声明投射物数量不受加成影响：如「该技能发射的投射物不受投射物数量加成影响」「该技能投射物数量不受加成影响」「投射物数量不会增加」。</summary>
    private static readonly Regex SkillNoProjectileBonusPattern = new(
        @"(?:投射物|投射物数量)不受(?:投射物数量)?加成影响|投射物数量不会增加",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Regex MatcherRegexFor(CalcAffixStatRow row)
    {
        return row switch
        {
            CalcAffixStatRow.MoveSpeed => MoveSpeedRegex,
            CalcAffixStatRow.SkillRange => SkillRangeRegex,
            CalcAffixStatRow.Armor => ArmorRegex,
            CalcAffixStatRow.Evasion => EvasionRegex,
            CalcAffixStatRow.DamageReduction => GeneralDamageReductionRegex,
            CalcAffixStatRow.HitDamageReduction => HitDamageReductionRegex,
            CalcAffixStatRow.DotDamageReduction => DotDamageReductionRegex,
            CalcAffixStatRow.SpellDamage => SpellDamageRegex,
            CalcAffixStatRow.AttackDamage => AttackDamageRegex,
            CalcAffixStatRow.WitherDamage => WitherDamageRegex,
            CalcAffixStatRow.IgniteDamage => IgniteDamageRegex,
            CalcAffixStatRow.TraumaDamage => TraumaDamageRegex,
            CalcAffixStatRow.DamageBonus or CalcAffixStatRow.CoreOutput => GeneralDamagePercentRegex,
            CalcAffixStatRow.ExtraDamageBonus => ExtraDamageBonusRegex,
            CalcAffixStatRow.DoubleDamageChance => DoubleChancePattern,
            CalcAffixStatRow.CastSpeedBonus or CalcAffixStatRow.ExtraCastSpeedBonus or CalcAffixStatRow.CastsPerSecond
                => CastSpeedPercentRegex,
            CalcAffixStatRow.AttackSpeed => AttackSpeedPercentRegex,
            CalcAffixStatRow.AttackCritChance => AttackCritValuePattern,
            CalcAffixStatRow.AttackCritDamage => AttackCritDamagePattern,
            CalcAffixStatRow.AuraEffect => AuraEffectRegex,
            CalcAffixStatRow.ManaSealCompensation => ManaSealCompensationRegex,
            CalcAffixStatRow.SkillEffectDuration => SkillEffectDurationRegex,
            CalcAffixStatRow.CooldownRecoverySpeed => CooldownRecoverySpeedRegex,
            CalcAffixStatRow.DivineGiftCooldownRecoverySpeed => DivineGiftCooldownRecoverySpeedRegex,
            CalcAffixStatRow.ProjectileCount => ProjectileCountRegex,
            CalcAffixStatRow.ProjectileSpeed => ProjectileSpeedRegex,
            CalcAffixStatRow.ProjectilePenetration => ProjectilePenetrationRegex,
            CalcAffixStatRow.ProjectileBounce => ProjectileBounceRegex,
            CalcAffixStatRow.FrostbiteEffect => FrostbiteEffectRegex,
            CalcAffixStatRow.FrostbiteValue => FrostbiteValueGainRegex,
            CalcAffixStatRow.ParalysisEffect => ParalysisEffectRegex,
            CalcAffixStatRow.WarcryCooldownRecoverySpeed => WarcryCooldownRecoverySpeedRegex,
            CalcAffixStatRow.WarcryEffect => WarcryEffectRegex,
            CalcAffixStatRow.WarcryMinEnemyCount => WarcryMinEnemyCountRegex,
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "该行不使用通用匹配正则。"),
        };
    }

    // 廉价字面量预筛：全部候选正则的必要条件（不含目标字面量时分句绝不可能命中正则）
    private static bool HasMoveSpeedText(string s) => s.Contains("移动速度", StringComparison.Ordinal);
    private static bool HasSkillRangeText(string s) => s.Contains("技能范围", StringComparison.Ordinal);
    private static bool HasArmorText(string s) => s.Contains("护甲", StringComparison.Ordinal) || s.Contains("防御值", StringComparison.Ordinal);
    private static bool HasEvasionText(string s) => s.Contains("闪避", StringComparison.Ordinal) || s.Contains("防御值", StringComparison.Ordinal);
    private static bool HasCastSpeedText(string s) => s.Contains("施法速度", StringComparison.Ordinal);
    private static bool HasSpellDamageText(string s) => s.Contains("法术伤害", StringComparison.Ordinal);
    private static bool HasAttackDamageText(string s) => s.Contains("攻击伤害", StringComparison.Ordinal);
    private static bool HasWitherText(string s) => s.Contains("凋零", StringComparison.Ordinal);
    private static bool HasIgniteText(string s) => s.Contains("点燃", StringComparison.Ordinal);
    private static bool HasTraumaText(string s) => s.Contains("创伤", StringComparison.Ordinal);
    private static bool HasPercentDamageText(string s)
        => s.Contains('%') && s.Contains("伤害", StringComparison.Ordinal);
    private static bool HasAuraEffectText(string s) => s.Contains("光环效果", StringComparison.Ordinal);
    private static bool HasManaSealCompensationText(string s) => s.Contains("魔力封印补偿", StringComparison.Ordinal);
    private static bool HasSkillEffectDurationText(string s) => s.Contains("技能效果持续时间", StringComparison.Ordinal);
    private static bool HasCooldownRecoverySpeedText(string s) => s.Contains("冷却回复速度", StringComparison.Ordinal);
    private static bool HasDivineGiftCooldownRecoverySpeedText(string s) => s.Contains("神赐冷却回复速度", StringComparison.Ordinal);
    private static bool HasProjectileCountText(string s) => s.Contains("投射物数量", StringComparison.Ordinal);
    private static bool HasFrostbiteEffectText(string s) => s.Contains("冰结效果", StringComparison.Ordinal);
    private static bool HasFrostbiteValueText(string s) => s.Contains("冰结值上限", StringComparison.Ordinal);
    private static bool HasParalysisEffectText(string s) => s.Contains("麻痹效果", StringComparison.Ordinal);
    private static bool HasWarcryCooldownRecoverySpeedText(string s) => s.Contains("战吼技能冷却回复速度", StringComparison.Ordinal);
    private static bool HasWarcryEffectText(string s) => s.Contains("战吼技能的效果", StringComparison.Ordinal);
    private static bool HasWarcryMinEnemyCountText(string s) => s.Contains("战吼至少影响的敌人数量", StringComparison.Ordinal);

    private const string CastSpeedLabel = @"(?:攻击[与和]施法速度|施法速度)";

    private const string HitTakenLabel =
        @"受到的(?:物理|元素|火焰|冰冷|冰霜|闪电|腐蚀|攻击|法术|击中)(?:[与和、](?:物理|元素|火焰|冰冷|冰霜|闪电|腐蚀|攻击|法术|击中))*伤害";

    private static Regex BuildPercentRegex(string label)
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>" + label + @")(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>通用标签百分比正则：数字在前、标签在后，且标签前后均不得紧邻汉字（排除所有专属前缀 / 后缀词缀）。</summary>
    internal static Regex BuildGenericOtherPercentRegex(string label)
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<![\u4e00-\u9fff])(?<label>" + label + @")(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>通用标签固定值正则（不含 %，如「+2 投射物数量」）。</summary>
    private static Regex BuildGenericOtherCountRegex(string label)
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<![\u4e00-\u9fff])(?<label>" + label + @")(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>数据中「标签上限为 N%」形式的封顶声明。</summary>
    private static Regex BuildOtherCapRegex(string label)
        => new(@"(?<![\u4e00-\u9fff])" + label + @"上限为\s*(?<cap>\d+(?:\.\d+)?)\s*%?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 额外伤害加成同时收录「额外 …% 伤害」与「额外 …% 法术/攻击/腐蚀/元素等伤害」（排除暴击伤害由匹配器负责）
    private static Regex BuildExtraDamageBonusRegex()
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>[\u4e00-\u9fff]*伤害)(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>条件额外增伤：「对被诅咒敌人的伤害额外 +30%」「对被诅咒的敌人造成伤害额外 +N%」「+(80-100)% 对点燃的敌人造成的伤害」等。</summary>
    private static readonly Regex ConditionalExtraDamageRegex = new(
        @"(?:(?<label>对(?:点燃|创伤|凋零|冰结|被诅咒)的?(?:敌人|目标)(?:造成的)?的?伤害)\s*(?:额外)?\s*\+?\s*" + NumAlternation + @"\s*%)|" +
        @"(?:(?<extra>额外\s*)?\+?\s*" + NumAlternation + @"\s*%\s*(?<label2>对(?:点燃|创伤|凋零|冰结|被诅咒)的?(?:敌人|目标)(?:造成的)?的?伤害)(?![\u4e00-\u9fff]))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static List<StatAffixContribution> CollectConditionalExtraDamage(
        SegmentItem[] segments, StatusConfig? statuses, bool hasCurseSource)
    {
        var result = new List<StatAffixContribution>();
        StatusConfig cfg = statuses ?? StatusConfig.None;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("对", StringComparison.Ordinal)
                || !item.Segment.Contains("伤害", StringComparison.Ordinal)) continue;
            foreach (Match m in ConditionalExtraDamageRegex.Matches(item.Segment))
            {
                string label = m.Groups["label"].Success ? m.Groups["label"].Value : m.Groups["label2"].Value;
                bool active = label switch
                {
                    var s when s.Contains("点燃") => cfg.MonsterIgnited,
                    var s when s.Contains("创伤") => cfg.MonsterTrauma,
                    var s when s.Contains("凋零") => cfg.MonsterWithered,
                    var s when s.Contains("冰结") => cfg.MonsterFrozen,
                    var s when s.Contains("被诅咒") => hasCurseSource,
                    _ => false,
                };
                if (!active) continue;
                string numText = m.Groups["num"].Success ? m.Groups["num"].Value : m.Groups["hi"].Value;
                double value = ParseRangeUpper(numText);
                if (value == 0) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Extra, value) with { CustomLabel = label });
            }
        }

        return result;
    }

    private static List<StatAffixContribution> CollectTaggedCooldownRecovery(
        SegmentItem[] segments, Skill? selectedSkill)
    {
        var result = new List<StatAffixContribution>();
        if (selectedSkill is null) return result;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("冷却回复速度", StringComparison.Ordinal)) continue;
            foreach (Match m in TaggedCooldownRecoveryRegex.Matches(item.Segment))
            {
                string tag = m.Groups["tag"].Value;
                if (!selectedSkill.HasTag(tag)) continue;
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                bool isExtra = m.Groups["extra"].Success || IsExtraMatch(item.Segment, m);
                result.Add(CreateContribution(item,
                    isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                    with { CustomLabel = $"{tag}技能冷却回复速度" });
            }
        }
        return result;
    }

    // 「+N% XX技能范围」：按所选技能的 tag 过滤（如「火焰技能范围」只对带「火焰」tag 的技能生效），视为该技能类型专用的技能范围词缀。
    private static readonly Regex TaggedSkillRangePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<tag>[\u4e00-\u9fff]{1,4})技能范围(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+N% 幻影索敌范围」：视为幻影技能（「影袭」tag）专用的技能范围词缀。
    private static readonly Regex PhantomSkillRangePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*幻影索敌范围(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static List<StatAffixContribution> CollectTaggedSkillRangeContributions(
        SegmentItem[] segments, Skill? selectedSkill)
    {
        var result = new List<StatAffixContribution>();
        if (selectedSkill is null) return result;
        foreach (SegmentItem item in segments)
        {
            string segment = item.Segment;
            if (segment.Contains("技能范围", StringComparison.Ordinal))
            {
                foreach (Match m in TaggedSkillRangePattern.Matches(segment))
                {
                    string tag = m.Groups["tag"].Value;
                    string normalized = tag == "冰霜" ? "冰冷" : tag;
                    if (!selectedSkill.HasTag(normalized)) continue;
                    if (!TryGetSignedValue(segment, m, out double value) || value == 0) continue;
                    if (IsConditionalClauseBefore(segment, m.Index)) continue;
                    bool isExtra = IsExtraMatch(segment, m);
                    result.Add(CreateContribution(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                        with { CustomLabel = $"{tag}技能范围" });
                }
            }

            if (segment.Contains("幻影索敌范围", StringComparison.Ordinal) && selectedSkill.HasTag("影袭"))
            {
                foreach (Match m in PhantomSkillRangePattern.Matches(segment))
                {
                    if (!TryGetSignedValue(segment, m, out double value) || value == 0) continue;
                    if (IsConditionalClauseBefore(segment, m.Index)) continue;
                    bool isExtra = IsExtraMatch(segment, m);
                    result.Add(CreateContribution(item,
                        isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                        with { CustomLabel = "幻影索敌范围" });
                }
            }
        }
        return result;
    }

    // 「每 N% 攻击格挡，+X% 暴击值和暴击伤害」：按计算页格挡行的攻击格挡率折算层数（向下取整）。
    private static readonly Regex BlockCritConversionRegex = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*%\s*攻击格挡\s*[，,]\s*(?:(?<outer>[+-])\s*)?(?<val>\d+(?:\.\d+)?)\s*%\s*暴击值和暴击伤害",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每 N% 攻击或法术格挡，+X% 攻击速度和移动速度」：攻击格挡率 + 法术格挡率之和折算层数。
    private static readonly Regex BlockSpeedConversionRegex = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*%\s*攻击或法术格挡\s*[，,]\s*(?:(?<outer>[+-])\s*)?(?<val>\d+(?:\.\d+)?)\s*%\s*攻击速度和移动速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「每 N% 法术格挡，+X% 施法速度和技能范围」：按计算页格挡行的法术格挡率折算层数。
    private static readonly Regex BlockCastRangeConversionRegex = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*%\s*法术格挡\s*[，,]\s*(?:(?<outer>[+-])\s*)?(?<val>\d+(?:\.\d+)?)\s*%\s*施法速度和技能范围",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Dictionary<CalcAffixStatRow, List<StatAffixContribution>> CollectBlockConversionContributions(
        SegmentItem[] segments, BlockStats? block)
    {
        var map = new Dictionary<CalcAffixStatRow, List<StatAffixContribution>>();
        if (block is null) return map;

        void Add(CalcAffixStatRow row, SegmentItem item, double value, string label)
        {
            if (value == 0) return;
            if (!map.TryGetValue(row, out List<StatAffixContribution>? list))
            {
                list = new List<StatAffixContribution>();
                map[row] = list;
            }

            list.Add(CreateContribution(item, StatAffixContributionKind.Percent, value) with { CustomLabel = label });
        }

        foreach (SegmentItem item in segments)
        {
            string segment = item.Segment;
            if (!segment.Contains("格挡", StringComparison.Ordinal) || !segment.Contains("每", StringComparison.Ordinal)) continue;

            foreach (Match m in BlockCritConversionRegex.Matches(segment))
            {
                if (!double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                    || !double.TryParse(m.Groups["val"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double per)
                    || step <= 0 || per == 0) continue;
                bool negative = m.Groups["outer"].Value == "-";
                double stacks = Math.Floor(Math.Max(0, block.AttackBlockChancePercent) / step);
                double gain = stacks * (negative ? -per : per);
                Add(CalcAffixStatRow.AttackCritChance, item, gain, "每 N% 攻击格挡 → 暴击值");
                Add(CalcAffixStatRow.SpellCritChance, item, gain, "每 N% 攻击格挡 → 暴击值");
                Add(CalcAffixStatRow.AttackCritDamage, item, gain, "每 N% 攻击格挡 → 暴击伤害");
                Add(CalcAffixStatRow.SpellCritDamage, item, gain, "每 N% 攻击格挡 → 暴击伤害");
            }

            foreach (Match m in BlockSpeedConversionRegex.Matches(segment))
            {
                if (!double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                    || !double.TryParse(m.Groups["val"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double per)
                    || step <= 0 || per == 0) continue;
                bool negative = m.Groups["outer"].Value == "-";
                double total = Math.Max(0, block.AttackBlockChancePercent) + Math.Max(0, block.SpellBlockChancePercent);
                double stacks = Math.Floor(total / step);
                double gain = stacks * (negative ? -per : per);
                Add(CalcAffixStatRow.AttackSpeed, item, gain, "每 N% 攻击或法术格挡 → 攻击速度");
                Add(CalcAffixStatRow.MoveSpeed, item, gain, "每 N% 攻击或法术格挡 → 移动速度");
            }

            foreach (Match m in BlockCastRangeConversionRegex.Matches(segment))
            {
                if (!double.TryParse(m.Groups["step"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double step)
                    || !double.TryParse(m.Groups["val"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double per)
                    || step <= 0 || per == 0) continue;
                bool negative = m.Groups["outer"].Value == "-";
                double stacks = Math.Floor(Math.Max(0, block.SpellBlockChancePercent) / step);
                double gain = stacks * (negative ? -per : per);
                Add(CalcAffixStatRow.CastsPerSecond, item, gain, "每 N% 法术格挡 → 施法速度");
                Add(CalcAffixStatRow.SkillRange, item, gain, "每 N% 法术格挡 → 技能范围");
            }
        }

        return map;
    }

    private static double ParseRangeUpper(string token)
    {
        string s = token.Trim();
        if (s.StartsWith('(') && s.EndsWith(')')) s = s[1..^1];
        string[] parts = s.Split(new[] { '-', '–', '~', '—' });
        string last = parts[^1].Trim();
        return double.TryParse(last, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? Math.Abs(v) : 0;
    }

    private static readonly Regex DoubleChancePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>几率造成双倍伤害|双倍伤害几率)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Regex BuildArmorRegex()
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>(?:该装备)?护甲值|(?:点)?(?:护甲和闪避值|护甲与闪避值)|防御值)(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static Regex BuildEvasionRegex()
        => new(@"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>(?:该装备)?闪避值|(?:点)?(?:护甲和闪避值|护甲与闪避值)|防御值)(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex StrengthDoubleChanceRegex = new(
        @"每\s*(?<step>\d+)\s*点力量\s*[，,]?\s*\+?\(?\s*(?<pctLo>\d+(?:\.\d+)?)(?:\s*[-~–—]\s*(?<pctHi>\d+(?:\.\d+)?))?\s*\)?\s*%\s*几率造成双倍伤害[^\n]*?上限\s*\+?\(?\s*(?<capLo>\d+(?:\.\d+)?)(?:\s*[-~–—]\s*(?<capHi>\d+(?:\.\d+)?))?\s*\)?\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AilmentChanceConversionRegex = new(
        @"每拥有\s*\+?2\s*%\s*点燃[、,，]\s*凋零[、,，]\s*创伤几率",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex ChannelSkillSpeedRegex = new(
        @"(?<extra>额外\s*)?(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*%\)?\s*(?<skillType>引导|位移)技能攻击[与和]施法速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static List<StatAffixContribution> CollectChannelSkillSpeedContributions(SegmentItem[] segments, Skill? selectedSkill)
    {
        var result = new List<StatAffixContribution>();
        if (selectedSkill is null) return result;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("技能攻击与施法速度", StringComparison.Ordinal)) continue;
            foreach (Match m in ChannelSkillSpeedRegex.Matches(item.Segment))
            {
                string skillType = m.Groups["skillType"].Value;
                if (!selectedSkill.HasTag(skillType)) continue;
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                bool isExtra = m.Groups["extra"].Success || IsExtraMatch(item.Segment, m);
                result.Add(CreateContribution(item,
                    isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                    with { CustomLabel = $"{skillType}技能攻击与施法速度" });
            }
        }
        return result;
    }

    /// <summary>「+N% 近战攻击速度」（光环被动·精密 狂猛）：仅所选技能带「近战」标签时计入攻击速度行（不影响施法速度）。</summary>
    private static List<StatAffixContribution> CollectMeleeAttackSpeedContributions(SegmentItem[] segments, Skill? selectedSkill)
    {
        var result = new List<StatAffixContribution>();
        if (selectedSkill is null || !selectedSkill.HasTag("近战")) return result;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("近战攻击速度", StringComparison.Ordinal)) continue;
            foreach (Match m in MeleeAttackSpeedRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵")) continue;
                bool isExtra = IsExtraMatch(item.Segment, m);
                result.Add(CreateContribution(item,
                    isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value)
                    with { CustomLabel = "近战攻击速度" });
            }
        }

        return result;
    }

    private static readonly Regex DexEvasionConversionRegex = new(
        @"每\s*(?<step>\d+(?:\.\d+)?)\s*点敏捷\s*[，,]?\s*\+?\s*(?<gain>\d+(?:\.\d+)?)\s*%\s*闪避",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex AttributePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>(?:(?:力量|敏捷|智慧)(?:[与和、,，](?:力量|敏捷|智慧))*|全属性))(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CritValuePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*点?(?<label>(?:火焰|冰冷|闪电|腐蚀)?法术暴击值|攻击暴击值和暴击伤害|暴击值和暴击伤害|攻击[与和]法术暴击值|暴击值)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「技能范围的增加和减少的 N% 同样作用于投射物速度」（2027-01-01）：技能范围普通提高% × N% → 投射物速度普通提高%。
    private static readonly Regex SkillRangeToProjectileSpeedPattern = new(
        @"技能范围的增加和减少的\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*同样作用于投射物速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「未拥有屏障时，额外 -N% 护甲」（2027-01-01）：未拥有屏障时额外护甲乘区。
    private static readonly Regex UnbarrieredArmorPattern = new(
        @"未拥有屏障时[，,]?\s*额外\s*(?<v>[+-]?\d+(?:\.\d+)?)\s*%\s*护甲",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+(30-50)% 地面技能持续时间」（2027-01-01）：与「技能效果持续时间」加算。
    private static readonly Regex GroundSkillDurationPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*地面技能持续时间",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+(45-50)% 你和周围友军移动速度」（2027-01-01）：角色自身移动速度普通提高（与通用「N% 移动速度」同一行结算）。
    private static readonly Regex AllyMoveSpeedPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*(?<label>你和周围友军移动速度)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「至少拥有 N 点闪避值时，暴击值增加 M」（2027-01-01）：闪避值达标时固定暴击值加到法术与攻击暴击值。
    private static readonly Regex EvasionThresholdCritValuePattern = new(
        @"至少拥有\s*(?:\(\s*(?<needLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<needHi>\d+(?:\.\d+)?)\s*\)|(?<need>\d+))\s*点闪避值时[，,]?\s*暴击值增加\s*(?<gain>\d+(?:\.\d+)?)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「+N% 哨卫技能暴击值」：仅所选技能带「哨卫」标签时计入（哨卫属性继承玩家）
    private static readonly Regex SentryCritValuePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*哨卫技能暴击值(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static readonly Regex CritDamagePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%?)\s*(?<label>法术暴击伤害|攻击暴击值和暴击伤害|暴击值和暴击伤害|攻击[与和]法术暴击伤害|暴击伤害)(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // 「XX技能暴击伤害」：如「+(19-29)% 物理技能暴击伤害」「+8% 哨卫技能暴击伤害」。
    // 口径（T-07 / R7）：只对拥有对应 tag 的技能生效，与技能实际造成的伤害类型无关；
    // 仅角色可用标签（物理 / 火焰 / 冰冷 / 闪电 / 腐蚀）才计入角色暴击伤害，哨卫 / 魔灵 / 智械等归属类标签不进角色乘区。
    private static readonly Regex TaggedCritDamagePattern = new(
        @"(?:(?<outer>[+-])\s*)?" + NumAlternation + @"\s*(?<pct>%)\s*(?<tag>[\u4e00-\u9fff]{1,4})技能暴击伤害(?![\u4e00-\u9fff])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「XX技能暴击伤害」中角色可用标签集合（哨卫 / 魔灵 / 智械等归属类标签不在其中）。</summary>
    private static readonly HashSet<string> TaggedCritDamageCharacterTags = new(StringComparer.Ordinal)
    {
        "物理", "火焰", "冰冷", "闪电", "腐蚀",
    };

    private static readonly char[] TaggedCritClauseSeparators = { '，', ',', '；', ';', '：', ':', '\n', '/', '／' };

    private static readonly string[] TaggedCritConditionCues =
    {
        "若", "如果", "每", "当", "周围", "范围", "生命健康", "最近", "触发", "期间", "至少", "敌人",
    };

    /// <summary>
    /// 标签限定暴击伤害是否适用于当前所选技能：
    /// 1) 标签归一化（冰霜 → 冰冷）后必须是角色可用标签（物理 / 火焰 / 冰冷 / 闪电 / 腐蚀），归属类标签一律排除；
    /// 2) 所选技能必须带该 tag（<see cref="Skill.HasTag"/>，只看 tags，与技能实际造成伤害类型无关）；
    /// 3) 仅进入与技能类型（攻击 / 法术）匹配的暴击伤害行，避免未选技能时跨行泄漏。
    /// </summary>
    private static bool TaggedCritDamageApplies(string rawTag, Skill? selectedSkill, bool isAttack)
    {
        if (selectedSkill is null)
        {
            return false;
        }

        string tag = rawTag == "冰霜" ? "冰冷" : rawTag;
        // 「哨卫技能暴击伤害」：仅所选技能带「哨卫」标签时计入（哨卫属性继承玩家，不再作为角色通用标签排除）。
        if (tag == "哨卫")
        {
            return OutputRowVisibility.IsAttackSkill(selectedSkill) == isAttack && selectedSkill.HasTag("哨卫");
        }

        if (!TaggedCritDamageCharacterTags.Contains(tag))
        {
            return false;
        }

        return OutputRowVisibility.IsAttackSkill(selectedSkill) == isAttack && selectedSkill.HasTag(tag);
    }

    /// <summary>
    /// 匹配位置是否处于条件分句（如「若敌人处于点燃状态时，+X% 物理技能暴击伤害」「每有 1 层…」）。
    /// 与 <see cref="DotDamageCalculator"/> 条件分句口径一致：按分隔符切句，命中位置之前（含所在分句）的任一分句带条件线索或以「时 / 后」结尾 → 视为条件，不计入常驻统计。
    /// </summary>
    /// <summary>匹配位置是否落在「每 N% 攻击格挡，+X% 暴击值和暴击伤害」整条转换文本内（该文本由格挡换算统一折算，不按常驻直接计入）。</summary>
    private static bool IsInsideBlockCritConversion(string segment, int index)
    {
        if (!segment.Contains("格挡", StringComparison.Ordinal)) return false;
        foreach (Match o in BlockCritConversionRegex.Matches(segment))
        {
            if (index >= o.Index && index < o.Index + o.Length) return true;
        }

        return false;
    }

    private static bool IsConditionalClauseBefore(string segment, int matchIndex)
    {
        int end = Math.Clamp(matchIndex, 0, segment.Length);
        string prefix = segment[..end];
        foreach (string raw in prefix.Split(TaggedCritClauseSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            string clause = raw.Trim();
            if (clause.Length == 0)
            {
                continue;
            }

            if (clause.EndsWith("时", StringComparison.Ordinal) || clause.EndsWith("后", StringComparison.Ordinal))
            {
                return true;
            }

            foreach (string cue in TaggedCritConditionCues)
            {
                if (clause.Contains(cue, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Regex BuildDamageRowRegex(string label, string baseKeyword)
        => new(
            @"(?:(?<outer>[+-])\s*)?(?:(?<baseLo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<baseHi>\d+(?:\.\d+)?)\s*基础" + baseKeyword + @"伤害|" + NumAlternation + @"\s*(?<pct>%)\s*(?<label>" + label + @"))(?![\u4e00-\u9fff])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    private static bool MatchMoveSpeed(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchSkillRange(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchCastSpeed(string segment, Match m, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchArmor(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (!TryGetSignedValue(segment, m, out value) || IsExcludedClause(segment, m, "召唤物", "魔灵"))
        {
            value = 0;
            return false;
        }

        string clause = ClauseAround(segment, m);
        if (clause.Contains("穿透", StringComparison.Ordinal)
            || clause.Contains("有效率", StringComparison.Ordinal)
            || clause.Contains("护甲减伤", StringComparison.Ordinal))
        {
            value = 0;
            return false;
        }

        isExtra = m.Groups["pct"].Value == "%" && IsExtraMatch(segment, m);
        return true;
    }

    private static bool MatchEvasion(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (!TryGetSignedValue(segment, m, out value) || IsExcludedClause(segment, m, "召唤物", "魔灵"))
        {
            value = 0;
            return false;
        }

        string clause = ClauseAround(segment, m);
        if (clause.Contains("上限", StringComparison.Ordinal) || clause.Contains("无法闪避", StringComparison.Ordinal))
        {
            value = 0;
            return false;
        }

        isExtra = m.Groups["pct"].Value == "%" && IsExtraMatch(segment, m);
        return true;
    }

    private static bool MatchExtraDamageBonus(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["label"].Value.Contains("暴击伤害", StringComparison.Ordinal))
        {
            return false;
        }

        // 双倍几率词缀由双倍几率独立乘区统一折算（上限 100%），避免在此重复计入
        if (m.Groups["label"].Value.Contains("双倍伤害", StringComparison.Ordinal))
        {
            return false;
        }

        // 「持续伤害」专属额外词缀（额外 +N% 持续伤害 / 火焰持续伤害等）由 DotDamageCalculator 单独收集（仅持续模式生效），
        // 不进入通用额外伤害加成，避免与持续伤害专属乘区重复或跨模式泄漏
        if (m.Groups["label"].Value.Contains("持续", StringComparison.Ordinal))
        {
            return false;
        }

        // 异常伤害 / 异常伤害加深由 DotDamageCalculator 单独收集（仅作用于创伤 / 点燃 / 凋零持续池，仅持续模式生效），
        // 不进入通用额外伤害乘区，避免直击模式误吃与重复计算。
        if (m.Groups["label"].Value.Contains("异常伤害", StringComparison.Ordinal))
        {
            return false;
        }

        // 承伤 / 减伤类词缀（「额外 -N% 受到的伤害」「被诅咒的敌人额外 +N% 受到的火焰伤害」）由减伤行 / 诅咒承伤乘区单独解析，
        // 不属于「额外伤害加成」：避免负向减伤词缀反向削减输出，也避免与诅咒承伤重复计算。
        if (m.Groups["label"].Value.Contains("受到", StringComparison.Ordinal))
        {
            return false;
        }

        // 「召唤物」可能出现在数字前（召唤物额外…）或数字后标签里（额外…召唤物伤害），按当前分句排除
        string clause = ClauseAround(segment, m);
        if (clause.Contains("召唤物", StringComparison.Ordinal) || clause.Contains("魔灵", StringComparison.Ordinal))
        {
            return false;
        }

        return MatchCommonPercent(segment, m, out value, out isExtra);
    }

    private static bool MatchLabeledPercent(string segment, Match m, string label, out double value, out bool isExtra)
        => MatchCommonPercent(segment, m, out value, out isExtra);

    private static bool MatchCommonPercent(string segment, Match m, out double value, out bool isExtra)
    {
        value = 0;
        isExtra = false;
        if (m.Groups["pct"].Value != "%" || !TryGetSignedValue(segment, m, out value) || IsExcludedClause(segment, m, "召唤物", "魔灵"))
        {
            value = 0;
            return false;
        }

        isExtra = IsExtraMatch(segment, m);
        return true;
    }

    private static double? MatchGeneralDamageReduction(string segment, Match m)
        => MatchReductionCommon(segment, m);

    private static double? MatchHitDamageReduction(string segment, Match m)
        => MatchReductionCommon(segment, m);

    private static double? MatchDotDamageReduction(string segment, Match m)
        => MatchReductionCommon(segment, m);

    private static double? MatchReductionCommon(string segment, Match m)
    {
        if (m.Groups["pct"].Value != "%")
        {
            return null;
        }

        if (!TryGetSignedValue(segment, m, out double raw) || raw >= 0)
        {
            return null; // 只收负向承伤（= 减伤），排除正向承伤增加
        }

        if (IsExcludedClause(segment, m, "敌人", "召唤物", "魔灵", "宠物", "转化", "转移"))
        {
            return null;
        }

        return -raw; // 转为正向减伤百分点
    }

    internal static bool TryGetSignedValue(string segment, Match match, out double value)
    {
        value = 0;
        string numText = match.Groups["num"].Success ? match.Groups["num"].Value : match.Groups["hi"].Value;
        string loText = match.Groups["lo"].Success ? match.Groups["lo"].Value : numText;
        bool hasExplicitSign = numText.StartsWith('+') || numText.StartsWith('-')
            || loText.StartsWith('+') || loText.StartsWith('-')
            || match.Groups["outer"].Success;

        if (!hasExplicitSign)
        {
            string before = segment[..match.Index].TrimEnd();
            int lastSep = LastSeparatorIndex(before);
            string clauseBefore = (lastSep >= 0 ? before[(lastSep + 1)..] : before).Trim();
            bool atLineOrClauseStart = clauseBefore.Length == 0;
            bool afterExtraKeyword = clauseBefore.EndsWith("额外", StringComparison.Ordinal);
            if (!atLineOrClauseStart && !afterExtraKeyword)
            {
                return false;
            }
        }

        string numberString = match.Groups["hi"].Success ? match.Groups["hi"].Value : numText;
        if (!double.TryParse(numberString, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            value = 0;
            return false;
        }

        if (match.Groups["outer"].Value == "-" && !numberString.StartsWith('-'))
        {
            value = -Math.Abs(value);
        }

        return true;
    }

    internal static bool IsExtraMatch(string segment, Match match)
        => ExtraKeywordMatcher.IsExtra(segment, match);

    /// <summary>只检查当前分句（逗号 / 分号 / 斜杠之前的片段）中的排除关键字，避免同一行其他分句误伤。</summary>
    internal static bool IsExcludedClause(string segment, Match match, params string[] keywords)
    {
        string clause = ClauseBefore(segment, match.Index);
        foreach (string kw in keywords)
        {
            if (clause.Contains(kw, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    internal static string ClauseBefore(string segment, int matchIndex)
    {
        string before = segment[..matchIndex];
        int sep = LastSeparatorIndex(before);
        return sep >= 0 ? before[(sep + 1)..] : before;
    }

    internal static string ClauseAround(string segment, Match match)
    {
        string before = ClauseBefore(segment, match.Index);
        string after = segment[(match.Index + match.Length)..];
        int endSep = after.IndexOfAny(ClauseEndSeparators);
        if (endSep >= 0)
        {
            after = after[..endSep];
        }

        return before + segment[match.Index..(match.Index + match.Length)] + after;
    }

    private static readonly char[] ClauseSeparators = { '，', ',', '；', ';', '\n' };
    private static readonly char[] ClauseEndSeparators = { '，', ',', '；', ';' };

    private static int LastSeparatorIndex(string text)
    {
        int best = -1;
        foreach (char c in ClauseSeparators)
        {
            int idx = text.LastIndexOf(c);
            if (idx > best) best = idx;
        }

        // 处理「 / 」复合分隔
        int slash = text.LastIndexOf(" / ", StringComparison.Ordinal);
        return slash > best ? slash + 2 : best;
    }

    private static double ParseDouble(string s)
        => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

    /// <summary>所选技能是否为指定攻击/法术类型的投射物技能（投射物暴击词缀按技能类型只并入对应暴击行，避免两行同时虚增）。</summary>
    private static bool IsProjectileSkillOfKind(Skill? skill, bool isAttack)
        => skill is not null
            && skill.HasTag("投射物")
            && OutputRowVisibility.IsAttackSkill(skill) == isAttack;

    /// <summary>
    /// 「其他 · 投射物速度」展示行：普通与额外乘区合并后的净增益%（(100+pct)×extraFactor−100）。
    /// 供枪系以外角色查看投射物速度收益，以及核心天赋「狂风」读取投射物速度加成转换额外投射物伤害。
    /// </summary>
    private static StatAffixResult CalcProjectileSpeedRow(SegmentItem[] segments, IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("投射物速度", StringComparison.Ordinal)) continue;
            foreach (Match m in ProjectileSpeedRegex.Matches(item.Segment))
            {
                if (!MatchGenericOtherStat(item.Segment, m, out double value, out bool isExtra) || value == 0) continue;
                contributions.Add(CreateContribution(item, isExtra ? StatAffixContributionKind.Extra : StatAffixContributionKind.Percent, value));
            }
        }

        if (additional is { Count: > 0 }) contributions.AddRange(additional);

        AccumulateKinds(contributions, out _, out double pct, out double extraFactor, out _);
        double net = (100 + pct) * extraFactor - 100;
        if (double.IsNaN(net) || double.IsInfinity(net)) net = 0;
        return new StatAffixResult(
            CalcAffixStatRow.ProjectileSpeed, "投射物速度", Signed(net) + "%", net, pct, net, extraFactor,
            "基础投射物速度", "100%", "投射物速度基础值视为 100%，行值显示净增益%",
            "普通提高合计", "通用「+N% 投射物速度」百分点相加（含天赋点数与光环放大后数值）", Signed(pct) + "%",
            "额外乘区", "额外投射物速度独立相乘", "×" + extraFactor.ToString("0.###", CultureInfo.InvariantCulture),
            "投射物速度净增益", "(100 + 普通%) × 额外乘区 − 100；投射物速度本身不直接加伤害，可由「狂风」等转换天赋转为增伤",
            "公式：投射物速度净增益% = (100 + 普通投射物速度提高%合计) × Π(1 + 额外投射物速度% ÷ 100) − 100。排除召唤物 / 被辅助技能专属 / 条件每点等文本。",
            "当前词缀列表中暂无通用投射物速度词缀（行值为 0%）。",
            contributions);
    }

    /// <summary>
    /// 「技能范围的增加和减少的 N% 同样作用于投射物速度」（2027-01-01）：转换出的投射物速度普通提高% = 当前技能范围普通提高% × N%。
    /// 返回以 Percent 类型计入投射物速度行的贡献（技能范围可为负值，转换值同样可正可负）。
    /// </summary>
    private static List<StatAffixContribution> CollectRangeToProjectileSpeedContributions(SegmentItem[] segments, double skillRangeNormalPct)
    {
        var result = new List<StatAffixContribution>();
        if (Math.Abs(skillRangeNormalPct) < 1e-9) return result;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("同样作用于投射物速度", StringComparison.Ordinal)) continue;
            foreach (Match m in SkillRangeToProjectileSpeedPattern.Matches(item.Segment))
            {
                double ratio = m.Groups["hi"].Success
                    ? double.Parse(m.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                    : double.Parse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (ratio == 0) continue;
                double converted = skillRangeNormalPct * ratio / 100.0;
                result.Add(new StatAffixContribution(
                    item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
                    item.Line.Name, item.Line.Text, StatAffixContributionKind.Percent, converted, 1,
                    CustomLabel: "技能范围转投射物速度"));
            }
        }

        return result;
    }

    /// <summary>「未拥有屏障时，额外 N% 护甲」（2027-01-01）：按额外乘区计入护甲行（未拥有屏障时生效）。</summary>
    private static List<StatAffixContribution> CollectUnbarrieredArmorContributions(SegmentItem[] segments)
    {
        var result = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("未拥有屏障时", StringComparison.Ordinal)) continue;
            foreach (Match m in UnbarrieredArmorPattern.Matches(item.Segment))
            {
                double v = double.Parse(m.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (v == 0) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Extra, v) with { CustomLabel = "未拥有屏障护甲" });
            }
        }

        return result;
    }

    /// <summary>「+(30-50)% 地面技能持续时间」（2027-01-01）：与「技能效果持续时间」加算，以普通百分比计入该行。</summary>
    private static List<StatAffixContribution> CollectGroundSkillDurationContributions(SegmentItem[] segments)
    {
        var result = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("地面技能持续时间", StringComparison.Ordinal)) continue;
            foreach (Match m in GroundSkillDurationPattern.Matches(item.Segment))
            {
                double v = m.Groups["hi"].Success
                    ? double.Parse(m.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                    : double.Parse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (m.Groups["outer"].Value == "-") v = -v;
                if (v == 0) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Percent, v) with { CustomLabel = "地面技能持续时间" });
            }
        }

        return result;
    }

    /// <summary>「+(45-50)% 你和周围友军移动速度」（2027-01-01）：角色自身移动速度普通提高贡献。</summary>
    private static List<StatAffixContribution> CollectAllyMoveSpeedContributions(SegmentItem[] segments)
    {
        var result = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("你和周围友军移动速度", StringComparison.Ordinal)) continue;
            foreach (Match m in AllyMoveSpeedPattern.Matches(item.Segment))
            {
                double v = m.Groups["hi"].Success
                    ? double.Parse(m.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                    : double.Parse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (m.Groups["outer"].Value == "-") v = -v;
                if (v == 0) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Percent, v) with { CustomLabel = "友军移动速度" });
            }
        }

        return result;
    }

    /// <summary>「至少拥有 N 点闪避值时，暴击值增加 M」（2027-01-01）：当前闪避值达标时返回固定暴击值贡献（计入法术与攻击暴击值）。</summary>
    private static List<StatAffixContribution> CollectEvasionThresholdCritValueContributions(SegmentItem[] segments, double evasionValue)
    {
        var result = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("点闪避值时", StringComparison.Ordinal)) continue;
            foreach (Match m in EvasionThresholdCritValuePattern.Matches(item.Segment))
            {
                double need = m.Groups["needHi"].Success
                    ? double.Parse(m.Groups["needHi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                    : double.Parse(m.Groups["need"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                double gain = double.Parse(m.Groups["gain"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (gain == 0 || evasionValue + 1e-9 < need) continue;
                result.Add(CreateContribution(item, StatAffixContributionKind.Flat, gain) with { CustomLabel = "闪避值达标暴击值" });
            }
        }

        return result;
    }

    /// <summary>穿透 / 弹射次数展示行：固定次数合计（天赋按点数放大），只展示面板不额外折算单体多次命中。</summary>
    /// <summary>「该技能发射的投射物永久穿透」：穿透次数行显示「永久穿透」，不参与数值合计（2027-01-01 第三批）。</summary>
    private const string PermanentPenetrationLabel = "永久穿透";

    private static StatAffixResult CalcProjectileStackCountRow(
        CalcAffixStatRow row, string name, SegmentItem[] segments, Regex regex,
        IReadOnlyList<StatAffixContribution>? additional = null)
    {
        var contributions = new List<StatAffixContribution>();
        // 所选技能自带的无条件「该技能 +N 穿透次数 / 弹射次数」「该技能发射的投射物永久穿透」以合成贡献传入（2027-01-01 第三批）。
        if (additional is { Count: > 0 }) contributions.AddRange(additional);
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains(name, StringComparison.Ordinal)) continue;
            foreach (Match m in regex.Matches(item.Segment))
            {
                if (m.Groups["pct"].Value.Length != 0 || !TryGetSignedValue(item.Segment, m, out double value) || value == 0)
                {
                    continue;
                }

                if (IsExcludedClause(item.Segment, m, "召唤物", "魔灵", "智械", "被辅助技能", "该技能", "每", "上限", "不受", "转化"))
                {
                    continue;
                }

                contributions.Add(CreateContribution(item, StatAffixContributionKind.Flat, value));
            }
        }

        bool permanent = contributions.Any(c => c.CustomLabel == PermanentPenetrationLabel);
        double sum = contributions.Sum(c => c.TotalValue);
        string valueText = permanent ? PermanentPenetrationLabel : Num(sum);
        return new StatAffixResult(
            row, name, valueText, sum, sum, sum, 1,
            "基础次数", "0", "词缀额外增加的" + name + "合计（基础次数由具体技能机制决定，此处展示词缀增量）",
            "次数合计", name + "词缀相加（乘天赋投入点数）", Signed(sum),
            "作用说明", "单体目标下通常不重复命中，不额外折算多次命中倍率", "仅展示",
            name, "词缀合计次数（展示值；「永久穿透」显示为文本）",
            "公式：" + name + " = 词缀列表中通用「+N " + name + "」（含直射投射物穿透次数）与所选技能自带的无条件「该技能 +N " + name
            + "」合计，区间取上限并乘天赋点数；不计入「被辅助技能」专属与条件 / 子段文本；所选技能声明「该技能发射的投射物永久穿透」时行值显示「永久穿透」。",
            "当前词缀列表中暂无" + name + "词缀（显示 0）。",
            contributions);
    }

    private static readonly HashSet<string> NonTaggedNormalDamageLabels = new(StringComparer.Ordinal)
    {
        "伤害", "击中伤害", "攻击伤害", "法术伤害", "元素伤害",
        "物理伤害", "火焰伤害", "冰冷伤害", "冰霜伤害", "闪电伤害", "腐蚀伤害",
    };

    /// <summary>
    /// 收集按所选技能标签匹配的「普通（非额外）标签伤害」增伤贡献（如投射物技能吃「+9% 投射物伤害」、近战技能吃「+N% 近战伤害」）：
    /// 排除已由通用伤害 / 攻击或法术伤害 / 元素专项普通增伤处理的标签，排除额外词缀、持续/异常/召唤物归属与「受到」承伤文本；
    /// 天赋点数照常放大。条件分句按配置判定：含「近处」需 <paramref name="isNearEnemy"/>，含「对被诅咒」需 <paramref name="hasCurseSource"/>。
    /// </summary>
    public static List<StatAffixContribution> CollectTaggedNormalDamageContributions(
        BuildAffixList list, Skill? selectedSkill, bool isNearEnemy, bool hasCurseSource, bool isTangleSkill = false)
    {
        var result = new List<StatAffixContribution>();
        if (selectedSkill is null || list is null)
        {
            return result;
        }

        SegmentItem[] segments = MaterializeSegments(list, blessings: null, traitEffects: null);
        foreach (SegmentItem item in segments)
        {
            if (!HasPercentDamageText(item.Segment)) continue;
            foreach (Match m in ExtraDamageBonusRegex.Matches(item.Segment))
            {
                if (!MatchExtraDamageBonus(item.Segment, m, out double value, out bool isExtra) || isExtra || value == 0)
                {
                    continue;
                }

                string label = m.Groups["label"].Value;
                if (NonTaggedNormalDamageLabels.Contains(label))
                {
                    continue;
                }

                bool isSentrySkill = selectedSkill.HasTag("哨卫");
                if (label.Contains("受到", StringComparison.Ordinal)
                    || label.Contains("持续", StringComparison.Ordinal)
                    || label.Contains("点燃", StringComparison.Ordinal)
                    || label.Contains("凋零", StringComparison.Ordinal)
                    || label.Contains("创伤", StringComparison.Ordinal)
                    || label.Contains("恶化", StringComparison.Ordinal)
                    || label.Contains("异常", StringComparison.Ordinal)
                    || label.Contains("召唤", StringComparison.Ordinal)
                    || label.Contains("魔灵", StringComparison.Ordinal)
                    || label.Contains("智械", StringComparison.Ordinal)
                    || (label.Contains("哨卫", StringComparison.Ordinal) && !isSentrySkill)
                    || label.Contains("幻影", StringComparison.Ordinal)
                    || label.Contains("宠物", StringComparison.Ordinal)
                    || label.Contains("暴击", StringComparison.Ordinal))
                {
                    continue;
                }

                string tag = label.EndsWith("技能伤害", StringComparison.Ordinal)
                    ? label[..^"技能伤害".Length]
                    : label.EndsWith("伤害", StringComparison.Ordinal) ? label[..^"伤害".Length] : string.Empty;
                if (tag.Length == 0 || !(selectedSkill.HasTag(tag) || (isTangleSkill && tag == TangleResolver.TangleTag)))
                {
                    continue;
                }

                string clause = ClauseAround(item.Segment, m);
                if (clause.Contains("转化", StringComparison.Ordinal) || clause.Contains("穿透", StringComparison.Ordinal))
                {
                    continue;
                }

                if (isNearEnemy && clause.Contains("对远处的敌人", StringComparison.Ordinal)) continue;
                if (clause.Contains("近处", StringComparison.Ordinal) && !isNearEnemy)
                {
                    continue;
                }

                if (clause.Contains("对被诅咒", StringComparison.Ordinal) && !hasCurseSource)
                {
                    continue;
                }

                result.Add(CreateContribution(item, StatAffixContributionKind.Percent, value));
            }
        }

        return result;
    }

    /// <summary>
    /// 计算页「伤害加成」合并行：把非额外的普通伤害增伤统一合并到「伤害加成」一行展示 ——
    /// 通用「伤害」非额外% + 「法术伤害」非额外% + 「攻击伤害」非额外% + 匹配所选技能标签的普通伤害非额外%（如投射物 / 近战伤害），
    /// 全部按百分点直接相加（与 <see cref="DpsCalculator"/> 普通增伤池的加法口径一致，不含「额外」词缀与元素专项普通增伤）。
    /// 仅用于「计算」页行值与明细弹窗展示；原始 <see cref="CalcAffixStatRow.DamageBonus"/> / SpellDamage / AttackDamage 行及 DPS 计算口径保持不变。
    /// </summary>
    public static StatAffixResult BuildMergedNormalDamageBonusRow(
        BuildAffixList list,
        IReadOnlyDictionary<CalcAffixStatRow, StatAffixResult> stats,
        Skill? selectedSkill,
        bool isNearEnemy,
        bool hasCurseSource,
        bool isTangleSkill = false)
    {
        ArgumentNullException.ThrowIfNull(stats);

        var contributions = new List<StatAffixContribution>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Append(IEnumerable<StatAffixContribution> source)
        {
            foreach (StatAffixContribution c in source)
            {
                if (c.Kind != StatAffixContributionKind.Percent)
                {
                    continue;
                }

                string key = string.Join("|", c.SourceTab, c.ItemTitle, c.SlotLabel, c.Text,
                    c.Value.ToString("R", CultureInfo.InvariantCulture), c.Multiplier.ToString(CultureInfo.InvariantCulture));
                if (seen.Add(key))
                {
                    contributions.Add(c);
                }
            }
        }

        if (stats.TryGetValue(CalcAffixStatRow.DamageBonus, out StatAffixResult? genericRow))
        {
            Append(genericRow.Contributions);
        }

        if (stats.TryGetValue(CalcAffixStatRow.SpellDamage, out StatAffixResult? spellRow))
        {
            Append(spellRow.Contributions);
        }

        if (stats.TryGetValue(CalcAffixStatRow.AttackDamage, out StatAffixResult? attackRow))
        {
            Append(attackRow.Contributions);
        }

        if (list is not null)
        {
            Append(CollectTaggedNormalDamageContributions(list, selectedSkill, isNearEnemy, hasCurseSource, isTangleSkill));
        }

        double total = contributions.Sum(c => c.TotalValue);
        string text = Signed(total) + "%";
        return new StatAffixResult(
            CalcAffixStatRow.DamageBonus, "伤害加成", text, total, 0, total, 1,
            "基础加成", "0%", "无词缀时基础加成为 0%",
            "词缀条数", "匹配的非额外伤害词缀条数（天赋按投入点数放大数值）", contributions.Count + " 条",
            "普通增伤合计", "通用「伤害」+ 法术伤害 + 攻击伤害 + 匹配当前技能标签的普通伤害百分点相加", text,
            "总伤害加成", "非额外伤害百分点直接相加（额外伤害见「额外伤害加成」行）",
            "公式：伤害加成 = 通用「伤害」非额外% + 「法术伤害」非额外% + 「攻击伤害」非额外% + 匹配当前技能标签的普通伤害（如投射物 / 近战伤害；被法术纠缠辅助的纠缠技能还适配「纠缠伤害」）非额外%，全部百分点直接相加。不含「额外」伤害词缀与「伤害加深」（计入「额外伤害加成」行）；元素专项普通增伤（如火焰 / 冰冷 / 物理伤害加成）在基础点伤加成后点伤中结算，不并入本行。",
            "当前词缀列表中暂无匹配的非额外伤害词缀。",
            contributions);
    }

    private static double ProductFactor(IEnumerable<StatAffixContribution> extras)
    {
        double factor = 1.0;
        foreach (StatAffixContribution c in extras)
        {
            factor *= Math.Max(0.0, 1.0 + c.TotalValue / 100.0);
        }

        return factor;
    }

    internal static void AccumulateKinds(
        IReadOnlyList<StatAffixContribution> items,
        out double flat, out double pct, out double extraFactor, out int extraCount)
    {
        double f = 0, p = 0, ef = 1.0;
        int ec = 0;
        for (int i = 0; i < items.Count; i++)
        {
            StatAffixContribution c = items[i];
            double total = c.TotalValue;
            switch (c.Kind)
            {
                case StatAffixContributionKind.Flat:
                    f += total;
                    break;
                case StatAffixContributionKind.Percent:
                    p += total;
                    break;
                case StatAffixContributionKind.Extra:
                    ef *= Math.Max(0.0, 1.0 + total / 100.0);
                    ec++;
                    break;
            }
        }

        flat = f;
        pct = p;
        extraFactor = ef;
        extraCount = ec;
    }

    internal sealed class SegmentItem
    {
        public required string Segment { get; init; }
        public required BuildAffixGroup Group { get; init; }
        public required BuildAffixLine Line { get; init; }
        public required int Mult { get; init; }
        public int StackScale { get; init; } = 1;
    }

    // 同步过滤属性汇总和分元素秒伤。亢奋按每层数值线性相加，不能把上限当成当前层数。
    private static SegmentItem[] FilterHitConditions(SegmentItem[] segments, bool near, bool frozen, int excitement, Skill? skill)
    {
        int stacks = Math.Clamp(excitement, 0, 8);
        var active = new List<SegmentItem>(segments.Length);
        foreach (var item in segments)
        {
            string text = item.Segment;
            if (near && text.Contains("近处没有敌人时", StringComparison.Ordinal)) continue;
            if (!near && text.Contains("对近处的敌人", StringComparison.Ordinal)) continue;
            const string spellElement = "法术技能造成的元素伤害额外";
            if (text.StartsWith(spellElement, StringComparison.Ordinal) && text.EndsWith('%'))
            {
                if (skill?.HasTag("法术") != true) continue;
                // 只规范匹配文本，明细仍显示契灵原文。
                text = "额外 " + text[spellElement.Length..].Trim() + " 元素伤害";
            }
            if (near && text.Contains("对远处的敌人", StringComparison.Ordinal)) continue;
            if (!frozen && text.Contains("对冰封的敌人", StringComparison.Ordinal)) continue;
            bool perStack = text.Contains("层该亢奋", StringComparison.Ordinal);
            if (perStack || text != item.Segment)
            {
                if (perStack && stacks == 0) continue;
                active.Add(new SegmentItem { Group = item.Group, Line = item.Line, Segment = text,
                    Mult = item.Mult, StackScale = item.StackScale * (perStack ? stacks : 1) });
            }
            else active.Add(item);
        }
        return active.ToArray();
    }

    // 「非满护盾时， +20% 攻击、施法和移动速度」（2027-01-02）：仅配置页勾选「护盾未满」时生效。
    private static readonly Regex NonFullShieldSpeedRegex = new(
        @"非满护盾时[，,]?\s*(?<outer>[+-])?\s*" + NumAlternation + @"\s*%\s*攻击、?施法和移动速度",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// 条件速度词缀归一化（2027-01-02）：「非满护盾时，+N% 攻击、施法和移动速度」在勾选「护盾未满」时
    /// 拆成三条普通词缀分别进入攻击速度 / 施法速度 / 移动速度行；未勾选则不产生任何分段。
    /// </summary>
    private static SegmentItem[] AppendNonFullShieldSpeedSegments(SegmentItem[] segments, bool isShieldNotFull)
    {
        if (!isShieldNotFull)
        {
            return segments;
        }

        List<SegmentItem>? extra = null;
        foreach (SegmentItem item in segments)
        {
            if (!item.Segment.Contains("非满护盾时", StringComparison.Ordinal)) continue;
            foreach (Match m in NonFullShieldSpeedRegex.Matches(item.Segment))
            {
                if (!TryGetSignedValue(item.Segment, m, out double value) || value == 0) continue;
                string signed = (value > 0 ? "+" : string.Empty) + value.ToString("0.##", CultureInfo.InvariantCulture) + "% ";
                extra ??= new List<SegmentItem>();
                extra.Add(new SegmentItem { Group = item.Group, Line = item.Line, Segment = signed + "攻击速度", Mult = item.Mult, StackScale = item.StackScale });
                extra.Add(new SegmentItem { Group = item.Group, Line = item.Line, Segment = signed + "施法速度", Mult = item.Mult, StackScale = item.StackScale });
                extra.Add(new SegmentItem { Group = item.Group, Line = item.Line, Segment = signed + "移动速度", Mult = item.Mult, StackScale = item.StackScale });
            }
        }

        if (extra is null)
        {
            return segments;
        }

        var merged = new List<SegmentItem>(segments.Length + extra.Count);
        merged.AddRange(segments);
        merged.AddRange(extra);
        return merged.ToArray();
    }

    /// <summary>一次把词缀列表拆成扁平分段数组并预计算天赋点数放大倍数，供全部计算行复用；勾选祝福时按层数判定条件并放大每层词缀。
    /// 「角色 · 英雄特性」分组由 <see cref="HeroTraitEffectBuilder"/> 专属解析，这里跳过其文本行，避免特性条件文本被通用正则当作常驻词缀。</summary>
    internal static SegmentItem[] MaterializeSegments(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        BlessingCaps? caps = blessings is { HasAnyEnabled: true }
            ? traitEffects?.EffectiveCaps ?? BlessingSegmentEvaluator.ComputeCaps(list)
            : null;
        var result = new List<SegmentItem>();
        TangleSnapshot tangle = TangleResolver.Resolve(list, traitEffects);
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

                int mult = PointsMultiplier(line.TierBadge);
                foreach (string rawSegment in line.EffectiveCalculationText.Split('\n'))
                {
                    string segment = rawSegment.Trim();
                    if (segment.Length > 0)
                    {
                        int stackScale = 1;
                        int blessingScale = 1;
                        if (caps is not null && !BlessingSegmentEvaluator.TryEvaluate(segment, blessings!, caps, out blessingScale))
                        {
                            continue;
                        }
                        if (caps is not null) stackScale = blessingScale;

                        // 「每有 1 个激活纠缠，…」按当前激活纠缠数量放大数值（作为同一独立乘区的层数加成合计，与祝福层数放大口径一致）
                        if (TangleResolver.IsPerActiveTangleSegment(segment))
                        {
                            if (tangle.ActiveCount <= 0) continue;
                            stackScale *= tangle.ActiveCount;
                        }

                        result.Add(new SegmentItem { Segment = segment, Group = group, Line = line, Mult = mult, StackScale = stackScale });
                    }
                }
            }
        }

        return result.ToArray();
    }

    /// <summary>
    /// 战吼至少影响的敌人数量行：汇总所有「+N 战吼至少影响的敌人数量」固定加值（区间取上限、天赋按点数放大）。
    /// 战吼技能影响上限默认 8；词缀列表包含核心天赋「大象无形」（战吼技能的影响上限变为 2 倍）时上限翻倍为 16。
    /// 合计值超过上限时不截断，并在行值文本中明确显示「已超过上限」。
    /// </summary>
    private static StatAffixResult CalcWarcryMinEnemyCountRow(SegmentItem[] segments)
    {
        var contributions = new List<StatAffixContribution>();
        foreach (SegmentItem item in segments)
        {
            if (!HasWarcryMinEnemyCountText(item.Segment)) continue;
            foreach (Match m in WarcryMinEnemyCountRegex.Matches(item.Segment))
            {
                if (!MatchWarcryMinEnemyCount(item.Segment, m, out double value) || value == 0) continue;
                contributions.Add(CreateContribution(item, StatAffixContributionKind.Flat, value));
            }
        }

        AccumulateKinds(contributions, out double flat, out _, out _, out _);
        bool elephantForm = segments.Any(s => WarcryCapDoubleRegex.IsMatch(s.Segment));
        double cap = elephantForm ? 16 : 8;
        bool exceeded = flat > cap + 1e-9;
        string capNote = elephantForm ? $"（上限 {Num(cap)}，大象无形 ×2）" : $"（上限 {Num(cap)}）";
        string valueText = exceeded
            ? $"{Num(flat)}{capNote} 已超过上限"
            : $"{Num(flat)}{capNote}";

        return new StatAffixResult(
            CalcAffixStatRow.WarcryMinEnemyCount, "战吼至少影响的敌人数量", valueText, flat, flat, 0, 1,
            "基础效果", "0", "「+N 战吼至少影响的敌人数量」为固定加值",
            "词缀合计", "「+N 战吼至少影响的敌人数量」固定值相加（区间取上限、天赋按已投入点数放大）", Signed(flat),
            "战吼技能影响上限", "默认 8；核心天赋「大象无形」使上限 ×2（变为 16）", Num(cap) + (elephantForm ? "（×2）" : string.Empty),
            "战吼至少影响的敌人数量", exceeded
                ? $"合计 {Num(flat)} 已超过影响上限 {Num(cap)}（超出 +{Num(flat - cap)}）"
                : $"合计 {Num(flat)}，未超过影响上限 {Num(cap)}",
            "公式：战吼至少影响的敌人数量 = Σ「+N 战吼至少影响的敌人数量」固定值（区间取上限、天赋按已投入点数放大）；战吼技能影响上限默认 8，核心天赋「大象无形」（战吼技能的影响上限变为 2 倍）使上限翻倍为 16；合计超过上限时不截断，行内显示「已超过上限」。",
            "当前词缀列表中暂无「+N 战吼至少影响的敌人数量」词缀。",
            contributions);
    }

    private static StatAffixResult CalcTangleCountRow(TangleSnapshot tangle)
    {
        var contributions = new List<StatAffixContribution>();
        contributions.AddRange(tangle.CapContributions);
        contributions.AddRange(tangle.AttachContributions);

        string valueText = Num(tangle.ActiveCount);
        return new StatAffixResult(
            CalcAffixStatRow.TangleCount, "纠缠数量", valueText, tangle.ActiveCount, tangle.CapBonus, 0, 1,
            "基础怪物附身", $"{TangleResolver.BaseAttachPerEnemy} 个", "默认对单怪物附身 1 个纠缠（点出奇幻莫测「你可以对敌人附着 1 个额外纠缠」后再 +1）；纠缠技能伤害按敌人最大附身数量乘算",
            "额外附着合计", "词缀「你可以对敌人附着 N 个额外纠缠」合计（奇幻莫测、项链前缀等）", Signed(tangle.ExtraAttachBonus) + " 个",
            "怪物可附身数量", $"基础附身 {TangleResolver.BaseAttachPerEnemy} + 额外附着 {tangle.ExtraAttachBonus} = {tangle.AttachLimitPerEnemy} 个（即敌人最大附身数量，不按数量上限截断）", $"{tangle.AttachLimitPerEnemy} 个",
            "激活纠缠数量", $"激活纠缠数量 = 敌人最大附身数量 = {tangle.ActiveCount} 个；纠缠数量上限 {tangle.Cap} 用于「纠缠同调」按（上限 − 可附身）× 40% 额外增伤",
            "公式：敌人最大附身数量 = 基础附身 1 + Σ「你可以对敌人附着 N 个额外纠缠」；默认 1，点出奇幻莫测后为 2，纠缠技能伤害按该数量乘算（点奇幻莫测后翻倍）。激活纠缠数量 = 敌人最大附身数量（不按数量上限截断），「每有 1 个激活纠缠，…」词缀与辅助按该数量放大。纠缠数量上限 Cap = clamp(2 + 上限增量, 0, 4)，拥有「纠缠同调」时按（Cap − 敌人最大附身数量）× 40% 提供额外伤害乘区（默认 2 − 1 = 40%，点奇幻莫测后 2 − 2 = 0%）。",
            "当前无额外附着词缀：默认怪物附身 1 个、激活纠缠数量为 1（点出奇幻莫测后变为 2，纠缠技能伤害翻倍）。",
            contributions,
            ActualValue: tangle.ActiveCount);
    }

    // 「+(70-80)% 连携终结技增幅」（项链 · 无相禅心，2027-01-01）：全技能增幅，与技能自带「该技能 +N% 连携终结技增幅」合计后作用于连携终结段。
    private static readonly Regex ComboFinisherAmpPattern = new(
        @"(?:(?<outer>[+-])\s*)?(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*%\s*连携终结技增幅",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「+N% 连携终结技增幅」词缀合计（区间取上限、天赋按点数放大；排除技能文本「该技能 +N% 连携终结技增幅」）。</summary>
    public static double ResolveComboFinisherAmpPercent(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        double sum = 0;
        foreach (SegmentItem item in MaterializeSegments(list, blessings, traitEffects))
        {
            string text = item.Segment;
            if (!text.Contains("连携终结技增幅", StringComparison.Ordinal) || text.Contains("该技能", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match m in ComboFinisherAmpPattern.Matches(text))
            {
                double v = m.Groups["hi"].Success
                    ? double.Parse(m.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                    : double.Parse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (m.Groups["outer"].Value == "-") v = -Math.Abs(v);
                sum += v * item.Mult * item.StackScale;
            }
        }

        return sum;
    }

    // 「额外施加 (4-5) 层麻痹」「额外施加 2 层麻痹」（2027-01-01）：在配置的麻痹层数上追加层数（最终仍按麻痹层数上限 10 封顶）。
    private static readonly Regex ExtraParalysisStacksPattern = new(
        @"额外施加\s*(?:\(\s*(?<lo>\d+(?:\.\d+)?)\s*[-~–—]\s*(?<hi>\d+(?:\.\d+)?)\s*\)|(?<num>\d+(?:\.\d+)?))\s*层麻痹",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>「额外施加 N 层麻痹」词缀合计层数（区间取上限、天赋按点数放大）。</summary>
    public static int ResolveExtraParalysisStacks(
        BuildAffixList list, BlessingSnapshot? blessings = null, HeroTraitEffects? traitEffects = null)
    {
        ArgumentNullException.ThrowIfNull(list);
        double sum = 0;
        foreach (SegmentItem item in MaterializeSegments(list, blessings, traitEffects))
        {
            string text = item.Segment;
            if (!text.Contains("层麻痹", StringComparison.Ordinal)) continue;
            foreach (Match m in ExtraParalysisStacksPattern.Matches(text))
            {
                double v = m.Groups["hi"].Success
                    ? double.Parse(m.Groups["hi"].Value, NumberStyles.Float, CultureInfo.InvariantCulture)
                    : double.Parse(m.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                sum += v * item.Mult * item.StackScale;
            }
        }

        // 电光猫影·猫猫灵影：每有 1 层电光施加 1 层麻痹（710032 蓄电方程按叠满 10 层计）
        sum += traitEffects?.Erica?.ExtraParalysisStacks ?? 0;

        return (int)Math.Round(sum, MidpointRounding.AwayFromZero);
    }

    internal static StatAffixContribution CreateContribution(
        SegmentItem item,
        StatAffixContributionKind kind, double value)
        => new(
            item.Group.SourceTab, item.Group.ItemTitle, item.Group.SourceBadge, item.Line.SlotLabel, item.Line.TierBadge,
            item.Line.Name, item.Line.Text, kind, value * item.StackScale, item.Mult);

    private static int PointsMultiplier(string tierBadge)
    {
        if (string.IsNullOrEmpty(tierBadge))
        {
            return 1;
        }

        Match match = TalentPointsBadgePattern.Match(tierBadge);
        if (match.Success && int.TryParse(match.Groups["pts"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int points) && points > 0)
        {
            return points;
        }

        return 1;
    }

    /// <summary>封顶概率统一显示：未超出显示百分比；超出时显示「上限%(超出+X%)」。</summary>
    public static string FormatCappedProbability(double rawValue, double cap)
    {
        double clamped = Math.Clamp(rawValue, 0, cap);
        if (rawValue > cap + 1e-9)
        {
            return $"{Num(cap)}%(超出+{Num(rawValue - cap)}%)";
        }
        return Num(clamped) + "%";
    }

    private static string Num(double value)
    {
        if (Math.Abs(value) < 1e-9) value = 0;
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Signed(double value)
        => (value > 1e-9 ? "+" : string.Empty) + Num(value);
}
