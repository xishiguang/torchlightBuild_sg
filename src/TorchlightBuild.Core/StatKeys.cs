namespace TorchlightBuild.Core;

/// <summary>
/// 属性键（词条聚合的“同名”判定依据）：两个词条只要 <c>Stat</c> 相同，就视为同名，普通词条相加、额外词条相乘。
/// <para>
/// 这里只列出当前已知的属性键；导入新词条时若出现新属性，直接在此追加常量即可（无需改动聚合逻辑）。
/// </para>
/// </summary>
public static class StatKeys
{
    // 角色三维
    public const string Strength = "力量";
    public const string Dexterity = "敏捷";
    public const string Intelligence = "智慧";

    // 生存
    public const string MaxLife = "最大生命";
    public const string MaxEnergyShield = "最大护盾";
    public const string Armor = "护甲";
    public const string Evasion = "闪避值";
    public const string FireResistance = "火焰抗性";
    public const string IceResistance = "冰冷抗性";
    public const string LightningResistance = "闪电抗性";
    public const string ErosionResistance = "腐蚀抗性";
    public const string MaxResistance = "抗性上限";
    public const string ShieldRechargeRate = "护盾充能速率";
    public const string LifeRegain = "生命返还";
    public const string ShieldRegain = "护盾返还";

    // 输出
    public const string Damage = "伤害";
    public const string AttackDamage = "攻击伤害";
    public const string SpellDamage = "法术伤害";
    public const string DotDamage = "持续伤害";
    public const string CritChance = "暴击率";
    public const string CritValue = "暴击值";
    public const string CritDamage = "暴击伤害";
    public const string AttackCritValue = "攻击暴击值";
    public const string SpellCritValue = "法术暴击值";
    public const string AttackCritDamage = "攻击暴击伤害";
    public const string SpellCritDamage = "法术暴击伤害";
    public const string AttackSpeed = "攻击速度";
    public const string CastSpeed = "施法速度";
    public const string AttackAndCastSpeed = "攻击与施法速度";
    public const string MovementSpeed = "移动速度";

    // 召唤物 / 英雄特性 / 资源
    public const string TraitLevel = "英雄特性等级";
    public const string ElixirSkillEffect = "灵药技能效果";
    public const string MinionDamage = "召唤物伤害";
    public const string MinionAttackSpeed = "召唤物攻击速度";
    public const string MinionCastSpeed = "召唤物施法速度";
    public const string MinionCritValue = "召唤物暴击值";
    public const string MinionCritDamage = "召唤物暴击伤害";
    public const string MaxMana = "最大魔力";
    public const string FireMaxResistance = "火焰抗性上限";
    public const string IceMaxResistance = "冰冷抗性上限";
    public const string LightningMaxResistance = "闪电抗性上限";
    public const string ErosionMaxResistance = "腐蚀抗性上限";

    // 宠物 / 天命
    public const string PetDamage = "宠物伤害";
}
