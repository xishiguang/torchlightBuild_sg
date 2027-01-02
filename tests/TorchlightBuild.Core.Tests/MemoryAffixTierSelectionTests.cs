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
        var origin = new MemoryState(MemoryKind.Origin) { };
        origin.SetRarity(MemoryRarity.Pinnacle); // 至臻最高 T0，固有 T1 可选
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

    [Fact]
    public void RarityCapsBestTier_AndAllowedTierIndicesFollowRarity()
    {
        // 稀有最高 T2 / 卓越最高 T1 / 至臻最高 T0
        Assert.Equal(2, MemoryRules.BestAllowedTierNumber(MemoryRarity.Rare));
        Assert.Equal(1, MemoryRules.BestAllowedTierNumber(MemoryRarity.Excellent));
        Assert.Equal(0, MemoryRules.BestAllowedTierNumber(MemoryRarity.Pinnacle));
        Assert.Equal("T2", MemoryRules.BestAllowedTierLabel(MemoryRarity.Rare));
        Assert.Equal("T1", MemoryRules.BestAllowedTierLabel(MemoryRarity.Excellent));
        Assert.Equal("T0", MemoryRules.BestAllowedTierLabel(MemoryRarity.Pinnacle));

        // 固有词缀（T1 / T2 / T3）：稀有只能选 T2 起，卓越 / 至臻均可选 T1
        MemoryAffixDefinition inherent = Db.Affixes.Find("memory.origin.inherent.crit-damage")!;
        Assert.Equal(1, inherent.FirstAllowedTierIndexForRarity(MemoryRarity.Rare));
        Assert.Equal(0, inherent.FirstAllowedTierIndexForRarity(MemoryRarity.Excellent));
        Assert.Equal(0, inherent.FirstAllowedTierIndexForRarity(MemoryRarity.Pinnacle));
        Assert.Equal(new[] { 1, 2 }, inherent.AllowedTierIndicesForRarity(MemoryRarity.Rare).ToArray());
        Assert.Equal(new[] { 0, 1, 2 }, inherent.AllowedTierIndicesForRarity(MemoryRarity.Pinnacle).ToArray());

        // 随机词缀（T0 / T1 / T2 / T3）：稀有限 T2 起，卓越是 T1 起，至臻才能选 T0
        MemoryAffixDefinition random = Db.Affixes.Find("memory.origin.random.physical-skill-crit-damage")!;
        Assert.Equal(2, random.FirstAllowedTierIndexForRarity(MemoryRarity.Rare));
        Assert.Equal(1, random.FirstAllowedTierIndexForRarity(MemoryRarity.Excellent));
        Assert.Equal(0, random.FirstAllowedTierIndexForRarity(MemoryRarity.Pinnacle));
        Assert.Equal(new[] { 2, 3 }, random.AllowedTierIndicesForRarity(MemoryRarity.Rare).ToArray());
        Assert.Equal(new[] { 1, 2, 3 }, random.AllowedTierIndicesForRarity(MemoryRarity.Excellent).ToArray());
        Assert.Equal(new[] { 0, 1, 2, 3 }, random.AllowedTierIndicesForRarity(MemoryRarity.Pinnacle).ToArray());
        Assert.Equal(2, random.ClampTierIndexForRarity(0, MemoryRarity.Rare));
        Assert.Equal(1, random.ClampTierIndexForRarity(0, MemoryRarity.Excellent));
        Assert.Equal(0, random.ClampTierIndexForRarity(0, MemoryRarity.Pinnacle));
        Assert.Equal(3, random.ClampTierIndexForRarity(3, MemoryRarity.Rare));
        Assert.False(random.IsTierIndexAllowedForRarity(0, MemoryRarity.Excellent));
        Assert.False(random.IsTierIndexAllowedForRarity(1, MemoryRarity.Rare));
        Assert.True(random.IsTierIndexAllowedForRarity(2, MemoryRarity.Rare));

        // 基础词条不受 T 阶上限约束（档位由稀有度另外换算）
        MemoryAffixDefinition baseAffix = Db.Affixes.Find("memory.origin.base.strength")!;
        Assert.Equal(0, baseAffix.FirstAllowedTierIndexForRarity(MemoryRarity.Rare));
    }

    [Fact]
    public void SetInherentAndSetRandom_ClampTierToRarityLimit()
    {
        MemoryAffixDefinition inherent = Db.Affixes.Find("memory.origin.inherent.crit-damage")!;
        MemoryAffixDefinition random = Db.Affixes.Find("memory.origin.random.physical-skill-crit-damage")!;

        var origin = new MemoryState(MemoryKind.Origin);
        Assert.Equal(MemoryRarity.Rare, origin.Rarity); // 默认稀有

        origin.SetInherent(0, inherent, tierIndex: 0); // 请求 T1，超出稀有上限 → 钳制为 T2
        Assert.Equal(1, origin.InherentAffixes[0]!.TierIndex);
        Assert.Equal("T2", origin.InherentAffixes[0]!.TierBadge);
        Assert.Equal("+26% 暴击伤害", origin.InherentAffixes[0]!.DisplayText);

        origin.SetRandom(0, random, tierIndex: 0); // 请求 T0，超出稀有上限 → 钳制为 T2
        Assert.Equal(2, origin.RandomAffixes[0]!.TierIndex);
        Assert.Equal("T2", origin.RandomAffixes[0]!.TierBadge);
        Assert.Equal("+41% 物理技能暴击伤害", origin.RandomAffixes[0]!.DisplayText);

        // 调档请求越过上限也被钳制回 T2，T3 允许
        origin.SetAffixTier(MemoryAffixSlot.Random, 0, 0);
        Assert.Equal(2, origin.RandomAffixes[0]!.TierIndex);
        origin.SetAffixTier(MemoryAffixSlot.Inherent, 0, 0);
        Assert.Equal(1, origin.InherentAffixes[0]!.TierIndex);
        origin.SetAffixTier(MemoryAffixSlot.Random, 0, 3);
        Assert.Equal(3, origin.RandomAffixes[0]!.TierIndex);

        // 卓越：固有 T1 可选，随机 T0 钳制为 T1
        origin.SetRarity(MemoryRarity.Excellent);
        origin.SetInherent(0, inherent, tierIndex: 0);
        Assert.Equal(0, origin.InherentAffixes[0]!.TierIndex);
        Assert.Equal("T1", origin.InherentAffixes[0]!.TierBadge);
        origin.SetRandom(0, random, tierIndex: 0);
        Assert.Equal(1, origin.RandomAffixes[0]!.TierIndex);
        Assert.Equal("+53% 物理技能暴击伤害", origin.RandomAffixes[0]!.DisplayText);

        // 至臻：随机 T0 可选
        origin.SetRarity(MemoryRarity.Pinnacle);
        origin.SetRandom(0, random, tierIndex: 0);
        Assert.Equal(0, origin.RandomAffixes[0]!.TierIndex);
        Assert.Equal("+65% 物理技能暴击伤害", origin.RandomAffixes[0]!.DisplayText);
    }

    [Fact]
    public void SetRarity_ClampsExistingTiersAndKeepsRatio()
    {
        MemoryAffixDefinition inherent = Db.Affixes.Find("memory.origin.inherent.crit-damage")!;
        MemoryAffixDefinition random = Db.Affixes.Find("memory.origin.random.physical-skill-crit-damage")!;

        var origin = new MemoryState(MemoryKind.Origin);
        origin.SetRarity(MemoryRarity.Pinnacle);
        origin.SetInherent(0, inherent, tierIndex: 0, ratio: 0.5); // T1 中值 40
        origin.SetRandom(0, random, tierIndex: 0, ratio: 0.5);     // T0 中值 60
        Assert.Equal(0, origin.InherentAffixes[0]!.TierIndex);
        Assert.Equal(0, origin.RandomAffixes[0]!.TierIndex);

        // 降为卓越：固有 T1 仍允许；随机 T0 超出上限 → T1，品质比例保留
        origin.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(0, origin.InherentAffixes[0]!.TierIndex);
        Assert.Equal(1, origin.RandomAffixes[0]!.TierIndex);
        Assert.Equal("T1", origin.RandomAffixes[0]!.TierBadge);
        Assert.Equal(0.5, origin.RandomAffixes[0]!.Ratio, 9);
        Assert.Equal(48, origin.RandomAffixes[0]!.Value); // T1 43~53 中值 48

        // 降为稀有：固有 T1 → T2，随机 T1 → T2
        origin.SetRarity(MemoryRarity.Rare);
        Assert.Equal(1, origin.InherentAffixes[0]!.TierIndex);
        Assert.Equal("T2", origin.InherentAffixes[0]!.TierBadge);
        Assert.Equal(0.5, origin.InherentAffixes[0]!.Ratio, 9);
        Assert.Equal(23, origin.InherentAffixes[0]!.Value); // T2 20~26 中值 23
        Assert.Equal(2, origin.RandomAffixes[0]!.TierIndex);
        Assert.Equal("T2", origin.RandomAffixes[0]!.TierBadge);
        Assert.Equal(0.5, origin.RandomAffixes[0]!.Ratio, 9);
        Assert.Equal(36, origin.RandomAffixes[0]!.Value); // T2 31~41 中值 36

        // 再升回至臻：只解除上限，不会自动升档
        origin.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal(1, origin.InherentAffixes[0]!.TierIndex);
        Assert.Equal(2, origin.RandomAffixes[0]!.TierIndex);
    }

    [Fact]
    public void ImportJson_ClampsTierOverRarityLimit_AndWarns()
    {
        MemoryAffixDefinition random = Db.Affixes.Find("memory.origin.random.physical-skill-crit-damage")!;
        var source = new BuildState();
        source.Memories.Origin.SetRarity(MemoryRarity.Pinnacle);
        source.Memories.Origin.SetRandom(0, random, tierIndex: 0);
        string json = BuildDataTransfer.Serialize(source);

        // 把本源追忆的稀有度改为稀有（其余配置不变），随机 T0 超出稀有上限
        int originStart = json.IndexOf("\"kind\": 1", StringComparison.Ordinal);
        Assert.True(originStart >= 0);
        const string rarityText = "\"rarity\": \"Pinnacle\"";
        int rarityIndex = json.IndexOf(rarityText, originStart, StringComparison.Ordinal);
        Assert.True(rarityIndex > originStart);
        json = json[..rarityIndex] + "\"rarity\": \"Rare\"" + json[(rarityIndex + rarityText.Length)..];

        var imported = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(imported, json);
        Assert.Contains(summary.Warnings, w => w.Contains("物理技能暴击伤害", StringComparison.Ordinal)
            && w.Contains("超出稀有品质上限（最高 T2）", StringComparison.Ordinal)
            && w.Contains("已调整为 T2", StringComparison.Ordinal));
        Assert.Equal(MemoryRarity.Rare, imported.Memories.Origin.Rarity);
        Assert.Equal(2, imported.Memories.Origin.RandomAffixes[0]!.TierIndex);
        Assert.Equal("T2", imported.Memories.Origin.RandomAffixes[0]!.TierBadge);
    }
}
