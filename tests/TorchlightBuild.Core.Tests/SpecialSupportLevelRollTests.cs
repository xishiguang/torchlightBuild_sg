using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 专属辅助（华贵 / 崇高）规则测试：
/// 等级只有 Lv.1 ~ Lv.5（每级使被辅助技能额外 +4% 伤害，默认 Lv.5）；Tier 档位文本数值区间按 roll 比例折算；
/// 装配层存储 / 夹取 / 换档复位；存档往返；计算链路按等级与 roll 值生效。
/// </summary>
public sealed class SpecialSupportLevelRollTests
{
    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    [Fact]
    public void SpecialSupportRules_Level1To5_FourPercentPerLevel()
    {
        Assert.Equal(1, SkillRules.SpecialSupportMinLevel);
        Assert.Equal(5, SkillRules.SpecialSupportMaxLevel);
        Assert.Equal(5, SkillRules.SpecialSupportDefaultLevel);
        Assert.Equal(4, SkillRules.SpecialSupportExtraDamagePerLevel);

        Skill duel = Skill("Focused_Slash_Duel_Magnificent");
        Assert.True(duel.IsSpecialSupport);
        Assert.Equal(5, duel.MaxLevel);
        for (int level = 1; level <= 5; level++)
        {
            Assert.Contains($"被辅助技能额外 +{level * 4}% 伤害", duel.TextAt(level));
        }

        // 越界等级夹到 1 ~ 5（原 20 级文本即 Lv.5 的 +20%）
        Assert.Equal(duel.TextAt(1), duel.TextAt(0));
        Assert.Equal(duel.TextAt(5), duel.TextAt(20));

        // 召唤物专属辅助同样按等级改写「被辅助技能召唤的召唤物额外 +N% 伤害」
        Skill thunder = Skill("Summon_Thunder_Magus_Lightning_Ward_Magnificent");
        Assert.Contains("被辅助技能召唤的召唤物额外 +4% 伤害", thunder.TextAt(1));
        Assert.Contains("被辅助技能召唤的召唤物额外 +20% 伤害", thunder.TextAt(5));

        // 无基础增伤行的专属辅助（寒冰传送：履冰）保持原文，不随等级变化
        Skill thinIce = Skill("Frigid_Transmission_Thin_Ice_Noble");
        Assert.Equal(thinIce.SimpleText, thinIce.TextAt(1));
        Assert.Equal(thinIce.SimpleText, thinIce.TextAt(5));

        // 全部 313 个专属辅助等级上限均为 5
        var special = SkillDatabase.Default.SupportSkills.Where(s => s.IsSpecialSupport).ToList();
        Assert.Equal(313, special.Count);
        Assert.All(special, s => Assert.Equal(5, s.MaxLevel));
        // 普通辅助仍是 1 ~ 40
        Assert.Equal(40, Skill("Added_Fire_Damage").MaxLevel);
    }

    [Fact]
    public void TierTextRoll_ExtractAndMaterialize()
    {
        Skill duel = Skill("Focused_Slash_Duel_Magnificent");
        string tier0 = duel.TierTextAt(0)!;
        IReadOnlyList<AffixRange> ranges = SkillTierRoll.ExtractRanges(tier0);
        Assert.Contains(ranges, r => Math.Abs(r.Min - 75) < 1e-9 && Math.Abs(r.Max - 85) < 1e-9);

        // 未传比例：返回原文（保留区间）
        Assert.Contains("(75–85)%", duel.TierTextAt(0));

        // 满值（比例 1）= 上限，与原口径一致
        string full = duel.TierTextAt(0, new[] { 1.0 })!;
        Assert.Contains("85%", full);
        Assert.DoesNotContain("(75–85)", full);

        // 下限（比例 0）
        string low = duel.TierTextAt(0, new[] { 0.0 })!;
        Assert.Contains("75%", low);
        Assert.DoesNotContain("(75–85)", low);

        // 中间值线性插值
        string mid = duel.TierTextAt(0, new[] { 0.5 })!;
        Assert.Contains("80%", mid);

        // 未提供的比例按 1（满值）处理，越界比例钳制到 [0, 1]
        Assert.Equal(full, duel.TierTextAt(0, new[] { 1.0, 0.0 }));
        Assert.Equal(low, duel.TierTextAt(0, new[] { -3.0 }));

        // EffectTextAt = 基础等级文本（Lv × 4%）+ 折算后的档位文本
        string effect = duel.EffectTextAt(1, 0, new[] { 0.0 })!;
        Assert.Contains("被辅助技能额外 +4% 伤害", effect);
        Assert.Contains("75%", effect);
        Assert.DoesNotContain("(75–85)", effect);
    }

    [Fact]
    public void TierTextRoll_HandlesMultipleRanges_NegativesAndDecimals()
    {
        const string text = "效果一 (6.5–7.0)% 与 效果二 (-8–-6)%";
        IReadOnlyList<AffixRange> ranges = SkillTierRoll.ExtractRanges(text);
        Assert.Equal(2, ranges.Count);
        Assert.Equal(6.5, ranges[0].Min, 9);
        Assert.Equal(7.0, ranges[0].Max, 9);
        Assert.Equal(-8.0, ranges[1].Min, 9);
        Assert.Equal(-6.0, ranges[1].Max, 9);

        Assert.Equal("效果一 6.5% 与 效果二 -8%", SkillTierRoll.Materialize(text, new[] { 0.0, 0.0 }));
        Assert.Equal("效果一 7% 与 效果二 -6%", SkillTierRoll.Materialize(text, new[] { 1.0, 1.0 }));
        Assert.Equal("效果一 6.75% 与 效果二 -7%", SkillTierRoll.Materialize(text, new[] { 0.5, 0.5 }));

        // 无区间文本 / 空文本原样返回
        Assert.Empty(SkillTierRoll.ExtractRanges("没有区间"));
        Assert.Equal("没有区间", SkillTierRoll.Materialize("没有区间", new[] { 0.5 }));
        Assert.Equal(string.Empty, SkillTierRoll.Materialize(null, new[] { 0.5 }));
    }

    [Fact]
    public void TierTextRoll_RollValues_MatchEquipmentConvention()
    {
        // 整数区间且跨度 ≤ 100：列出全部整数
        IReadOnlyList<double> ints = SkillTierRoll.RollValues(new AffixRange(75, 85));
        Assert.Equal(11, ints.Count);
        Assert.Equal(75, ints[0], 9);
        Assert.Equal(80, ints[5], 9);
        Assert.Equal(85, ints[^1], 9);

        // 小数区间：10 等分取点
        IReadOnlyList<double> decimals = SkillTierRoll.RollValues(new AffixRange(6.5, 7.0));
        Assert.Equal(11, decimals.Count);
        Assert.Equal(6.5, decimals[0], 9);
        Assert.Equal(6.55, decimals[1], 9);
        Assert.Equal(7.0, decimals[^1], 9);

        // 跨度 > 100 的整数区间：10 等分取点
        IReadOnlyList<double> wide = SkillTierRoll.RollValues(new AffixRange(0, 200));
        Assert.Equal(11, wide.Count);
        Assert.Equal(0, wide[0], 9);
        Assert.Equal(20, wide[1], 9);
        Assert.Equal(200, wide[^1], 9);

        // 固定值：无 roll 选项
        Assert.Empty(SkillTierRoll.RollValues(new AffixRange(5, 5)));
    }

    [Fact]
    public void Loadout_SpecialSupport_DefaultLevel5_ClampsTierAndRolls()
    {
        var loadout = new SkillLoadout();
        loadout.SetSkill(false, 0, "Focused_Slash");
        loadout.SetSupport(false, 0, 2, "Focused_Slash_Duel_Magnificent");

        // 选择专属辅助后默认 Lv.5、Tier 0、无 roll（全部满值）
        Assert.Equal(5, loadout.GetSupportLevel(false, 0, 2));
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 2));
        Assert.Empty(loadout.GetSupportRolls(false, 0, 2));

        // 等级夹到 1 ~ 5
        loadout.SetSupportLevel(false, 0, 2, 20);
        Assert.Equal(5, loadout.GetSupportLevel(false, 0, 2));
        loadout.SetSupportLevel(false, 0, 2, 1);
        Assert.Equal(1, loadout.GetSupportLevel(false, 0, 2));
        loadout.SetSupportLevel(false, 0, 2, 0);
        Assert.Equal(1, loadout.GetSupportLevel(false, 0, 2));

        // roll 比例钳制到 [0, 1]；换 T 阶后复位为默认满值（空）
        loadout.SetSupportRolls(false, 0, 2, new[] { 0.25, 1.5, -1.0 });
        Assert.Equal(new[] { 0.25, 1.0, 0.0 }, loadout.GetSupportRolls(false, 0, 2));
        loadout.SetSupportTier(false, 0, 2, 2);
        Assert.Equal(2, loadout.GetSupportTier(false, 0, 2));
        Assert.Empty(loadout.GetSupportRolls(false, 0, 2));
        loadout.SetSupportRolls(false, 0, 2, new[] { 0.5 });
        Assert.Equal(new[] { 0.5 }, loadout.GetSupportRolls(false, 0, 2));
        // 传空列表 = 恢复全部满值
        loadout.SetSupportRolls(false, 0, 2, null);
        Assert.Empty(loadout.GetSupportRolls(false, 0, 2));

        // 重新放入辅助 / 清空辅助：等级、档位、roll 一并复位
        loadout.SetSupportRolls(false, 0, 2, new[] { 0.4 });
        loadout.SetSupport(false, 0, 2, "Focused_Slash_Duel_Magnificent");
        Assert.Equal(5, loadout.GetSupportLevel(false, 0, 2));
        Assert.Equal(0, loadout.GetSupportTier(false, 0, 2));
        Assert.Empty(loadout.GetSupportRolls(false, 0, 2));
        loadout.SetSupport(false, 0, 2, null);
        Assert.Empty(loadout.GetSupportRolls(false, 0, 2));

        // 空槽位设置档位 / roll 抛异常
        Assert.Throws<InvalidOperationException>(() => loadout.SetSupportTier(false, 1, 0, 1));
        Assert.Throws<InvalidOperationException>(() => loadout.SetSupportRolls(false, 1, 0, new[] { 0.5 }));

        // 普通辅助默认仍是 20 级、上限 40
        loadout.SetSupport(false, 0, 1, "Added_Fire_Damage");
        Assert.Equal(20, loadout.GetSupportLevel(false, 0, 1));
        loadout.SetSupportLevel(false, 0, 1, 99);
        Assert.Equal(40, loadout.GetSupportLevel(false, 0, 1));
    }

    [Fact]
    public void DataTransfer_ExportsAndImportsSpecialSupportLevelTierRolls()
    {
        var source = new BuildState();
        source.Skills.SetSkill(false, 0, "Focused_Slash");
        source.Skills.SetSupport(false, 0, 2, "Focused_Slash_Duel_Magnificent");
        source.Skills.SetSupportLevel(false, 0, 2, 3);
        source.Skills.SetSupportTier(false, 0, 2, 1);
        source.Skills.SetSupportRolls(false, 0, 2, new[] { 0.4 });
        string json = BuildDataTransfer.Serialize(source, "0.1.0");

        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var supportNode = node["skills"]!["rows"]![0]!["supports"]![2]!;
        Assert.Equal(3, supportNode["level"]!.GetValue<int>());
        Assert.Equal(1, supportNode["tier"]!.GetValue<int>());
        Assert.Equal(0.4, supportNode["rolls"]![0]!.GetValue<double>(), 9);

        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);
        Assert.Equal(3, target.Skills.GetSupportLevel(false, 0, 2));
        Assert.Equal(1, target.Skills.GetSupportTier(false, 0, 2));
        Assert.Equal(new[] { 0.4 }, target.Skills.GetSupportRolls(false, 0, 2));

        // 旧快照（无 rolls 字段）：按默认满值（空列表）
        var legacyNode = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        legacyNode["skills"]!["rows"]![0]!["supports"]![2]!.AsObject().Remove("rolls");
        var legacyTarget = new BuildState();
        BuildDataTransfer.ImportJson(legacyTarget, legacyNode.ToJsonString());
        Assert.Equal(3, legacyTarget.Skills.GetSupportLevel(false, 0, 2));
        Assert.Empty(legacyTarget.Skills.GetSupportRolls(false, 0, 2));
    }

    [Fact]
    public void SupportDamage_UsesSpecialSupportLevelAndRollRatios()
    {
        Skill support = Skill("Focused_Slash_Duel_Magnificent");
        var ctx = new SupportEffectContext(NearbyEnemyCount: 1);

        // Lv.1 = 基础 +4%，Tier 0 roll 下限 75%
        var lowSupports = new[] { new EffectiveSupport(support, 1, 1.0, false, null, 0, new[] { 0.0 }) };
        SupportDamageResult low = SupportDamageResolver.Resolve(
            lowSupports, Skill("Focused_Slash"), hasCurseSource: true, isNearEnemy: true, context: ctx);
        Assert.Equal(1.04 * 1.75, low.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // Lv.5 = 基础 +20%，Tier 0 roll 满值 85%
        var highSupports = new[] { new EffectiveSupport(support, 5, 1.0, false, null, 0, new[] { 1.0 }) };
        SupportDamageResult high = SupportDamageResolver.Resolve(
            highSupports, Skill("Focused_Slash"), hasCurseSource: true, isNearEnemy: true, context: ctx);
        Assert.Equal(1.2 * 1.85, high.ElementExtraFactors[BasicFlatElements.Physical], 6);

        // 不给 roll 比例等价于满值
        var defaultSupports = new[] { new EffectiveSupport(support, 5, 1.0, false, null, 0) };
        SupportDamageResult defaulted = SupportDamageResolver.Resolve(
            defaultSupports, Skill("Focused_Slash"), hasCurseSource: true, isNearEnemy: true, context: ctx);
        Assert.Equal(high.ElementExtraFactors[BasicFlatElements.Physical], defaulted.ElementExtraFactors[BasicFlatElements.Physical], 9);
    }
}
