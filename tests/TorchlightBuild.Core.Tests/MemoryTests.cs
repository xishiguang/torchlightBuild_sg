using TorchlightBuild.Core;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Memories;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验追忆：词缀库数据完整性、标签过滤、稀有度与等级上限、特性等级加成、汇总进入计算。</summary>
public class MemoryTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;

    private static MemoryDefinition Origin => Db[MemoryKind.Origin];

    private static MemoryDefinition Discipline => Db[MemoryKind.Discipline];

    private static MemoryDefinition Progress => Db[MemoryKind.Progress];

    private static MemoryAffixDefinition Affix(MemoryDefinition memory, MemoryAffixSlot slot, string name)
        => memory.PoolOf(slot).First(a => a.Name == name);

    // ---------- 数据完整性 ----------

    [Fact]
    public void Database_LoadsThreeMemoriesWithTlildbCounts()
    {
        Assert.Equal(3, Db.Memories.Count);
        Assert.Equal(new[] { 1, 2, 3 }, Db.Memories.Select(m => m.Slot));
        Assert.Equal(new[] { "本源的追忆", "守己的追忆", "奋进的追忆" }, Db.Memories.Select(m => m.Name));
        Assert.Equal(new[] { "Memory_of_Origin", "Memory_of_Discipline", "Memory_of_Progress" }, Db.Memories.Select(m => m.Slug));

        foreach (MemoryDefinition memory in Db.Memories)
        {
            Assert.Equal(5, memory.BaseAffixes.Count);
            Assert.Equal(37, memory.InherentAffixes.Count);
            Assert.Equal(36, memory.RandomAffixes.Count);
        }

        // tlidb「词缀 /234」：基础 15 + 固有 111 + 随机 108
        Assert.Equal(234, Db.Affixes.Count);
        Assert.Equal(15, Db.Affixes.All.Count(a => a.Slot == MemoryAffixSlot.Base));
        Assert.Equal(111, Db.Affixes.All.Count(a => a.Slot == MemoryAffixSlot.Inherent));
        Assert.Equal(108, Db.Affixes.All.Count(a => a.Slot == MemoryAffixSlot.Random));
        Assert.Equal(234, Db.Affixes.All.Select(a => a.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void BaseAffixPool_DiffersPerMemoryKind()
    {
        Assert.Equal(new[] { "力量", "敏捷", "智慧", "伤害", "召唤物伤害" }, Origin.BaseAffixes.Select(a => a.Name));
        Assert.Equal(new[] { "最大生命", "最大魔力", "护甲值", "闪避值", "最大护盾" }, Discipline.BaseAffixes.Select(a => a.Name));
        Assert.Equal(
            new[] { "攻击速度", "施法速度", "移动速度", "召唤物攻击速度", "召唤物施法速度" },
            Progress.BaseAffixes.Select(a => a.Name));

        // 属性键与 StatKeys 对齐：护甲值 → 护甲
        Assert.Equal(StatKeys.Armor, Affix(Discipline, MemoryAffixSlot.Base, "护甲值").Stat);
        Assert.Equal(StatKeys.Strength, Affix(Origin, MemoryAffixSlot.Base, "力量").Stat);
        Assert.Equal(StatKeys.MovementSpeed, Affix(Progress, MemoryAffixSlot.Base, "移动速度").Stat);
    }

    [Fact]
    public void AffixTierCounts_MatchTlidb_TierOrderIsBestToWorst()
    {
        foreach (MemoryAffixDefinition affix in Db.Affixes.FindBySlot(MemoryAffixSlot.Base))
        {
            Assert.Equal(3, affix.TierCount);
            Assert.Equal("至臻", affix.TierAt(0).Label); // 至臻档最好
            Assert.Equal("卓越", affix.TierAt(1).Label);
            Assert.Equal("稀有", affix.TierAt(2).Label); // 稀有档最差
            Assert.True(affix.TierAt(0).ValueAt(1) > affix.TierAt(2).ValueAt(1), affix.Id);
        }

        foreach (MemoryAffixDefinition affix in Db.Affixes.FindBySlot(MemoryAffixSlot.Inherent))
        {
            Assert.InRange(affix.TierCount, 1, 3);
            Assert.Equal("1", affix.TierAt(0).Label);
            if (affix.TierCount == 3)
            {
                Assert.True(affix.TierAt(0).ValueAt(1) > affix.TierAt(2).ValueAt(1), affix.Id);
            }
        }

        foreach (MemoryAffixDefinition affix in Db.Affixes.FindBySlot(MemoryAffixSlot.Random))
        {
            Assert.Equal(4, affix.TierCount);
            Assert.Equal("0", affix.TierAt(0).Label); // 随机词缀 T0 最好
            Assert.Equal("3", affix.TierAt(3).Label);
        }
    }

    [Fact]
    public void FixedInherentAffixes_HaveSingleTier()
    {
        MemoryAffixDefinition traitLevel = Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级");
        Assert.Equal(1, traitLevel.TierCount);
        Assert.Equal(2, traitLevel.ValueAt(0));
        Assert.Equal(StatKeys.TraitLevel, traitLevel.Stat);

        MemoryAffixDefinition moveSpeed = Affix(Origin, MemoryAffixSlot.Inherent, "移动速度");
        Assert.Equal(1, moveSpeed.TierCount);
        Assert.Equal(18, moveSpeed.TierAt(0).ValueAt(0));
        Assert.Equal(22, moveSpeed.TierAt(0).ValueAt(1));
    }

    [Fact]
    public void PureTextAffixes_AreNotNumeric()
    {
        MemoryAffixDefinition immuneSlow = Affix(Origin, MemoryAffixSlot.Inherent, "免疫减速");
        Assert.False(immuneSlow.Numeric);
        Assert.False(immuneSlow.TierAt(0).HasNumeric);
        Assert.Equal(0, immuneSlow.ValueAt(0));

        MemoryAffixDefinition critDamage = Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害");
        Assert.True(critDamage.Numeric);
        Assert.Equal(new double[] { 42, 26, 18 }, Enumerable.Range(0, 3).Select(i => critDamage.ValueAt(i, 1.0)));
        Assert.Equal(new double[] { 38, 20, 12 }, Enumerable.Range(0, 3).Select(i => critDamage.ValueAt(i, 0.0)));
    }

    // ---------- 标签与词缀库过滤 ----------

    [Fact]
    public void AffixTags_ContainSourceMemoryKindAndSlot()
    {
        foreach (MemoryDefinition memory in Db.Memories)
        {
            foreach (MemoryAffixDefinition affix in memory.Affixes)
            {
                Assert.Equal(new[] { AffixTags.Reminiscence, memory.Name, affix.Slot.DisplayName() }, affix.Tags);
            }
        }
    }

    [Fact]
    public void FindEligible_FiltersByContainerTags()
    {
        IReadOnlyList<MemoryAffixDefinition> originBase = Db.Affixes.FindEligible(Origin.ContainerTags(MemoryAffixSlot.Base));
        Assert.Equal(5, originBase.Count);
        Assert.All(originBase, a => Assert.StartsWith("memory.origin.base.", a.Id));

        IReadOnlyList<MemoryAffixDefinition> originInherent = Db.Affixes.FindEligible(Origin.ContainerTags(MemoryAffixSlot.Inherent));
        Assert.Equal(37, originInherent.Count);
        Assert.All(originInherent, a => Assert.StartsWith("memory.origin.inherent.", a.Id));

        IReadOnlyList<MemoryAffixDefinition> originRandom = Db.Affixes.FindEligible(Origin.ContainerTags(MemoryAffixSlot.Random));
        Assert.Equal(36, originRandom.Count);
        Assert.All(originRandom, a => Assert.Equal(MemoryAffixSlot.Random, a.Slot));

        // 容器标签 = { 追忆, 本源的追忆, 基础词条 }：不会放进守己的追忆的基础词条，也不会混入固有 / 随机词条
        Assert.DoesNotContain(originBase, a => a.Id.StartsWith("memory.discipline.", StringComparison.Ordinal));
        Assert.All(originBase, a => Assert.True(a.IsEligibleFor(Origin.ContainerTags(MemoryAffixSlot.Base))));
        Assert.All(originBase, a => Assert.False(a.IsEligibleFor(Origin.ContainerTags(MemoryAffixSlot.Inherent))));
        Assert.All(originBase, a => Assert.False(a.IsEligibleFor(Discipline.ContainerTags(MemoryAffixSlot.Base))));

        // 定义自带的可选列表与词缀库过滤结果一致
        Assert.Equal(originBase.Select(a => a.Id), Origin.Eligible(MemoryAffixSlot.Base).Select(a => a.Id));
        Assert.Equal(37, Discipline.Eligible(MemoryAffixSlot.Inherent).Count);
        Assert.Equal(36, Progress.Eligible(MemoryAffixSlot.Random).Count);
    }

    [Fact]
    public void MemoryAffixLibrary_ImportRejectsDuplicateIds()
    {
        var library = new MemoryAffixLibrary();
        library.Import(Db.Affixes.All);
        Assert.Equal(234, library.Count);
        Assert.Equal(15, library.FindBySlot(MemoryAffixSlot.Base).Count());
        Assert.Equal(3, library.FindByStat(StatKeys.TraitLevel).Count()); // 三个追忆各有一条「英雄特性等级」
        Assert.Equal(78, library.FindByTag(AffixTags.MemoryOrigin).Count()); // 本源：5 基础 + 37 固有 + 36 随机

        MemoryAffixDefinition first = Origin.BaseAffixes[0];
        Assert.Throws<InvalidOperationException>(() => library.Add(first));
        Assert.Throws<InvalidOperationException>(() => library.Import(new[] { Origin.BaseAffixes[1], Origin.BaseAffixes[1] }));
        Assert.Equal(234, library.Count);
        Assert.Same(first, library.Find(first.Id));
    }

    [Fact]
    public void AffixReadOnlyCollections_DoNotAllowWrongSlotAssignment()
    {
        var state = new MemoryState(MemoryKind.Origin);
        Assert.Throws<ArgumentException>(() => state.SetInherent(0, Affix(Origin, MemoryAffixSlot.Random, "技能范围")));
        Assert.Throws<ArgumentException>(() => state.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害")));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetInherent(2, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害")));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetRandom(-1, Affix(Origin, MemoryAffixSlot.Random, "技能范围")));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryLoadout()[0]);
    }

    // ---------- 稀有度与等级 ----------

    [Theory]
    [InlineData(MemoryRarity.Rare, "稀有", "紫", 30)]
    [InlineData(MemoryRarity.Excellent, "卓越", "金", 40)]
    [InlineData(MemoryRarity.Pinnacle, "至臻", "红", 50)]
    public void Rarity_HasExpectedNameColorAndLevel(MemoryRarity rarity, string name, string color, int level)
    {
        Assert.Equal(name, rarity.DisplayName());
        Assert.Equal(color, rarity.ColorName());
        Assert.Equal(level, rarity.MaxLevel());
    }

    [Fact]
    public void OnlyThreeRarities_Remain_AndCommonMagicAreDeleted()
    {
        Assert.Equal(
            new[] { MemoryRarity.Rare, MemoryRarity.Excellent, MemoryRarity.Pinnacle },
            MemoryRarities.All);
        Assert.Equal(new[] { "稀有", "卓越", "至臻" }, MemoryRarities.All.Select(r => r.DisplayName()));
        Assert.DoesNotContain("普通", Enum.GetNames(typeof(MemoryRarity)));
        Assert.DoesNotContain("魔法", Enum.GetNames(typeof(MemoryRarity)));
        Assert.DoesNotContain("Common", Enum.GetNames(typeof(MemoryRarity)));
        Assert.DoesNotContain("Magic", Enum.GetNames(typeof(MemoryRarity)));
    }

    [Fact]
    public void Level_IsBoundToRarity_AndCannotBeModified()
    {
        var state = new MemoryState(MemoryKind.Origin);
        Assert.Equal(MemoryRarity.Rare, state.Rarity); // 默认稀有
        Assert.Equal(30, state.Level);                 // 默认 30 级
        Assert.Equal(30, state.MaxLevel);

        state.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(40, state.Level);
        Assert.Equal(40, state.MaxLevel);

        state.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal(50, state.Level);
        Assert.Equal(50, state.MaxLevel);

        state.SetRarity(MemoryRarity.Rare);
        Assert.Equal(30, state.Level);

        // 追忆等级不可修改：不提供 SetLevel 方法，Level 属性也没有 setter
        Assert.Null(typeof(MemoryState).GetMethod("SetLevel"));
        Assert.Null(typeof(MemoryState).GetProperty(nameof(MemoryState.Level))!.SetMethod);
    }

    [Theory]
    [InlineData(MemoryRarity.Rare, 1)]
    [InlineData(MemoryRarity.Excellent, 1)]
    [InlineData(MemoryRarity.Pinnacle, 2)]
    public void TraitLevelBonus_ComesFromBoundMemoryLevel(MemoryRarity rarity, int expected)
    {
        var state = new MemoryState(MemoryKind.Origin);
        state.SetRarity(rarity);
        Assert.Equal(rarity.MaxLevel(), state.Level);
        Assert.Equal(expected, MemoryRules.TraitLevelBonusFromLevel(state.Level));
        Assert.Equal(expected, state.TraitLevelBonusFromLevel);
    }

    // ---------- 基础词条随稀有度三档变化 ----------

    [Fact]
    public void BaseAffix_ValuesFollowThreeRarityTiers()
    {
        // 稀有 / 卓越 / 至臻 三档数值表
        (MemoryKind Kind, string Name, double Rare, double Excellent, double Pinnacle)[] expected =
        {
            (MemoryKind.Origin, "力量", 70, 90, 110),
            (MemoryKind.Origin, "敏捷", 70, 90, 110),
            (MemoryKind.Origin, "智慧", 70, 90, 110),
            (MemoryKind.Origin, "伤害", 84, 108, 132),
            (MemoryKind.Origin, "召唤物伤害", 84, 108, 132),
            (MemoryKind.Discipline, "最大生命", 257, 330, 403),
            (MemoryKind.Discipline, "最大魔力", 140, 180, 220),
            (MemoryKind.Discipline, "最大护盾", 408, 525, 642),
            (MemoryKind.Discipline, "护甲值", 3700, 4320, 5280),
            (MemoryKind.Discipline, "闪避值", 3700, 4320, 5280),
            (MemoryKind.Progress, "召唤物攻击速度", 28, 36, 44),
            (MemoryKind.Progress, "召唤物施法速度", 28, 36, 44),
            (MemoryKind.Progress, "攻击速度", 28, 36, 44),
            (MemoryKind.Progress, "施法速度", 28, 36, 44),
            (MemoryKind.Progress, "移动速度", 19, 25, 30),
        };

        Assert.Equal(15, expected.Length);
        Assert.Equal(15, Db.Affixes.FindBySlot(MemoryAffixSlot.Base).Count());

        foreach (var e in expected)
        {
            MemoryAffixDefinition affix = Affix(Db[e.Kind], MemoryAffixSlot.Base, e.Name);
            Assert.Equal(e.Rare, affix.ValueForRarity(MemoryRarity.Rare));
            Assert.Equal(e.Excellent, affix.ValueForRarity(MemoryRarity.Excellent));
            Assert.Equal(e.Pinnacle, affix.ValueForRarity(MemoryRarity.Pinnacle));
            Assert.Equal("稀有", affix.TierAt(affix.TierIndexForRarity(MemoryRarity.Rare)).Label);
            Assert.Equal("卓越", affix.TierAt(affix.TierIndexForRarity(MemoryRarity.Excellent)).Label);
            Assert.Equal("至臻", affix.TierAt(affix.TierIndexForRarity(MemoryRarity.Pinnacle)).Label);
        }

        // 展示文本随稀有度档位：力量 70 / 90 / 110；伤害 84% / 108% / 132%；移动速度 19% / 25% / 30%
        MemoryAffixDefinition strength = Affix(Origin, MemoryAffixSlot.Base, "力量");
        Assert.Equal("+70 力量", strength.TierAt(2).Text);
        Assert.Equal("+90 力量", strength.TierAt(1).Text);
        Assert.Equal("+110 力量", strength.TierAt(0).Text);
        MemoryAffixDefinition damage = Affix(Origin, MemoryAffixSlot.Base, "伤害");
        Assert.Equal("+84% 伤害", damage.TierAt(2).Text);
        Assert.Equal("+132% 伤害", damage.TierAt(0).Text);
        MemoryAffixDefinition move = Affix(Progress, MemoryAffixSlot.Base, "移动速度");
        Assert.Equal("+19% 移动速度", move.TierAt(2).Text);
        Assert.Equal("+25% 移动速度", move.TierAt(1).Text);
        Assert.Equal("+30% 移动速度", move.TierAt(0).Text);

        // 基础词条必须按稀有度取值，不能对非基础词条调用
        Assert.Throws<InvalidOperationException>(() => Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害").ValueForRarity(MemoryRarity.Rare));
    }

    [Fact]
    public void BaseAffix_TierFollowsRarity()
    {
        MemoryAffixDefinition strength = Affix(Origin, MemoryAffixSlot.Base, "力量");
        var state = new MemoryState(MemoryKind.Origin);
        state.SetRarity(MemoryRarity.Pinnacle);
        state.SetBaseAffix(strength);

        // 至臻 50 级：至臻档（+110 力量）
        Assert.Equal(50, state.Level);
        Assert.Equal(110, state.BaseAffixValue);
        Assert.Equal("至臻", state.BaseAffixTierLabel);

        // 稀有 30 级：稀有档（+70 力量）
        state.SetRarity(MemoryRarity.Rare);
        Assert.Equal(30, state.Level);
        Assert.Equal(70, state.BaseAffixValue);
        Assert.Equal("稀有", state.BaseAffixTierLabel);

        // 卓越 40 级：卓越档（+90 力量）
        state.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(40, state.Level);
        Assert.Equal(90, state.BaseAffixValue);
        Assert.Equal("卓越", state.BaseAffixTierLabel);
        Assert.Equal(strength.ValueForRarity(MemoryRarity.Excellent), state.BaseAffixValue);

        state.SetBaseAffix(null);
        Assert.Null(state.BaseAffix);
        Assert.Equal(0, state.BaseAffixValue);
        Assert.Equal(string.Empty, state.BaseAffixText);
    }

    [Fact]
    public void AffixRef_BadgeAndRatio()
    {
        MemoryAffixDefinition critDamage = Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害");
        var top = new MemoryAffixRef(critDamage, 0, 1.0);
        var low = new MemoryAffixRef(critDamage, 0, 0.0);
        Assert.Equal("T1", top.TierBadge);
        Assert.Equal(42, top.Value);
        Assert.Equal(38, low.Value);
        Assert.Equal("+(38-42)% 暴击伤害", top.Text);

        var third = new MemoryAffixRef(critDamage, 2);
        Assert.Equal("T3", third.TierBadge);
        Assert.Equal(18, third.Value);

        // 越界档位钳制
        Assert.Equal("T3", new MemoryAffixRef(critDamage, 99).TierBadge);
        Assert.Equal("T1", new MemoryAffixRef(critDamage, -5).TierBadge);
    }

    // ---------- 汇总（同名相加） ----------

    [Fact]
    public void Summarize_DefaultLoadout_IsThreeRareThirtyMemories()
    {
        // 追忆默认稀有 30 级（等级由稀有度绑定）：三个槽位各提供特性等级 +1
        MemorySummary summary = MemoryCalculator.Summarize(new MemoryLoadout());
        Assert.Equal(3, summary.EquippedMemories);
        Assert.Equal(3, summary.TraitLevelFromMemoryLevel);
        Assert.Equal(3, summary.TraitLevelBonus);
        Assert.True(summary.HasAnyEffect);
        Assert.Equal(0, summary.Strength);
        Assert.Equal(0, summary.NumericAffixCount);

        // null 也能安全汇总
        Assert.Equal(0, MemoryCalculator.Summarize(null).EquippedMemories);
    }

    [Fact]
    public void Summarize_SameStatAffixesAreAdded()
    {
        var loadout = new MemoryLoadout();
        MemoryAffixDefinition moveSpeed = Affix(Origin, MemoryAffixSlot.Inherent, "移动速度");

        // 三个追忆各放一条「+(18-22)% 移动速度」T1（满值 22）：同名相加 = 66
        foreach (MemoryState memory in loadout.All)
        {
            memory.SetRarity(MemoryRarity.Rare); // 默认稀有 30 级
            memory.SetInherent(0, moveSpeed, tierIndex: 0);
        }

        MemorySummary summary = MemoryCalculator.Summarize(loadout);
        Assert.Equal(66, summary.MovementSpeedIncreasedPercent, 6);
        Assert.Equal(3, summary.EquippedMemories);
        Assert.Equal(3, summary.TraitLevelBonus); // 三个稀有 30 级追忆各 +1

        // 品质比例 0.5：每条取中值 20 → 合计 60
        loadout.Origin.SetInherent(0, moveSpeed, tierIndex: 0, ratio: 0.5);
        loadout.Discipline.SetInherent(0, moveSpeed, tierIndex: 0, ratio: 0.5);
        loadout.Progress.SetInherent(0, moveSpeed, tierIndex: 0, ratio: 0.5);
        Assert.Equal(60, MemoryCalculator.Summarize(loadout).MovementSpeedIncreasedPercent, 6);
    }

    [Fact]
    public void Summarize_MapsCoreStatsAndTraitBonus()
    {
        var loadout = new MemoryLoadout();

        // 本源的追忆：稀有 30 级 + 基础力量（稀有档 70）+ 固有暴击伤害 T2（26，稀有最高 T2）+ 固有英雄特性等级（+2）+ 随机攻击暴击值 T2（60）
        MemoryState origin = loadout.Origin;
        origin.SetRarity(MemoryRarity.Rare);
        origin.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));
        origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);
        origin.SetInherent(1, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 2);

        // 守己的追忆：卓越 40 级 + 基础最大生命（卓越档 330）+ 固有最大生命 T1（+14%）
        MemoryState discipline = loadout.Discipline;
        discipline.SetRarity(MemoryRarity.Excellent);
        discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "最大生命"));
        discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "最大生命"), 0);

        // 奋进的追忆：至臻 50 级 + 基础攻击速度（至臻档 44%）+ 随机攻击与施法速度 T0（+18%）
        MemoryState progress = loadout.Progress;
        progress.SetRarity(MemoryRarity.Pinnacle);
        progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));
        progress.SetRandom(1, Affix(Progress, MemoryAffixSlot.Random, "攻击与施法速度"), 0);

        MemorySummary summary = MemoryCalculator.Summarize(loadout);

        Assert.Equal(70, summary.Strength, 6);
        Assert.Equal(330, summary.LifeFlat, 6);
        Assert.Equal(14, summary.LifeIncreasedPercent, 6);
        Assert.Equal(62, summary.AttackSpeedIncreasedPercent, 6); // 基础攻击速度 44% + 随机「攻击与施法速度」18%
        Assert.Equal(18, summary.CastSpeedIncreasedPercent, 6);
        Assert.Equal(26, summary.CritDamageFlatPercent, 6);
        Assert.Equal(60, summary.AttackCritValueIncreasedPercent, 6);
        Assert.Equal(3, summary.EquippedMemories);
        Assert.Equal(4, summary.TraitLevelFromMemoryLevel); // 30 级 +1、40 级 +1、50 级 +2
        Assert.Equal(2, summary.TraitLevelFlat, 6);         // 固有「+2 英雄特性等级」
        Assert.Equal(6, summary.TraitLevelBonus);
    }

    [Fact]
    public void Summarize_TraitLevelBonus_FromRarityBoundLevelsAndAffixes()
    {
        var loadout = new MemoryLoadout();

        // 默认三个追忆都是稀有 30 级：各 +1，合计 3
        Assert.Equal(3, MemoryCalculator.Summarize(loadout).TraitLevelBonus);

        // 本源升为卓越 40 级：仍为 +1，合计不变
        loadout.Origin.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(3, MemoryCalculator.Summarize(loadout).TraitLevelBonus);

        // 本源升为至臻 50 级：50 级再 +1 → 本源 +2，合计 4
        loadout.Origin.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal(4, MemoryCalculator.Summarize(loadout).TraitLevelBonus);

        // 词条「+2 英雄特性等级」叠加在等级加成之上 → 本源 +4，合计 6
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(6, MemoryCalculator.Summarize(loadout).TraitLevelBonus);
    }

    [Fact]
    public void PureTextAffix_DoesNotChangeSummary()
    {
        var loadout = new MemoryLoadout();
        loadout.Origin.SetRarity(MemoryRarity.Rare);
        MemorySummary before = MemoryCalculator.Summarize(loadout);

        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "免疫减速"), 0);
        MemorySummary after = MemoryCalculator.Summarize(loadout);
        Assert.Equal(0, after.NumericAffixCount);
        Assert.Equal(before.MovementSpeedIncreasedPercent, after.MovementSpeedIncreasedPercent);
        Assert.Equal(before.Strength, after.Strength);
        Assert.Equal(3, after.EquippedMemories); // 三个默认稀有 30 级追忆都提供特性等级 +1
    }

    [Fact]
    public void Defaults_ApplyPinnacleFiftyWithFirstBaseAffixOnly()
    {
        var loadout = new MemoryLoadout();
        MemoryDefaults.Apply(loadout, Db);

        foreach (MemoryState memory in loadout.All)
        {
            Assert.Equal(MemoryRarity.Pinnacle, memory.Rarity);
            Assert.Equal(50, memory.Level);
            Assert.NotNull(memory.BaseAffix);
            Assert.Null(memory.InherentAffixes[0]);
            Assert.Null(memory.InherentAffixes[1]);
            Assert.Null(memory.RandomAffixes[0]);
            Assert.Null(memory.RandomAffixes[1]);
        }

        MemorySummary summary = MemoryCalculator.Summarize(loadout);
        Assert.Equal(110, summary.Strength, 6);              // 本源·力量 至臻档
        Assert.Equal(403, summary.LifeFlat, 6);              // 守己·最大生命 至臻档
        Assert.Equal(44, summary.AttackSpeedIncreasedPercent, 6); // 奋进·攻击速度 至臻档
        Assert.Equal(6, summary.TraitLevelFromMemoryLevel); // 三个 50 级追忆各 +2
        Assert.Equal(6, summary.TraitLevelBonus);
        Assert.Equal(3, summary.EquippedMemories);
    }

    // ---------- 汇总进入计算 ----------

    [Fact]
    public void DamageCalculator_UsesMemoryAffixes()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Attack,
            SkillAttributes = GameAttribute.Strength,
            Strength = 300,
            Dexterity = 0,
            Intelligence = 0,
            SkillBaseDamage = 100,
            BaseSpeed = 1.0,
            SpeedIncreasedPercent = 0,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            BaseCritValue = 500,
            AddedCritValue = 0,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 150,
        };

        // 追忆：本源 稀有 30 级（基础力量 +70）+ 固有暴击伤害 T1（+42%）+ 随机攻击暴击值 T2（+60%）
        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));
        state.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);
        state.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 2);

        // 奋进 至臻 50 级：基础攻击速度 44% + 随机攻击与施法速度 T0 18% + 固有移动速度 T1 22%
        state.Memories.Progress.SetRarity(MemoryRarity.Pinnacle);
        state.Memories.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));
        state.Memories.Progress.SetRandom(0, Affix(Progress, MemoryAffixSlot.Random, "攻击与施法速度"), 0);
        state.Memories.Progress.SetInherent(0, Affix(Progress, MemoryAffixSlot.Inherent, "移动速度"), 0);

        BuildResult result = BuildCalculator.Calculate(state);

        // 属性点 = 300 + 70 = 370 → 属性乘区 = 1 + 0.005 × 370 = 2.85
        Assert.Equal(370, result.Damage.AttributePoints, 6);
        Assert.Equal(2.85, result.Damage.AttributeMultiplier, 6);

        // 暴击值 = 500 × (1 + 60%) = 800 → 暴击率 8%；暴击伤害 = 150 + 26 = 176% → 1.76（稀有最高 T2）
        Assert.Equal(800, result.Damage.FinalCritValue, 6);
        Assert.Equal(0.08, result.Damage.CritChance, 6);
        Assert.Equal(1.76, result.Damage.CritDamageMultiplier, 6);
        Assert.Equal(1.0 + 0.08 * 0.76, result.Damage.CritExpectedMultiplier, 6);

        // 攻速 = 1.0 × (1 + 44% + 18%) = 1.62 → 间隔 1 / 1.62
        Assert.Equal(1.62, result.Damage.Speed, 6);
        Assert.Equal(1.0 / 1.62, result.Damage.IntervalSeconds, 6);

        // 移动速度 = 6.5 × (1 + 22%) = 7.93
        Assert.Equal(7.93, result.Character.MovementSpeed, 6);

        // 追忆汇总随结果返回：本源 30 级 +1、守己默认 30 级 +1、奋进 50 级 +2
        Assert.Equal(4, result.Memories.TraitLevelFromMemoryLevel);
        Assert.Equal(4, result.Memories.TraitLevelBonus);
    }

    [Fact]
    public void SpellDamage_UsesCastSpeedAndSpellCritAffixesOnly()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.Spell,
            SkillAttributes = GameAttribute.Intelligence,
            Strength = 0,
            Intelligence = 0,
            SkillBaseDamage = 100,
            BaseSpeed = 1.0,
            SpeedIncreasedPercent = 0,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            BaseCritValue = 500,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 150,
        };

        // 奋进：基础攻击速度 44%（法术不吃）+ 随机攻击与施法速度 T0（+18% 同时作用于施法速度）
        state.Memories.Progress.SetRarity(MemoryRarity.Pinnacle);
        state.Memories.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));
        state.Memories.Progress.SetRandom(0, Affix(Progress, MemoryAffixSlot.Random, "攻击与施法速度"), 0);

        // 本源：稀有最高 T2 → 随机法术暴击值请求 T1 被钳制为 T2（+60%）生效、随机攻击暴击值请求 T0 被钳制为 T2（+60%）对法术不生效
        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "法术暴击值"), 1);
        state.Memories.Origin.SetRandom(1, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 0);

        DamageResult damage = DamageCalculator.Calculate(state);

        Assert.Equal(1.18, damage.Speed, 6);            // 仅 +18% 施法速度
        Assert.Equal(800, damage.FinalCritValue, 6);    // 500 × (1 + 60%)
        Assert.Equal(0.08, damage.CritChance, 6);
    }

    [Fact]
    public void SurvivalCalculator_UsesMemoryAffixes()
    {
        var state = new BuildState
        {
            Level = 90,
            EnemyLevel = 90,
            Armor = 0,
            Evasion = 0,
            LifeFlatBonus = 0,
            LifeIncreasedPercent = 0,
            EnergyShieldFlatBonus = 0,
            EnergyShieldIncreasedPercent = 0,
            FireResistancePercent = 0,
            IceResistancePercent = 0,
            LightningResistancePercent = 0,
            ErosionResistancePercent = 0,
            ResistanceCapBonusPercent = 0,
        };

        // 守己 卓越 40 级：基础最大生命 +330、基础护甲值、固有最大生命 T1（+14%）、固有护甲值 T1（+30%）
        state.Memories.Discipline.SetRarity(MemoryRarity.Excellent);
        state.Memories.Discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "最大生命"));
        state.Memories.Discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "最大生命"), 0);
        state.Memories.Discipline.SetInherent(1, Affix(Discipline, MemoryAffixSlot.Inherent, "护甲值"), 0);

        // 奋进 卓越 40 级：基础移动速度（卓越档 25%）
        state.Memories.Progress.SetRarity(MemoryRarity.Excellent);
        state.Memories.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "移动速度"));

        SurvivalResult survival = SurvivalCalculator.Calculate(state);

        // 最大生命 = (1207 + 330) × 1.14 = 1752.18
        Assert.Equal(1752.18, survival.MaxLife, 6);
        Assert.Equal(1752.18, survival.EffectivePool, 6);

        // 基础移动速度卓越档 = 25% → 6.5 × 1.25 = 8.125
        Assert.Equal(8.125, BuildCalculator.MovementSpeed(state), 6);

        // 护甲仍是 0（基础档位里没有护甲）
        Assert.Equal(0, survival.Armor, 6);
    }

    [Fact]
    public void SurvivalCalculator_ArmorAndEvasionFlatWithPercent()
    {
        var state = new BuildState
        {
            Level = 90,
            EnemyLevel = 90,
            Armor = 1000,
            Evasion = 500,
            LifeIncreasedPercent = 0,
            EnergyShieldFlatBonus = 0,
            EnergyShieldIncreasedPercent = 0,
            FireResistancePercent = 0,
            IceResistancePercent = 0,
            LightningResistancePercent = 0,
            ErosionResistancePercent = 0,
            ResistanceCapBonusPercent = 0,
        };

        // 守己 至臻 50 级：基础护甲值（lv50 最好档）+ 基础闪避值（作为第二词缀不合法，这里用两槽位拆分演示）
        state.Memories.Discipline.SetRarity(MemoryRarity.Pinnacle);
        state.Memories.Discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "护甲值"));
        state.Memories.Discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "护甲值"), 0);   // +30%
        state.Memories.Discipline.SetInherent(1, Affix(Discipline, MemoryAffixSlot.Inherent, "闪避值"), 0);   // +30%

        MemorySummary summary = MemoryCalculator.Summarize(state.Memories);
        double baseArmor = Affix(Discipline, MemoryAffixSlot.Base, "护甲值").ValueForRarity(MemoryRarity.Pinnacle);

        SurvivalResult survival = SurvivalCalculator.Calculate(state);

        Assert.Equal(baseArmor, summary.ArmorFlat, 6);
        Assert.Equal(30, summary.ArmorIncreasedPercent, 6);
        Assert.Equal(30, summary.EvasionIncreasedPercent, 6);
        Assert.Equal((1000 + baseArmor) * 1.30, survival.Armor, 6);
        // 闪避值 = (2 × 89 + 500) × 1.30 = 882.7... → 计算结果遵循同一公式
        Assert.Equal((2 * 89 + 500) * 1.30, survival.EvasionRating, 6);
    }

    [Fact]
    public void DamageCalculator_DotIgnoresSpeedAndCrit_ButTakesDotDamage()
    {
        var state = new BuildState
        {
            DamageKind = DamageKind.DamageOverTime,
            SkillAttributes = GameAttribute.None,
            SkillBaseDamage = 100,
            BaseSpeed = 1.0,
            SpeedIncreasedPercent = 0,
            IncreasedDamagePercent = 0,
            MoreDamagePercent = 0,
            CritValueIncreasedPercent = 0,
            CritDamagePercent = 150,
        };

        // 本源：稀有最高 T2 → 随机持续伤害请求 T0 被钳制为 T2（+42%）生效；随机攻击暴击值 / 暴击伤害不参与持续点伤
        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "持续伤害"), 0);
        state.Memories.Origin.SetRandom(1, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 0);
        state.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);

        DamageResult damage = DamageCalculator.Calculate(state);

        Assert.Equal(1.42, damage.IncreasedMultiplier, 6);
        Assert.Equal(142, damage.ExpectedDps, 6);
        Assert.Equal(0, damage.Speed, 6);
        Assert.Equal(1.0, damage.CritDamageMultiplier, 6);
        Assert.Equal(1.0, damage.CritExpectedMultiplier, 6);
    }

    [Fact]
    public void TraitLevel_IsPerCorrespondingMemory()
    {
        var loadout = new MemoryLoadout();

        // 本源的追忆（对应特性 1）：稀有 30 级（+1）+ 固有「+2 英雄特性等级」= +3 → 特性 1 等级 = 1 + 3 = 4
        loadout.Origin.SetRarity(MemoryRarity.Rare);
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);

        // 守己的追忆（对应特性 2）：默认稀有 30 级（+1）、无词条 → +1 → 特性 2 等级 = 2
        // 奋进的追忆（对应特性 3）：至臻 50 级（+2）、无词条 → +2 → 特性 3 等级 = 3
        loadout.Progress.SetRarity(MemoryRarity.Pinnacle);

        MemorySummary summary = MemoryCalculator.Summarize(loadout);
        Assert.Equal(3, summary.TraitLevelBonusFor(MemoryKind.Origin));
        Assert.Equal(1, summary.TraitLevelBonusFor(MemoryKind.Discipline));
        Assert.Equal(2, summary.TraitLevelBonusFor(MemoryKind.Progress));
        Assert.Equal(4, summary.TraitLevelFor(MemoryKind.Origin));
        Assert.Equal(2, summary.TraitLevelFor(MemoryKind.Discipline));
        Assert.Equal(3, summary.TraitLevelFor(MemoryKind.Progress));
        Assert.Equal(6, summary.TraitLevelBonus); // 三个追忆累加仅作汇总参考

        // 单个追忆自身也暴露同一套加成（词条固定值只作用于该追忆对应的特性）
        Assert.Equal(3, loadout.Origin.TraitLevelBonus);
        Assert.Equal(2, loadout.Origin.TraitLevelFlat);
        Assert.Equal(1, loadout.Discipline.TraitLevelBonus);
        Assert.Equal(2, loadout.Progress.TraitLevelBonus);
        Assert.Equal(4, loadout.TraitLevelFor(MemoryKind.Origin));

        // 词条移动后，加成跟随追忆：把守己的追忆也放一条「+2 英雄特性等级」→ 守己 +3 → 特性 2 等级 = 4
        loadout.Discipline.SetInherent(1, Affix(Discipline, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(3, loadout.TraitLevelBonusFor(MemoryKind.Discipline));
        Assert.Equal(4, loadout.TraitLevelFor(MemoryKind.Discipline));
        Assert.Equal(4, loadout.TraitLevelFor(MemoryKind.Origin)); // 不受影响（仍为 基础 1 + 30 级 +1 + 词条 +2）
    }

    [Fact]
    public void TraitLevel_TwoSourcesStack_OnSameMemory()
    {
        var state = new MemoryState(MemoryKind.Discipline);

        // 默认稀有 30 级 → +1
        Assert.Equal(30, state.Level);
        Assert.Equal(1, state.TraitLevelBonus);

        // 卓越 40 级：仍只触发 30 级那一档 → +1
        state.SetRarity(MemoryRarity.Excellent);
        Assert.Equal(40, state.Level);
        Assert.Equal(1, state.TraitLevelBonus);

        // 至臻 50 级：50 级再 +1 → +2
        state.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal(50, state.Level);
        Assert.Equal(2, state.TraitLevelBonus);

        // 降回稀有 30 级：回到 +1
        state.SetRarity(MemoryRarity.Rare);
        Assert.Equal(1, state.TraitLevelBonus);

        // 词条 +2 叠加在等级加成之上 → 3
        state.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(2, state.TraitLevelFlat);
        Assert.Equal(3, state.TraitLevelBonus);

        // 再升到至臻 50 级：等级 +2 与词条 +2 叠加 → 4
        state.SetRarity(MemoryRarity.Pinnacle);
        Assert.Equal(4, state.TraitLevelBonus);

        // 清空词条后回到等级加成
        state.SetInherent(0, null);
        Assert.Equal(0, state.TraitLevelFlat);
        Assert.Equal(2, state.TraitLevelBonus);
    }

    [Fact]
    public void BinarySearch_TraitLevelBonusIsVisibleOnBuildState()
    {
        var state = new BuildState();
        Assert.Equal(1, state.MemoryTraitLevelBonusFor(MemoryKind.Origin)); // 默认稀有 30 级 +1
        Assert.Equal(2, state.TraitLevelForMemory(MemoryKind.Origin));      // 基础 1 级 + 1

        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(3, state.MemoryTraitLevelBonusFor(MemoryKind.Origin));
        Assert.Equal(4, state.TraitLevelForMemory(MemoryKind.Origin));
        Assert.Equal(1, state.MemoryTraitLevelBonusFor(MemoryKind.Discipline)); // 只作用于对应追忆
        Assert.Equal(2, state.TraitLevelForMemory(MemoryKind.Progress));
    }

    // ---------- 2 固有之间 / 2 随机之间各自同类型互斥；固有与随机互不影响 ----------

    [Fact]
    public void InherentAndRandomAffixes_ExcludeSameTypeWithinCategory_ButAllowSameAcrossCategories()
    {
        var memory = new MemoryState(MemoryKind.Origin);
        MemoryAffixDefinition iceDamage = Affix(Origin, MemoryAffixSlot.Random, "冰冷伤害");
        MemoryAffixDefinition fireDamage = Affix(Origin, MemoryAffixSlot.Random, "火焰伤害");
        MemoryAffixDefinition inherentSkillArea = Affix(Origin, MemoryAffixSlot.Inherent, "技能范围");
        MemoryAffixDefinition randomSkillArea = Affix(Origin, MemoryAffixSlot.Random, "技能范围");

        // 随机 1 出现「冰冷伤害」后，随机 2 不能再选同类型（同名词缀）
        memory.SetRandom(0, iceDamage);
        Assert.Equal("随机 1", memory.FindAffixOccupiedSlotLabel(iceDamage, MemoryAffixSlot.Random, 1));
        Assert.True(memory.IsAffixSelectedElsewhere(iceDamage, MemoryAffixSlot.Random, 1));
        Assert.Throws<InvalidOperationException>(() => memory.SetRandom(1, iceDamage));
        Assert.Null(memory.RandomAffixes[1]);

        // 不同类型可正常选入
        memory.SetRandom(1, fireDamage);
        Assert.Equal(fireDamage, memory.RandomAffixes[1]?.Definition);

        // 固有 1 选「技能范围」后，固有 2 不可再选同类型；但随机槽可以选择与固有相同的「技能范围」
        memory.SetInherent(0, inherentSkillArea);
        Assert.Equal("固有 1", memory.FindAffixOccupiedSlotLabel(inherentSkillArea, MemoryAffixSlot.Inherent, 1));
        Assert.Throws<InvalidOperationException>(() => memory.SetInherent(1, inherentSkillArea));
        Assert.Null(memory.FindAffixOccupiedSlotLabel(randomSkillArea, MemoryAffixSlot.Random, 0));
        Assert.False(memory.IsAffixSelectedElsewhere(randomSkillArea, MemoryAffixSlot.Random, 0));
        memory.SetRandom(0, randomSkillArea);
        Assert.Equal(randomSkillArea, memory.RandomAffixes[0]?.Definition);
        Assert.Equal(inherentSkillArea, memory.InherentAffixes[0]?.Definition);

        // 反向：清空固有 0 后，随机 0 仍有「技能范围」，固有槽仍可选同类型的「技能范围」
        memory.SetInherent(0, null);
        Assert.Null(memory.FindAffixOccupiedSlotLabel(inherentSkillArea, MemoryAffixSlot.Inherent, 0));
        Assert.False(memory.IsAffixSelectedElsewhere(inherentSkillArea, MemoryAffixSlot.Inherent, 0));
        memory.SetInherent(0, inherentSkillArea);
        Assert.Equal(inherentSkillArea, memory.InherentAffixes[0]?.Definition);
        Assert.Equal(randomSkillArea, memory.RandomAffixes[0]?.Definition);

        // 同类内部仍互斥：随机 1 不可再选「技能范围」，固有 1 不可再选「技能范围」
        Assert.Equal("随机 1", memory.FindAffixOccupiedSlotLabel(randomSkillArea, MemoryAffixSlot.Random, 1));
        Assert.Equal("固有 1", memory.FindAffixOccupiedSlotLabel(inherentSkillArea, MemoryAffixSlot.Inherent, 1));

        // 同槽位重选 / 换档不受自身占用限制
        memory.SetInherent(0, inherentSkillArea, 1);
        Assert.Equal(1, memory.InherentAffixes[0]?.TierIndex);

        // 清空占用槽后同类型可重新选入
        memory.SetRandom(0, null);
        Assert.Null(memory.FindAffixOccupiedSlotLabel(randomSkillArea, MemoryAffixSlot.Random, 0));
        memory.SetRandom(0, randomSkillArea);
        Assert.Equal(randomSkillArea, memory.RandomAffixes[0]?.Definition);

        // 基础词条不参与互斥（基础属性池与随机 / 固有池存在同名属性）
        memory.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "召唤物伤害"));
        Assert.Null(memory.FindAffixOccupiedSlotLabel(Affix(Origin, MemoryAffixSlot.Base, "召唤物伤害"), MemoryAffixSlot.Base, 0));
        memory.SetInherent(1, Affix(Origin, MemoryAffixSlot.Inherent, "伤害"));
        Assert.Equal("伤害", memory.InherentAffixes[1]?.Definition.Name);
        memory.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "召唤物伤害"));
        Assert.Equal("召唤物伤害", memory.RandomAffixes[0]?.Definition.Name);
    }

    [Fact]
    public void BuildDataTransfer_Import_DropsDuplicateMemoryAffixTypes()
    {
        var source = new BuildState();
        source.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "冰冷伤害"));
        source.Memories.Origin.SetRandom(1, Affix(Origin, MemoryAffixSlot.Random, "火焰伤害"));

        string json = BuildDataTransfer.Serialize(source)
            .Replace("memory.origin.random.fire-damage", "memory.origin.random.ice-damage", StringComparison.Ordinal);
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        Assert.Equal("冰冷伤害", target.Memories.Origin.RandomAffixes[0]?.Definition.Name);
        Assert.Null(target.Memories.Origin.RandomAffixes[1]);
    }

    [Fact]
    public void BuildDataTransfer_Import_KeepsInherentAndRandomOfSameType()
    {
        // 固有与随机互不影响：导出再导入后，固有 1「技能范围」与随机 1「技能范围」都应保留
        var source = new BuildState();
        source.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "技能范围"));
        source.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "技能范围"));

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        Assert.Equal("技能范围", target.Memories.Origin.InherentAffixes[0]?.Definition.Name);
        Assert.Equal("技能范围", target.Memories.Origin.RandomAffixes[0]?.Definition.Name);
        Assert.Equal(MemoryAffixSlot.Inherent, target.Memories.Origin.InherentAffixes[0]?.Definition.Slot);
        Assert.Equal(MemoryAffixSlot.Random, target.Memories.Origin.RandomAffixes[0]?.Definition.Slot);
    }
}
