using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验追忆固有词缀可选 T 阶：切换档位后数值、roll 品质比例、徽标、属性汇总与计算页词缀列表同步更新。</summary>
public class MemoryAffixTierSelectionTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;

    private static MemoryAffixDefinition Affix(MemoryKind kind, MemoryAffixSlot slot, string name)
        => Db[kind].PoolOf(slot).First(a => a.Name == name);

    [Fact]
    public void SetAffixTier_ChangesInherentTierAndKeepsRatio()
    {
        var origin = new MemoryState(MemoryKind.Origin);
        MemoryAffixDefinition crit = Affix(MemoryKind.Origin, MemoryAffixSlot.Inherent, "暴击伤害");
        Assert.True(crit.TierCount >= 3);

        origin.SetInherent(0, crit); // 默认 T1 满值
        Assert.Equal("T1", origin.InherentAffixes[0]!.TierBadge);
        Assert.Equal(42, origin.InherentAffixes[0]!.Value);
        Assert.Equal("+42% 暴击伤害", origin.InherentAffixes[0]!.DisplayText);

        origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, 2); // 切到 T3
        MemoryAffixRef t3 = origin.InherentAffixes[0]!;
        Assert.Equal(2, t3.TierIndex);
        Assert.Equal("T3", t3.TierBadge);
        Assert.Equal(18, t3.Value);
        Assert.Equal("+18% 暴击伤害", t3.DisplayText);

        // 保持品质比例：T3 中值（ratio 0.5 = 15）切回 T2 区间中值（20~26 → 23）
        origin.SetAffixRoll(MemoryAffixSlot.Inherent, 0, 0.5);
        Assert.Equal(15, origin.InherentAffixes[0]!.Value);
        origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, 1);
        Assert.Equal("T2", origin.InherentAffixes[0]!.TierBadge);
        Assert.Equal(0.5, origin.InherentAffixes[0]!.Ratio, 9);
        Assert.Equal(23, origin.InherentAffixes[0]!.Value);

        // 越界档位自动钳制
        origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, 99);
        Assert.Equal(crit.TierCount - 1, origin.InherentAffixes[0]!.TierIndex);
        origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, -3);
        Assert.Equal(0, origin.InherentAffixes[0]!.TierIndex);
    }

    [Fact]
    public void SetAffixTier_IgnoresEmptySlotAndBaseAffix()
    {
        var origin = new MemoryState(MemoryKind.Origin);
        origin.SetAffixTier(MemoryAffixSlot.Inherent, 1, 2); // 空槽忽略
        Assert.Null(origin.InherentAffixes[1]);

        origin.SetBaseAffix(Affix(MemoryKind.Origin, MemoryAffixSlot.Base, "力量")); // 稀有 30 级 → 稀有档
        string? baseTierLabel = origin.BaseAffixTierLabel;
        int baseTierIndex = origin.BaseAffix!.TierIndex;
        origin.SetAffixTier(MemoryAffixSlot.Base, 0, 0); // 基础词条不随 T 阶方法改变
        Assert.Equal(baseTierIndex, origin.BaseAffix!.TierIndex);
        Assert.Equal(baseTierLabel, origin.BaseAffixTierLabel);
    }

    [Fact]
    public void SetAffixTier_SyncsSummaryAttributeListAndBuildAffixList()
    {
        var state = new BuildState();
        var loadout = new MemoryLoadout();
        MemoryState origin = state.Memories.Origin;
        loadout.Origin.SetInherent(0, Affix(MemoryKind.Origin, MemoryAffixSlot.Inherent, "暴击伤害"));
        origin.SetInherent(0, Affix(MemoryKind.Origin, MemoryAffixSlot.Inherent, "暴击伤害"));
        loadout.Origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, 2);

        Assert.Equal("+18% 暴击伤害", MemoryAttributeListBuilder.Build(loadout).Single(l => l.Name == "暴击伤害").DisplayText);

        origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, 2);
        BuildAffixGroup group = BuildAffixListBuilder.Build(state).Groups
            .First(g => g.SourceBadge == "追忆" && g.ItemTitle.Contains("追忆 1"));
        BuildAffixLine line = group.Lines.Single(l => l.SlotLabel == "固有 1");
        Assert.Equal("T3", line.TierBadge);
        Assert.Equal("+18% 暴击伤害", line.Text);
        Assert.Equal("+18% 暴击伤害", MemoryAttributeListBuilder.Build(state.Memories).Single(l => l.Name == "暴击伤害").DisplayText);
    }
}
