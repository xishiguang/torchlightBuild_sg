using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>追忆词缀 roll 值：可选值列表、区间内取值、展示文本替换、写回追忆状态并进入汇总 / 词缀列表。</summary>
public class MemoryRollTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;

    private static MemoryDefinition Origin => Db[MemoryKind.Origin];

    private static MemoryAffixDefinition Affix(MemoryAffixSlot slot, string name)
        => Origin.PoolOf(slot).First(a => a.Name == name);

    private static MemoryAffixDefinition FireMaxResistance => Affix(MemoryAffixSlot.Inherent, "火焰抗性上限");

    // ---------- 档位：可选 roll 值 ----------

    [Fact]
    public void RollValues_IntegerRange_EnumeratesAllIntegers()
    {
        MemoryAffixTier tier = FireMaxResistance.TierAt(0); // +(2-4)% 火焰抗性上限
        Assert.Equal("+(2-4)% 火焰抗性上限", tier.Text);
        Assert.Equal(new double[] { 2, 3, 4 }, tier.RollValues());

        MemoryAffixTier critDamage = Affix(MemoryAffixSlot.Inherent, "暴击伤害").TierAt(0); // +(38-42)%
        Assert.Equal(new double[] { 38, 39, 40, 41, 42 }, critDamage.RollValues());

        MemoryAffixTier critDamageWorst = Affix(MemoryAffixSlot.Inherent, "暴击伤害").TierAt(2); // +(12-18)%
        Assert.Equal(new double[] { 12, 13, 14, 15, 16, 17, 18 }, critDamageWorst.RollValues());
    }

    [Fact]
    public void RollValues_FixedAndTextOnly_AreEmpty()
    {
        MemoryAffixTier fixedTier = Affix(MemoryAffixSlot.Inherent, "英雄特性等级").TierAt(0); // +2 英雄特性等级
        Assert.Empty(fixedTier.RollValues());

        MemoryAffixTier textOnly = Affix(MemoryAffixSlot.Inherent, "免疫减速").TierAt(0); // 免疫减速
        Assert.Empty(textOnly.RollValues());
    }

    [Fact]
    public void RatioForValue_MapsRangeEndpoints()
    {
        MemoryAffixTier tier = FireMaxResistance.TierAt(0);
        Assert.Equal(0.0, tier.RatioForValue(2), 6);
        Assert.Equal(0.5, tier.RatioForValue(3), 6);
        Assert.Equal(1.0, tier.RatioForValue(4), 6);
        Assert.Equal(0.0, tier.RatioForValue(-10), 6); // 越界钳制
        Assert.Equal(1.0, tier.RatioForValue(99), 6);

        // 固定值没有区间：恒为上限 1
        Assert.Equal(1.0, Affix(MemoryAffixSlot.Inherent, "英雄特性等级").TierAt(0).RatioForValue(2), 6);
    }

    // ---------- 档位：按 roll 值渲染文本 ----------

    [Fact]
    public void TextForValue_ReplacesRangeWithRolledValue()
    {
        MemoryAffixTier tier = FireMaxResistance.TierAt(0);
        Assert.Equal("+2% 火焰抗性上限", tier.TextForValue(2));
        Assert.Equal("+3% 火焰抗性上限", tier.TextForValue(3));
        Assert.Equal("+4% 火焰抗性上限", tier.TextForValue(4));

        MemoryAffixTier critDamage = Affix(MemoryAffixSlot.Inherent, "暴击伤害").TierAt(0);
        Assert.Equal("+40% 暴击伤害", critDamage.TextForValue(40));
    }

    [Fact]
    public void TextForValue_FixedValueAndTextOnly_StayUnchanged()
    {
        Assert.Equal("+2 英雄特性等级", Affix(MemoryAffixSlot.Inherent, "英雄特性等级").TierAt(0).TextForValue(2));
        Assert.Equal("+32% 技能范围", Affix(MemoryAffixSlot.Inherent, "技能范围").TierAt(0).TextForValue(32));
        Assert.Equal("免疫减速", Affix(MemoryAffixSlot.Inherent, "免疫减速").TierAt(0).TextForValue(0));
    }

    [Fact]
    public void TextForValue_NegativeRange_KeepsMinusSign()
    {
        MemoryAffixTier curse = Affix(MemoryAffixSlot.Inherent, "受到诅咒效果").TierAt(0); // (-60--40)% 受到诅咒效果
        Assert.Equal("-60% 受到诅咒效果", curse.TextForValue(-60));
        Assert.Equal("-50% 受到诅咒效果", curse.TextForValue(-50));
        Assert.Equal("-40% 受到诅咒效果", curse.TextForValue(-40));
    }

    [Fact]
    public void TextForScaledValue_ScalesFixedAndRangeValues_LeavesTextOnlyUnchanged()
    {
        MemoryAffixTier strength = Origin.BaseAffixes[0].TierAt(1); // +90 力量（卓越固定值）
        Assert.Equal("+90 力量", strength.TextForScaledValue(90));
        Assert.Equal("+36 力量", strength.TextForScaledValue(36));
        Assert.Equal("+40.5 力量", strength.TextForScaledValue(40.5));

        MemoryAffixTier tier = FireMaxResistance.TierAt(0); // +(2-4)% 火焰抗性上限
        Assert.Equal("+2% 火焰抗性上限", tier.TextForScaledValue(2));

        Assert.Equal("免疫减速", Affix(MemoryAffixSlot.Inherent, "免疫减速").TierAt(0).TextForScaledValue(0.4));
    }

    // ---------- 写回追忆状态 ----------

    [Fact]
    public void MemoryState_SetAffixRoll_UpdatesValueAndDisplayText()
    {
        var memory = new MemoryState(MemoryKind.Origin);
        MemoryAffixDefinition def = FireMaxResistance;
        memory.SetRarity(MemoryRarity.Excellent); // 卓越最高 T1：固有 T1 可选
        memory.SetInherent(0, def, 0);

        // 默认满值：上限 4
        MemoryAffixRef initial = memory.GetAffix(MemoryAffixSlot.Inherent, 0)!;
        Assert.Equal(4, initial.Value);
        Assert.Equal("+4% 火焰抗性上限", initial.DisplayText);
        Assert.Equal("+(2-4)% 火焰抗性上限", initial.Text); // 原始区间文本不变

        // roll 到中间值 3
        memory.SetAffixRoll(MemoryAffixSlot.Inherent, 0, def.TierAt(0).RatioForValue(3));
        MemoryAffixRef rolled = memory.GetAffix(MemoryAffixSlot.Inherent, 0)!;
        Assert.Equal(3, rolled.Value);
        Assert.Equal("+3% 火焰抗性上限", rolled.DisplayText);
        Assert.Equal("T1", rolled.TierBadge);
        Assert.Same(def, rolled.Definition);

        // roll 到下限 2
        memory.SetAffixRoll(MemoryAffixSlot.Inherent, 0, def.TierAt(0).RatioForValue(2));
        Assert.Equal(2, memory.GetAffix(MemoryAffixSlot.Inherent, 0)!.Value);
        Assert.Equal("+2% 火焰抗性上限", memory.GetAffix(MemoryAffixSlot.Inherent, 0)!.DisplayText);
    }

    [Fact]
    public void MemoryState_SetAffixRoll_OnEmptySlot_IsIgnored()
    {
        var memory = new MemoryState(MemoryKind.Origin);
        memory.SetAffixRoll(MemoryAffixSlot.Random, 1, 0.5);
        memory.SetAffixRoll(MemoryAffixSlot.Base, 0, 0.5);
        Assert.Null(memory.GetAffix(MemoryAffixSlot.Random, 1));
        Assert.Null(memory.BaseAffix);
    }

    [Fact]
    public void MemoryState_RolledValue_FlowsIntoSummaryAndCalculation()
    {
        var state = new BuildState { Level = 90 };
        MemoryState origin = state.Memories.Origin;
        origin.SetRarity(MemoryRarity.Pinnacle);

        // 固有：移动速度 +(18-22)% → roll 到 20
        MemoryAffixDefinition moveSpeed = Affix(MemoryAffixSlot.Inherent, "移动速度");
        origin.SetInherent(0, moveSpeed, 0);
        Assert.Equal(22, MemoryCalculator.Summarize(state.Memories).MovementSpeedIncreasedPercent, 6);

        origin.SetAffixRoll(MemoryAffixSlot.Inherent, 0, moveSpeed.TierAt(0).RatioForValue(20));
        Assert.Equal(20, MemoryCalculator.Summarize(state.Memories).MovementSpeedIncreasedPercent, 6);

        // 移动速度 = 6.5 × (1 + 20%) = 7.8（默认值已烘焙进 BuildState，这里仅验证汇总 + 文本）
        Assert.Equal("+20% 移动速度", origin.GetAffix(MemoryAffixSlot.Inherent, 0)!.DisplayText);
    }

    [Fact]
    public void BuildAffixList_ShowsRolledText()
    {
        var state = new BuildState();
        MemoryState origin = state.Memories.Origin;
        origin.SetRarity(MemoryRarity.Pinnacle); // 至臻最高 T0：固有 T1 可选
        origin.SetInherent(0, FireMaxResistance, 0);
        origin.SetInherent(1, Affix(MemoryAffixSlot.Inherent, "暴击伤害"), 0);

        BuildAffixGroup group = BuildAffixListBuilder.Build(state).Groups[0];
        Assert.Equal("+4% 火焰抗性上限", group.Lines[1].Text); // 默认上限
        Assert.Equal("+42% 暴击伤害", group.Lines[2].Text);

        origin.SetAffixRoll(MemoryAffixSlot.Inherent, 0, FireMaxResistance.TierAt(0).RatioForValue(3));
        origin.SetAffixRoll(MemoryAffixSlot.Inherent, 1, Affix(MemoryAffixSlot.Inherent, "暴击伤害").TierAt(0).RatioForValue(40));

        group = BuildAffixListBuilder.Build(state).Groups[0];
        Assert.Equal("+3% 火焰抗性上限", group.Lines[1].Text);
        Assert.Equal("T1", group.Lines[1].TierBadge);
        Assert.Equal("+40% 暴击伤害", group.Lines[2].Text);
    }
}
