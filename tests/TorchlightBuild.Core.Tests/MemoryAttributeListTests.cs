using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验角色页左下「追忆属性」汇总：同名相加、稀有度基础取值、roll 值、纯文本词条去重。</summary>
public class MemoryAttributeListTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;

    private static MemoryDefinition Origin => Db[MemoryKind.Origin];

    private static MemoryDefinition Discipline => Db[MemoryKind.Discipline];

    private static MemoryDefinition Progress => Db[MemoryKind.Progress];

    private static MemoryAffixDefinition Affix(MemoryDefinition memory, MemoryAffixSlot slot, string name)
        => memory.PoolOf(slot).First(a => a.Name == name);

    private static string[] Texts(MemoryLoadout loadout)
        => MemoryAttributeListBuilder.Build(loadout).Select(l => l.DisplayText).ToArray();

    [Fact]
    public void Build_EmptyLoadout_ReturnsEmpty()
    {
        Assert.Empty(MemoryAttributeListBuilder.Build(null));
        Assert.Empty(MemoryAttributeListBuilder.Build(new MemoryLoadout()));
    }

    [Fact]
    public void Build_DefaultBaseAffixes_ListsBaseStatsWithRarityValues()
    {
        var loadout = new MemoryLoadout();
        loadout.Origin.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));
        loadout.Discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "最大生命"));
        loadout.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));

        IReadOnlyList<MemoryAttributeLine> lines = MemoryAttributeListBuilder.Build(loadout);
        Assert.Equal(new[] { "+70 力量", "+257 最大生命", "+28% 攻击速度" }, lines.Select(l => l.DisplayText));
        Assert.All(lines, l => Assert.True(l.HasValue));
        Assert.Equal(new[] { "力量", "最大生命", "攻击速度" }, lines.Select(l => l.Name));
        Assert.Equal(new[] { "+70", "+257", "+28%" }, lines.Select(l => l.ValueText));

        // 稀有度切换后基础属性按对应档位取值
        loadout.Origin.SetRarity(MemoryRarity.Excellent);
        Assert.Equal("+90 力量", MemoryAttributeListBuilder.Build(loadout)[0].DisplayText);
        loadout.Origin.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal("+110 力量", MemoryAttributeListBuilder.Build(loadout)[0].DisplayText);
    }

    [Fact]
    public void Build_SumsSameStatAcrossMemories_AndKeepsFlatAndPercentSeparate()
    {
        var loadout = new MemoryLoadout();
        loadout.Origin.SetRarity(MemoryRarity.Pinnacle); // 至臻最高 T0：固有 T1 可选
        loadout.Discipline.SetRarity(MemoryRarity.Pinnacle);
        loadout.Origin.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"));
        loadout.Origin.SetInherent(1, Affix(Origin, MemoryAffixSlot.Inherent, "最大生命"));
        loadout.Discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "最大生命"));
        loadout.Discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "暴击伤害"));
        loadout.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));

        // 两件至臻追忆的「暴击伤害」T1（满值 42%）相加为 +84%；「最大生命」固定值 +403（至臻基础）与百分比 +14% 分开列出
        Assert.Equal(
            new[] { "+110 力量", "+84% 暴击伤害", "+14% 最大生命", "+403 最大生命", "+28% 攻击速度" },
            Texts(loadout));
    }

    [Fact]
    public void Build_RandomAffix_UsesSelectedRollValueAndTraitLevelIsListed()
    {
        var loadout = new MemoryLoadout();
        MemoryAffixDefinition range = Affix(Origin, MemoryAffixSlot.Random, "技能范围");
        int tier = range.TierCount - 1; // T3
        MemoryAffixTier selected = range.TierAt(tier);
        double roll = selected.Min!.Value; // 取下限 roll
        loadout.Origin.SetRandom(0, range, tier, selected.RatioForValue(roll));
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"));

        IReadOnlyList<MemoryAttributeLine> lines = MemoryAttributeListBuilder.Build(loadout);
        Assert.Equal("+2 英雄特性等级", lines[0].DisplayText);
        Assert.Equal($"+{MemoryAffixTier.FormatNumber(roll)}% 技能范围", lines[1].DisplayText);
    }

    [Fact]
    public void Build_TextAffixes_AreListedWithoutValueAndDeduplicated()
    {
        var loadout = new MemoryLoadout();
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "免疫减速"));
        loadout.Discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "免疫减速"));
        loadout.Progress.SetInherent(0, Affix(Progress, MemoryAffixSlot.Inherent, "免疫致盲"));

        IReadOnlyList<MemoryAttributeLine> lines = MemoryAttributeListBuilder.Build(loadout);
        Assert.Equal(new[] { "免疫减速", "免疫致盲" }, lines.Select(l => l.DisplayText));
        Assert.All(lines, l => Assert.False(l.HasValue));
        Assert.All(lines, l => Assert.Equal(string.Empty, l.ValueText));
    }
}
