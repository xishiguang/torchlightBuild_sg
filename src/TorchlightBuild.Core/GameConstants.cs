namespace TorchlightBuild.Core;

/// <summary>
/// 基础规则常数表：数值来自游戏帮助手册 / 编年史（tlidb）公开的基础机制说明。
/// 规则与公式集中在此处，改系数必须同步更新测试断言与 <c>AGENTS.md</c> 第 6 节。
/// </summary>
public static class GameConstants
{
    // ---------- 属性 ----------

    /// <summary>技能关联属性（主属性）每 1 点提供的额外伤害：0.5%（独立乘区，多主属性先叠加）。</summary>
    public const double DamageBonusPerAttributePoint = 0.005;

    // ---------- 暴击 ----------

    /// <summary>基础暴击值默认值（法术技能默认 500；攻击技能取武器基础暴击值）。</summary>
    public const double DefaultBaseCritValue = 500;

    /// <summary>暴击值换算：100 暴击值 = 1% 暴击率 → 最终暴击值 / 10000 = 暴击率（小数）。</summary>
    public const double CritValuePerFullCritChance = 10000;

    /// <summary>默认暴击伤害：150%。</summary>
    public const double DefaultCritDamagePercent = 150;

    // ---------- 天赋点 ----------

    /// <summary>1 级时的天赋点基数；天赋点 = (等级 − 1) + 16（写死，不随其他因素变化）。</summary>
    public const int BaseTalentPoints = 16;

    /// <summary>天赋点公式：等级 − 1 + 16（等级低于 1 按 1 处理）。</summary>
    public static int TalentPointsForLevel(int level) => Math.Max(1, level) - 1 + BaseTalentPoints;

    // ---------- 技能能量 ----------

    /// <summary>技能能量上限基数：能量上限 = 430 + 角色等级（写死）。</summary>
    public const int BaseSkillEnergy = 430;

    /// <summary>技能能量上限公式：430 + 角色等级（等级低于 1 按 1 处理）。</summary>
    public static int SkillEnergyCapacityForLevel(int level) => BaseSkillEnergy + Math.Max(1, level);

    // ---------- 移动 ----------

    /// <summary>基础移动速度：每秒 6.5 米。</summary>
    public const double BaseMovementSpeed = 6.5;

    // ---------- 抗性 ----------

    /// <summary>抗性基础上限：60%。</summary>
    public const double BaseResistanceCap = 0.60;

    /// <summary>抗性上限可通过「抗性上限」提高到的最高值：90%。</summary>
    public const double MaxResistanceCap = 0.90;

    // ---------- 生命 ----------

    /// <summary>玩家初始（1 级）最大生命。</summary>
    public const double BaseLife = 50;

    /// <summary>每升 1 级增加的最大生命。</summary>
    public const double LifePerLevel = 13;

    // ---------- 护盾 ----------

    /// <summary>护盾充能的基础间隔：2 秒（一段时间未受伤害后才开始充能）。</summary>
    public const double ShieldRechargeDelaySeconds = 2.0;

    /// <summary>英雄初始护盾充能速率：每秒 20% 最大护盾。</summary>
    public const double ShieldRechargePercentPerSecond = 20.0;

    // ---------- 护甲 ----------

    public const double ArmorFormulaCoefficient = 0.9;
    public const double ArmorFormulaConstant = 3000;
    public const double ArmorFormulaEnemyLevelFactor = 300;
    public const int ArmorFormulaEnemyLevelCap = 90;

    /// <summary>对非物理伤害，护甲提供的减伤率只生效 60%。</summary>
    public const double ArmorNonPhysicalEffectiveness = 0.60;

    /// <summary>护甲减伤上限：80%。</summary>
    public const double ArmorDamageReductionCap = 0.80;

    // ---------- 怪物护甲 ----------

    public const double MonsterArmorFormulaCoefficient = 0.9;
    public const double MonsterArmorFormulaConstant = 30000;

    /// <summary>怪物护甲上限（随等级提升，最高 27273）。</summary>
    public const double MaxMonsterArmor = 27273;

    // ---------- 配置项：祝福与怪物默认属性（2026-12-27 编年史口径） ----------

    /// <summary>三种祝福的基础层数上限（编年史：初始上限为 4 层）。</summary>
    public const int BaseBlessingMaxStacks = 4;

    /// <summary>聚能祝福：每层额外 +5% 伤害（百分点，同来源层数相加后作为一条额外乘区）。</summary>
    public const double FocusBlessingExtraDamagePerStackPercent = 5;

    /// <summary>坚韧祝福：每层额外 -4% 受到的伤害（叠乘，N 层承伤系数 = 0.96^N）。</summary>
    public const double TenacityBlessingDamageReductionPerStackPercent = 4;

    /// <summary>灵动祝福：每层 +4% 攻击和施法速度（普通百分比提高，百分点）。</summary>
    public const double AgilityBlessingSpeedPerStackPercent = 4;

    /// <summary>灵动祝福：每层额外 +2% 伤害（百分点）。</summary>
    public const double AgilityBlessingExtraDamagePerStackPercent = 2;

    /// <summary>配置项怪物默认护甲：27273（对应原始护甲减伤率 50%）。</summary>
    public const double DefaultMonsterArmor = MaxMonsterArmor;

    /// <summary>配置项怪物默认抗性：30%（百分点，火焰/冰霜/闪电/腐蚀四系共用基准）。</summary>
    public const double DefaultMonsterResistancePercent = 30;

    // ---------- 配置项：法术迸发触发频率 ----------

    /// <summary>配置项「每秒迸发触发次数」最小值（次/秒）。</summary>
    public const double MinSpellBurstTriggersPerSecond = 0.5;

    /// <summary>配置项「每秒迸发触发次数」最大值（次/秒）。</summary>
    public const double MaxSpellBurstTriggersPerSecond = 30;

    /// <summary>配置项「每秒迸发触发次数」默认值（取最小允许值，次/秒）。</summary>
    public const double DefaultSpellBurstTriggersPerSecond = MinSpellBurstTriggersPerSecond;

    // ---------- 配置项：冰结（2026-12-27 帮助手册口径） ----------

    /// <summary>被冰结的敌人基础拥有的冰结值。</summary>
    public const double BaseFrostbiteValue = 10;

    /// <summary>冰结值默认上限（未持有突破上限词缀时）；超过 100 点触发冰封。</summary>
    public const double DefaultFrostbiteValueCap = 120;

    /// <summary>「冰结值可以突破最大上限，最高 200 点」词缀提供的突破上限。</summary>
    public const double BreakthroughFrostbiteValueCap = 200;

    /// <summary>冰封触发阈值：冰结值达到该值时敌人被冰封。</summary>
    public const double FreezeThresholdFrostbiteValue = 100;

    /// <summary>每 1 点冰结值使敌人受到的冰冷伤害额外增加的百分点。</summary>
    public const double FrostbiteExtraColdDamagePercentPerPoint = 1;

    /// <summary>
    /// 怪物护甲达到上限的等级。tlidb 未公开逐级怪物护甲表，当前按 1 级 0 到 90 级 27273 线性插值（占位，待校准）。
    /// </summary>
    public const int MonsterArmorMaxLevel = 90;

    // ---------- 闪避 ----------

    /// <summary>等级每升 1 级增加的闪避值。</summary>
    public const double EvasionPerLevel = 2;

    /// <summary>闪避几率上限：75%。</summary>
    public const double EvasionChanceCap = 0.75;

    /// <summary>对法术伤害，闪避值额外降低 40%。</summary>
    public const double EvasionSpellPenalty = 0.40;

    /// <summary>闪避公式中敌人命中值的放大系数。</summary>
    public const double EnemyHitMultiplier = 1.15;

    /// <summary>闪避公式中玩家闪避值的系数。</summary>
    public const double EvasionFormulaFactor = 0.5;

    /// <summary>闪避公式中玩家闪避值的指数。</summary>
    public const double EvasionFormulaExponent = 0.75;

    /// <summary>怪物命中值下限（1 级）。</summary>
    public const double MinEnemyHitRating = 130;

    /// <summary>怪物命中值上限（90 级及以上）。</summary>
    public const double MaxEnemyHitRating = 680;

    // ---------- 自然回复 / 返还 ----------

    /// <summary>英雄初始每秒自然回复魔力（帮助手册：7 魔力/秒）。</summary>
    public const double BaseManaRegenPerSecond = 7.0;

    /// <summary>英雄初始每秒自然回复魔力百分比（帮助手册：1.75% 最大魔力/秒）。</summary>
    public const double BaseManaRegenPercentPerSecond = 1.75;

    /// <summary>生命返还 / 护盾返还的上限：30%。</summary>
    public const double RegainCapRatio = 0.30;

    /// <summary>返还间隔基础值：0.5 秒（生命返还与护盾返还的间隔独立）。</summary>
    public const double RegainIntervalSeconds = 0.5;

    /// <summary>配置项「已损失生命百分比」默认值：50%（2027-01-02 用户口径，可在配置页手动调整 0~100%）。</summary>
    public const double DefaultLostLifePercent = 50.0;

    /// <summary>生命返还 / 每秒回复已损生命折算时，「已损失生命」默认按未封印生命的 50% 估算（可由配置页调整）。</summary>
    public const double LifeLostPoolRatio = DefaultLostLifePercent / 100.0;

    /// <summary>护盾返还 / 每秒回复已损护盾折算时，「已损失护盾」按最大护盾的 80% 估算（2026-12-30 用户口径）。</summary>
    public const double ShieldLostPoolRatio = 0.80;

    /// <summary>护盾已损池旧别名（0.80）；生命已损池已独立为 <see cref="LifeLostPoolRatio"/>。</summary>
    public const double RegainLostPoolRatio = ShieldLostPoolRatio;

    /// <summary>返还间隔下限（秒）：避免「额外 -N% 返还间隔」叠乘后导致除零。</summary>
    public const double MinRegainIntervalSeconds = 0.05;

    /// <summary>「先古憎恶」复苏词缀把护盾返还间隔加成同步到生命返还间隔时的减益上限：65%。</summary>
    public const double AncientHatredLifeRegainIntervalReductionCapPercent = 65.0;

    // ---------- 配置项：角色状态 · 偏斜 / 强硬（2026-12-28 用户确认，编年史 Deflection / Fortitude） ----------

    /// <summary>偏斜：每层使受到的击中伤害额外降低 6%；基础层数上限 4，最大上限 10。</summary>
    public const double DeflectionDamageReductionPerStackPercent = 6.0;
    public const int DeflectionBaseMaxStacks = 4;
    public const int DeflectionAbsoluteMaxStacks = 10;

    /// <summary>强硬：每层使受到的击中伤害额外降低 5%，持续 10 秒；基础层数上限 3。</summary>
    public const double FortitudeDamageReductionPerStackPercent = 5.0;
    public const int FortitudeBaseMaxStacks = 3;
    public const double FortitudeDurationSeconds = 10.0;

    /// <summary>偏斜 / 强硬：减伤合计封顶 90%（2026-12-31 用户口径；层数可填超过上限，减伤按封顶计）。</summary>
    public const double DeflectionFortitudeReductionCapPercent = 90.0;

    // ---------- 配置项：伤害幸运 / 伤害特别幸运（2026-12-27 用户口径） ----------

    /// <summary>伤害幸运：伤害随机值 roll 两次取较高值 → 均匀分布区间 [下限, 上限] 期望 = 下限 + 2/3 × (上限 − 下限)。</summary>
    public const int DamageLuckyRollCount = 2;

    /// <summary>伤害特别幸运：伤害随机值 roll 三次取最高值 → 均匀分布区间期望 = 下限 + 3/4 × (上限 − 下限)。</summary>
    public const int DamageSuperLuckyRollCount = 3;

    /// <summary>暴击幸运：暴击判定 roll 两次取高 → 暴击率 p 折算为 1 − (1 − p)^2。</summary>
    public const int CritLuckyRollCount = 2;

    // ---------- 配置项：麻痹（2026-12-27 用户口径） ----------

    /// <summary>麻痹：每层使敌人受到的闪电伤害额外 +5%（受「麻痹效果」缩放，独立额外乘区，仅闪电元素）。</summary>
    public const double ParalysisExtraLightningDamagePercentPerStack = 5;

    /// <summary>麻痹层数上限：10 层。</summary>
    public const int MaxParalysisStacks = 10;

    /// <summary>麻痹层数默认值（勾选「怪物被麻痹」时默认按上限 10 层计，可手动调低）。</summary>
    public const int DefaultParalysisStacks = 10;

    /// <summary>麻痹默认持续时间（秒）；静态计算不模拟逐层独立计时，仅作口径记录。</summary>
    public const double ParalysisDurationSeconds = 2;

    // ---------- 编年史状态体系（13 类，2026-12-30 用户口径，默认满层） ----------

    /// <summary>法术激进：施法速度和法术伤害额外提高 7%，位移技能冷却回复速度提高 7%（受「法术激进效果」缩放）。</summary>
    public const double SpellAggressionExtraPercent = 7;

    /// <summary>攻击激进：攻击速度和攻击伤害额外提高 5%，移动速度提高 10%（受「攻击激进效果」缩放）。</summary>
    public const double AttackAggressionExtraPercent = 5;
    public const double AttackAggressionMoveSpeedPercent = 10;

    /// <summary>刚猛：额外 +10% 物理伤害、额外 -3% 受到的伤害，物理伤害无法转化为其他类型（受「刚猛效果」缩放）。</summary>
    public const double FerocityPhysicalDamagePercent = 10;
    public const double FerocityDamageTakenReductionPercent = 3;

    /// <summary>瘫痪（控制类状态）：受到的伤害增加 15%（受「瘫痪效果」「控制类状态效果」缩放）。</summary>
    public const double ParalysisControlTakenDamagePercent = 15;

    /// <summary>软弱：受到的法术伤害额外提高 15%（受「软弱效果」缩放）。</summary>
    public const double FrailSpellDamageTakenPercent = 15;

    /// <summary>三种渗透：受到的对应元素伤害额外提高 13%（受对应「XX渗透效果」缩放）。</summary>
    public const double InfiltrationElementDamageTakenPercent = 13;

    /// <summary>邪祟：凋零和恶化持续时间额外提高 7%；腐蚀伤害额外提高 7%（受「邪祟效果」缩放）。</summary>
    public const double ProfaneErosionDamagePercent = 7;
    public const double ProfaneDotDurationPercent = 7;

    /// <summary>折磨：每层使造成的持续伤害额外提高 5%，满层 3 层（受「折磨效果」缩放）。</summary>
    public const double TormentDotDamagePerStackPercent = 5;
    public const int TormentMaxStacks = 3;

    /// <summary>战意：每 1 点战意值 +2% 暴击值，满值 100 点 = +200% 暴击值（受「战意效果」缩放）。</summary>
    public const double FightingWillCritValuePerPointPercent = 2;
    public const int FightingWillMaxPoints = 100;

    /// <summary>迷踪：100 点迷踪值，每 1 点 +0.25% 几率避免伤害，满值 100 点 = 25%（受「迷踪效果」缩放）。</summary>
    public const double BlurAvoidDamagePerPointPercent = 0.25;
    public const int BlurMaxPoints = 100;

    /// <summary>屏障：相当于最大生命与最大护盾之和 20% 的防御罩，吸收受到击中伤害的 50%（受「屏障吸收量 / 屏障吸收比例」缩放）。</summary>
    public const double BarrierPoolPercentOfLifeAndShield = 20;
    public const double BarrierHitDamageAbsorptionPercent = 50;

    /// <summary>迅捷：拥有迅捷时，额外提高 8% 攻击速度、施法速度、移动速度与位移技能冷却回复速度（受「迅捷效果」缩放）。</summary>
    public const double SwiftExtraSpeedPercent = 8;

    /// <summary>地面蓄能默认层数（计算页「地面蓄能层数」行基础值，受「+N 地面蓄能层数上限」词缀叠加）。</summary>
    public const int BaseGroundChargeStacks = 1;

    // ---------- 技能等级额外增伤（2026-12-27 用户口径） ----------

    /// <summary>击败敌人获取经验最多可将技能提升到 20 级；超过 20 级的等级来自词缀等特殊效果。</summary>
    public const int SkillLevelBaseCap = 20;

    /// <summary>技能等级 21 ~ 30 级区间上限：该区间每超过 1 级额外 +10% 伤害（叠乘）。</summary>
    public const int SkillLevelTier1Max = 30;

    /// <summary>21 ~ 30 级每级额外伤害倍率：×1.10（逐级叠乘）。</summary>
    public const double SkillLevelTier1ExtraPerLevel = 0.10;

    /// <summary>31 级及以上每级额外伤害倍率：×1.08（逐级叠乘）。</summary>
    public const double SkillLevelTier2ExtraPerLevel = 0.08;

    /// <summary>实际技能等级（含词缀加成）的保护上限：避免异常词缀叠加导致指数溢出。</summary>
    public const int MaxEffectiveSkillLevel = 100;

    // ---------- 影袭 · 幻影（2026-12-27 用户口径） ----------

    /// <summary>影袭技能初始幻影数量：没有词缀 / 辅助等来源时不生成幻影（只有本体伤害）。</summary>
    public const int PhantomInitialCount = 0;

    /// <summary>多个幻影同时击中同一敌人时，除第一个幻影外其余幻影的额外 -70% 伤害（独立乘区）。</summary>
    public const double PhantomSameTargetPenaltyPercent = 70;

    /// <summary>同目标后续幻影的伤害系数：1 − 70% = 0.30（固定比例，不逐次累乘）。</summary>
    public const double PhantomSubsequentDamageFactor = 0.30;
}
