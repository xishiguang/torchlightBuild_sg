using Xunit;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.Core.Tests;

public class BasicFlatDamageCalculatorTests
{
    private static BuildAffixList ListOf(params (string Slot, string Badge, string Text)[] lines)
    {
        var affixLines = lines
            .Select(l => new BuildAffixLine(l.Slot, l.Badge, "测试", l.Text, IsEmpty: false))
            .ToList();
        var group = new BuildAffixGroup("装备", "测试", "测试装备", string.Empty, "#FFFFFF", affixLines);
        return new BuildAffixList(new[] { group }, new[] { new BuildAffixTab("装备", new[] { group }) }, 1, affixLines.Count, 0);
    }

    [Fact]
    public void Spell_Uses_Panel_Base_Plus_Spell_Added_Times_Multiplier_And_Hides_Zero()
    {
        Skill spell = SkillDatabase.Default.Find("Chromatic_Shot")!; // 五彩魔矢：法术、物理
        Assert.False(OutputRowVisibility.IsAttackSkill(spell));
        string lvl20 = spell.TextAt(20);
        Assert.Contains("造成 498-831 法术物理伤害", lvl20);
        Assert.Equal("伤害倍率 123%", spell.DamageSummaryAt(20));

        BuildAffixList list = ListOf(
            ("词缀 1", "T1", "法术附加 (14-16) - (284-286) 点闪电伤害"),       // (15+285)/2 = 150
            ("词缀 2", "T1", "攻击和法术附加 10 - (20-24) 点物理伤害"),          // (10+22)/2 = 16
            ("词缀 3", "T1", "攻击附加 100 - 200 点火焰伤害"),                 // 仅攻击，法术不吃
            ("词缀 4", "T1", "召唤物附加 100 - 200 点腐蚀伤害"),                // 召唤物排除
            ("词缀 5", "T1", "该装备附加 (100-110) - (200-210) 点物理伤害"),    // 局部词缀不进全局法术附加
            ("词缀 6", "T1", "附加 415 - 775 基础点燃伤害"));                  // 异常基础伤害非击中点伤

        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(new BuildState(), list, spell, 20);

        Assert.Equal(false, result.IsAttackSkill);
        Assert.Equal(1.23, result.Multiplier, 6);
        // 物理：面板均值 (498+831)/2 = 664.5 + 16*1.23 = 684.18
        Assert.Equal(664.5 + 16 * 1.23, result.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(150 * 1.23, result.Elements[BasicFlatElements.Lightning].FinalValue, 6);
        Assert.Equal(0, result.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.Equal(0, result.Elements[BasicFlatElements.Cold].FinalValue, 6);
        Assert.Equal(0, result.Elements[BasicFlatElements.Erosion].FinalValue, 6);

        Assert.True(result.Elements[BasicFlatElements.Physical].HasValue);
        Assert.True(result.Elements[BasicFlatElements.Lightning].HasValue);
        Assert.Equal(2, result.VisibleElements.Count); // 为 0 的三类不进入可见列表
    }

    [Fact]
    public void Conversion_Ignores_Received_Prefix_And_Converted_Share_Enjoys_Both_Bonuses()
    {
        Skill spell = SkillDatabase.Default.Find("Chromatic_Shot")!;
        BuildAffixList list = ListOf(
            ("词缀 1", "T1", "100% 物理伤害转化为冰冷伤害"),
            ("词缀 2", "T1", "50% 受到的物理伤害转化为火焰伤害"),   // 承伤转换：针对怪物对你的攻击，必须排除
            ("词缀 3", "T1", "+40% 物理伤害"),
            ("词缀 4", "T1", "+30% 冰冷伤害"),
            ("词缀 5", "T1", "+99% 冰冷伤害转化其他"));             // 标签后紧跟汉字不计入冰冷伤害增伤
        // 追加一条额外冰冷伤害词缀，不应计入普通增伤
        var extraGroup = new BuildAffixGroup("角色", "追忆", "追忆1", string.Empty, "#FFFFFF", new[]
        {
            new BuildAffixLine("词缀 1", string.Empty, "追忆", "额外 +50% 冰冷伤害", IsEmpty: false)
        });
        list = new BuildAffixList(list.Groups.Append(extraGroup).ToList(), list.Tabs, list.ItemCount + 1, 6, 0);

        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(new BuildState(), list, spell, 20);

        double physRaw = 664.5; // 无附加点伤时面板物理点伤
        Assert.Equal(0, result.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(physRaw, result.Elements[BasicFlatElements.Cold].FinalValue, 6);
        Assert.Equal(0, result.Elements[BasicFlatElements.Fire].FinalValue, 6); // 「受到的物理…转化」不计入

        BasicFlatElementResult cold = result.Elements[BasicFlatElements.Cold];
        Assert.Equal(physRaw, cold.FromPhysicalConverted, 6);
        Assert.Equal(30, cold.ElementIncreasePercent, 6);
        Assert.NotEmpty(cold.IncomingBonusNotes);
        // 转换部分同时享受物理 40% 与冰冷 30%：1 + 0.40 + 0.30 = 1.70（额外 +50% 不计入普通增伤）
        Assert.Equal(physRaw * 1.70, cold.BonusAppliedReferenceValue, 6);
    }

    [Fact]
    public void Conversion_Does_Not_Chain_And_Scales_When_Over_100()
    {
        // 构造纯物理面板点伤技能：使用攻击技能 + 固定武器，关闭其他干扰
        var state = new BuildState();
        var loadout = state.Equipment;
        EquipmentInstance claw = loadout.AddBase("nailclaw"); // 固有 6 - 6 物理伤害
        Assert.True(loadout.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));
        Skill attack = SkillDatabase.Default.Find("Leap_Attack")!; // 跃击：攻击，Lv.1 倍率 130%
        int level = 1;

        // 100% 物理转冰 + 100% 冰冷转电：只转换一次，冰不连锁转电；再加 80% 物理转火使物理总转化 180% 触发缩放
        BuildAffixList list = ListOf(
            ("词缀 1", "T1", "100% 物理伤害转化为冰冷伤害"),
            ("词缀 2", "T1", "100% 冰冷伤害转化为闪电伤害"),
            ("词缀 3", "T1", "80% 物理伤害转化为火焰伤害"));

        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(state, BuildAffixListBuilder.Build(state), attack, level);
        Assert.True(result.Elements[BasicFlatElements.Physical].HasValue);
        Assert.Equal(6 * 1.30, result.Elements[BasicFlatElements.Physical].FinalValue, 6);

        BasicFlatDamageResult converted = BasicFlatDamageCalculator.Calculate(
            state,
            Merge(BuildAffixListBuilder.Build(state), list),
            attack,
            level);

        double total = 6 * 1.30; // 7.8
        // 源物理总转化 180% 等比缩放为 100%：去冰冷 100/180，去火焰 80/180；物理剩余 0；冰冷不再连锁转闪电
        Assert.Equal(0, converted.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(total * (100.0 / 180.0), converted.Elements[BasicFlatElements.Cold].FinalValue, 6);
        Assert.Equal(total * (80.0 / 180.0), converted.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.Equal(0, converted.Elements[BasicFlatElements.Lightning].FinalValue, 6);
    }

    private static BuildAffixList Merge(BuildAffixList a, BuildAffixList b)
        => new(a.Groups.Concat(b.Groups).ToList(), a.Tabs, a.ItemCount + b.ItemCount, a.AffixCount + b.AffixCount, 0);

    [Fact]
    public void Attack_Uses_Weapon_Base_Local_Modifiers_And_Attack_Added_With_Weapon1_Priority()
    {
        var state = new BuildState();
        EquipmentInstance claw = state.Equipment.AddBase("nailclaw"); // 固有 6-6 物理
        Assert.True(state.Equipment.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));

        EquipmentAffixDefinition localPhysPct = EquipmentAffixDatabase.Default.FindAffix("equipment.claw.prefix.107010080")!;
        EquipmentAffixDefinition localPhysFlat = EquipmentAffixDatabase.Default.FindAffix("equipment.claw.prefix.106010080")!;
        EquipmentAffixTier pctTier = localPhysPct.BestTier;
        EquipmentAffixTier flatTier = localPhysFlat.BestTier;
        double pctVal = pctTier.Ranges[0].Max; // 局部物理%上限值
        double r1 = flatTier.Ranges[0].Max, r2 = flatTier.Ranges[1].Max; // 局部物理附加两个区间满值
        Assert.True(claw.SetPrefix(0, localPhysPct, pctTier.Tier, new[] { pctVal }));
        Assert.True(claw.SetPrefix(1, localPhysFlat, flatTier.Tier, new[] { r1, r2 }));

        Skill attack = SkillDatabase.Default.Find("Leap_Attack")!;
        // 武器局部：DisplayText 渲染后区间为 r1 - r2，均值 (r1+r2)/2；物理基础 = (6 + 局部均值) * (1 + pctVal/100)
        double localFlatMean = (r1 + r2) / 2.0;
        double weaponPhys = (6.0 + localFlatMean) * (1.0 + pctVal / 100.0);

        BuildAffixList affixList = Merge(
            BuildAffixListBuilder.Build(state),
            ListOf(
                ("词缀 1", "T1", "攻击附加 (10-20) - (30-40) 点闪电伤害"),   // (15+35)/2 = 25 闪电（攻击附加均值）
                ("词缀 2", "T1", "法术附加 500 - 600 点物理伤害"),           // 法术附加对攻击无效
                ("词缀 3", "T1", "攻击和法术附加 10 - 20 点腐蚀伤害")));      // 攻击也吃攻击和法术附加：(10+20)/2 = 15

        BasicFlatDamageResult result = BasicFlatDamageCalculator.Calculate(state, affixList, attack, 1);

        // 跃击 Lv.1 伤害倍率 130%
        Assert.Equal(1.30, result.Multiplier, 6);
        Assert.Equal(weaponPhys * 1.30, result.Elements[BasicFlatElements.Physical].FinalValue, 6);
        Assert.Equal(25 * 1.30, result.Elements[BasicFlatElements.Lightning].FinalValue, 6);
        Assert.Equal(15 * 1.30, result.Elements[BasicFlatElements.Erosion].FinalValue, 6);
        Assert.Equal(0, result.Elements[BasicFlatElements.Fire].FinalValue, 6);

        // 切换为法术技能时：不吃武器基础伤害，法术附加与攻击和法术附加生效
        Skill spell = SkillDatabase.Default.Find("Chromatic_Shot")!;
        BasicFlatDamageResult asSpell = BasicFlatDamageCalculator.Calculate(state, affixList, spell, 20);
        Assert.Equal(664.5 + 550 * 1.23, asSpell.Elements[BasicFlatElements.Physical].FinalValue, 6); // 法术附加 500-600 均值 550 对法术生效
        Assert.Equal(0, asSpell.Elements[BasicFlatElements.Lightning].FinalValue, 6); // 攻击附加仅攻击生效，法术不吃
        Assert.Equal(15 * 1.23, asSpell.Elements[BasicFlatElements.Erosion].FinalValue, 6);
        Assert.Equal(0, asSpell.Elements[BasicFlatElements.Fire].FinalValue, 6);
        Assert.Equal(0, result.Elements[BasicFlatElements.Cold].FinalValue, 6);
    }

    [Fact]
    public void Skill_Self_Conversion_From_Description_And_Level_Scaling_Apply()
    {
        var state = new BuildState();
        EquipmentInstance claw = state.Equipment.AddBase("nailclaw");
        Assert.True(state.Equipment.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));

        // 寒冰射击：攻击技能，技能描述自带「该技能 100% 物理伤害转化为冰冷伤害」
        Skill iceShot = SkillDatabase.Default.Find("Ice_Shot")!;
        BasicFlatDamageResult res1 = BasicFlatDamageCalculator.Calculate(state, BuildAffixListBuilder.Build(state), iceShot, 1);
        Assert.Equal(6 * 2.79, res1.Elements[BasicFlatElements.Cold].FinalValue, 6);
        Assert.Equal(0, res1.Elements[BasicFlatElements.Physical].FinalValue, 6);

        // 切换不同等级：倍率与面板值随等级变化
        Skill spell = SkillDatabase.Default.Find("Chromatic_Shot")!;
        BasicFlatDamageResult lv1 = BasicFlatDamageCalculator.Calculate(state, BuildAffixList.Empty, spell, 1);
        Assert.Equal((6 + 11) / 2.0 + 0, lv1.Elements[BasicFlatElements.Physical].FinalValue, 6); // 面板基础点伤本身不乘倍率
        Assert.Equal(1.14, lv1.Multiplier, 6);

        // 未选择技能时全部为 0（全部隐藏）
        BasicFlatDamageResult none = BasicFlatDamageCalculator.Calculate(state, BuildAffixListBuilder.Build(state), null, 20);
        Assert.All(none.Elements, e => Assert.False(e.HasValue));
    }
}
