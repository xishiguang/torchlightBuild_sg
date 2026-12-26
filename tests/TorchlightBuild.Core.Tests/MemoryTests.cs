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
            Assert.Equal(40, affix.TierCount);
            Assert.Equal("1", affix.TierAt(0).Label);   // 档 1 最好
            Assert.Equal("40", affix.TierAt(39).Label); // 档 40 最差
            Assert.True(affix.TierAt(0).ValueAt(1) > affix.TierAt(39).ValueAt(1), affix.Id);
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
    [InlineData(MemoryRarity.Common, "普通", "白", 10)]
    [InlineData(MemoryRarity.Magic, "魔法", "蓝", 20)]
    [InlineData(MemoryRarity.Rare, "稀有", "紫", 30)]
    [InlineData(MemoryRarity.Excellent, "卓越", "金", 40)]
    [InlineData(MemoryRarity.Pinnacle, "至臻", "红", 50)]
    public void Rarity_HasExpectedNameColorAndMaxLevel(MemoryRarity rarity, string name, string color, int maxLevel)
    {
        Assert.Equal(name, rarity.DisplayName());
        Assert.Equal(color, rarity.ColorName());
        Assert.Equal(maxLevel, rarity.MaxLevel());
    }

    [Fact]
    public void Level_IsClampedByRarity_AndRarityChangeClampsLevel()
    {
        var state = new MemoryState(MemoryKind.Origin);
        Assert.Equal(MemoryRarity.Common, state.Rarity);
        Assert.Equal(1, state.Level);
        Assert.Equal(10, state.MaxLevel);

        state.SetRarity(MemoryRarity.Rare);
        state.SetLevel(30);
        Assert.Equal(30, state.Level);
        state.SetLevel(99);
        Assert.Equal(30, state.Level); // 稀有上限 30
        state.SetLevel(0);
        Assert.Equal(1, state.Level);

        state.SetRarity(MemoryRarity.Pinnacle);
        state.SetLevel(50);
        Assert.Equal(50, state.Level);
        state.SetRarity(MemoryRarity.Common);
        Assert.Equal(MemoryRarity.Common, state.Rarity);
        Assert.Equal(10, state.Level); // 稀有度降级后等级被压到 10
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(29, 0)]
    [InlineData(30, 1)]
    [InlineData(49, 1)]
    [InlineData(50, 2)]
    public void TraitLevelBonus_FromMemoryLevel(int level, int expected)
    {
        Assert.Equal(expected, MemoryRules.TraitLevelBonusFromLevel(level));

        var state = new MemoryState(MemoryKind.Origin);
        state.SetRarity(MemoryRarity.Pinnacle);
        state.SetLevel(level);
        Assert.Equal(expected, state.TraitLevelBonusFromLevel);
    }

    // ---------- 基础词条随等级变化 ----------

    [Fact]
    public void BaseAffix_ValueScalesWithMemoryLevel()
    {
        MemoryAffixDefinition strength = Affix(Origin, MemoryAffixSlot.Base, "力量");
        Assert.Equal(10, strength.ValueForLevel(1));
        Assert.Equal(58, strength.ValueForLevel(30));
        Assert.Equal(90, strength.ValueForLevel(50));
        Assert.Equal("17", strength.TierAt(strength.TierIndexForLevel(30)).Label);

        Assert.Equal(330, Affix(Discipline, MemoryAffixSlot.Base, "最大生命").ValueForLevel(50));
        Assert.Equal(37, Affix(Discipline, MemoryAffixSlot.Base, "最大生命").ValueForLevel(1));
        Assert.Equal(213, Affix(Discipline, MemoryAffixSlot.Base, "最大生命").ValueForLevel(30));
        Assert.Equal(23.2, Affix(Progress, MemoryAffixSlot.Base, "攻击速度").ValueForLevel(30), 6);
        Assert.Equal(30, Affix(Progress, MemoryAffixSlot.Base, "移动速度").ValueForLevel(50), 6);
        Assert.Equal(24.7, Affix(Progress, MemoryAffixSlot.Base, "移动速度").ValueForLevel(40), 6);

        // 基础词条必须按等级取值，不能直接调用“档位固定值”接口
        Assert.Throws<InvalidOperationException>(() => Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害").ValueForLevel(30));
    }

    [Fact]
    public void BaseAffix_TierFollowsLevel_WhenLevelChanges()
    {
        var state = new MemoryState(MemoryKind.Origin);
        state.SetRarity(MemoryRarity.Pinnacle);
        state.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));

        state.SetLevel(1);
        Assert.Equal(10, state.BaseAffixValue);
        Assert.Equal("40", state.BaseAffixTierLabel);

        state.SetLevel(30);
        Assert.Equal(58, state.BaseAffixValue);
        Assert.Equal("17", state.BaseAffixTierLabel);

        state.SetLevel(50);
        Assert.Equal(90, state.BaseAffixValue);
        Assert.Equal("1", state.BaseAffixTierLabel);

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
    public void Summarize_EmptyLoadout_IsEmpty()
    {
        MemorySummary summary = MemoryCalculator.Summarize(new MemoryLoadout());
        Assert.Equal(0, summary.EquippedMemories);
        Assert.Equal(0, summary.TraitLevelBonus);
        Assert.False(summary.HasAnyEffect);
        Assert.Equal(0, summary.Strength);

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
            memory.SetRarity(MemoryRarity.Rare);
            memory.SetLevel(10); // 10 级，不触发 30 级特性加成
            memory.SetInherent(0, moveSpeed, tierIndex: 0);
        }

        MemorySummary summary = MemoryCalculator.Summarize(loadout);
        Assert.Equal(66, summary.MovementSpeedIncreasedPercent, 6);
        Assert.Equal(3, summary.EquippedMemories);
        Assert.Equal(0, summary.TraitLevelBonus);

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

        // 本源的追忆：稀有 30 级 + 基础力量（58）+ 固有暴击伤害 T1（42）+ 固有英雄特性等级（+2）+ 随机攻击暴击值 T2（60）
        MemoryState origin = loadout.Origin;
        origin.SetRarity(MemoryRarity.Rare);
        origin.SetLevel(30);
        origin.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));
        origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);
        origin.SetInherent(1, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 2);

        // 守己的追忆：卓越 40 级 + 基础最大生命（271）+ 固有最大生命 T1（+14%）
        MemoryState discipline = loadout.Discipline;
        discipline.SetRarity(MemoryRarity.Excellent);
        discipline.SetLevel(40);
        discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "最大生命"));
        discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "最大生命"), 0);

        // 奋进的追忆：至臻 50 级 + 基础攻击速度（36%）+ 随机攻击与施法速度 T0（+18%）
        MemoryState progress = loadout.Progress;
        progress.SetRarity(MemoryRarity.Pinnacle);
        progress.SetLevel(50);
        progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));
        progress.SetRandom(1, Affix(Progress, MemoryAffixSlot.Random, "攻击与施法速度"), 0);

        MemorySummary summary = MemoryCalculator.Summarize(loadout);

        Assert.Equal(58, summary.Strength, 6);
        Assert.Equal(271, summary.LifeFlat, 6);
        Assert.Equal(14, summary.LifeIncreasedPercent, 6);
        Assert.Equal(54, summary.AttackSpeedIncreasedPercent, 6); // 基础攻击速度 36% + 随机「攻击与施法速度」18%
        Assert.Equal(18, summary.CastSpeedIncreasedPercent, 6);
        Assert.Equal(42, summary.CritDamageFlatPercent, 6);
        Assert.Equal(60, summary.AttackCritValueIncreasedPercent, 6);
        Assert.Equal(3, summary.EquippedMemories);
        Assert.Equal(4, summary.TraitLevelFromMemoryLevel); // 30 级 +1、40 级 +1、50 级 +2
        Assert.Equal(2, summary.TraitLevelFlat, 6);         // 固有「+2 英雄特性等级」
        Assert.Equal(6, summary.TraitLevelBonus);
    }

    [Fact]
    public void Summarize_TraitLevelBonus_FromLevelsAndAffixes()
    {
        var loadout = new MemoryLoadout();
        Assert.Equal(0, MemoryCalculator.Summarize(loadout).TraitLevelBonus);

        loadout.Origin.SetRarity(MemoryRarity.Rare);
        loadout.Origin.SetLevel(30);
        Assert.Equal(1, MemoryCalculator.Summarize(loadout).TraitLevelBonus); // 30 级 +1

        loadout.Origin.SetRarity(MemoryRarity.Pinnacle);
        loadout.Origin.SetLevel(50);
        Assert.Equal(2, MemoryCalculator.Summarize(loadout).TraitLevelBonus); // 50 级 +2

        loadout.Origin.SetLevel(29);
        Assert.Equal(0, MemoryCalculator.Summarize(loadout).TraitLevelBonus); // 29 级无加成

        loadout.Progress.SetRarity(MemoryRarity.Rare);
        loadout.Progress.SetLevel(30);
        Assert.Equal(1, MemoryCalculator.Summarize(loadout).TraitLevelBonus);

        // 词条「+2 英雄特性等级」叠加在等级加成之上
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(3, MemoryCalculator.Summarize(loadout).TraitLevelBonus);
    }

    [Fact]
    public void PureTextAffix_DoesNotChangeSummary()
    {
        var loadout = new MemoryLoadout();
        loadout.Origin.SetRarity(MemoryRarity.Rare);
        loadout.Origin.SetLevel(10);
        MemorySummary before = MemoryCalculator.Summarize(loadout);

        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "免疫减速"), 0);
        MemorySummary after = MemoryCalculator.Summarize(loadout);
        Assert.Equal(0, after.NumericAffixCount);
        Assert.Equal(before.MovementSpeedIncreasedPercent, after.MovementSpeedIncreasedPercent);
        Assert.Equal(before.Strength, after.Strength);
        Assert.Equal(1, after.EquippedMemories);
    }

    [Fact]
    public void Defaults_ApplyRareThirtyWithFirstBaseAffixOnly()
    {
        var loadout = new MemoryLoadout();
        MemoryDefaults.Apply(loadout, Db);

        foreach (MemoryState memory in loadout.All)
        {
            Assert.Equal(MemoryRarity.Rare, memory.Rarity);
            Assert.Equal(30, memory.Level);
            Assert.NotNull(memory.BaseAffix);
            Assert.Null(memory.InherentAffixes[0]);
            Assert.Null(memory.InherentAffixes[1]);
            Assert.Null(memory.RandomAffixes[0]);
            Assert.Null(memory.RandomAffixes[1]);
        }

        MemorySummary summary = MemoryCalculator.Summarize(loadout);
        Assert.Equal(58, summary.Strength, 6);              // 本源·力量 30 级
        Assert.Equal(213, summary.LifeFlat, 6);             // 守己·最大生命 30 级
        Assert.Equal(23.2, summary.AttackSpeedIncreasedPercent, 6); // 奋进·攻击速度 30 级
        Assert.Equal(3, summary.TraitLevelFromMemoryLevel); // 三个 30 级追忆各 +1
        Assert.Equal(3, summary.TraitLevelBonus);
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

        // 追忆：本源 稀有 30 级（基础力量 +58）+ 固有暴击伤害 T1（+42%）+ 随机攻击暴击值 T2（+60%）
        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetLevel(30);
        state.Memories.Origin.SetBaseAffix(Affix(Origin, MemoryAffixSlot.Base, "力量"));
        state.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);
        state.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 2);

        // 奋进 至臻 50 级：基础攻击速度 36% + 随机攻击与施法速度 T0 18% + 固有移动速度 T1 22%
        state.Memories.Progress.SetRarity(MemoryRarity.Pinnacle);
        state.Memories.Progress.SetLevel(50);
        state.Memories.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));
        state.Memories.Progress.SetRandom(0, Affix(Progress, MemoryAffixSlot.Random, "攻击与施法速度"), 0);
        state.Memories.Progress.SetInherent(0, Affix(Progress, MemoryAffixSlot.Inherent, "移动速度"), 0);

        BuildResult result = BuildCalculator.Calculate(state);

        // 属性点 = 300 + 58 = 358 → 属性乘区 = 1 + 0.005 × 358 = 2.79
        Assert.Equal(358, result.Damage.AttributePoints, 6);
        Assert.Equal(2.79, result.Damage.AttributeMultiplier, 6);

        // 暴击值 = 500 × (1 + 60%) = 800 → 暴击率 8%；暴击伤害 = 150 + 42 = 192% → 1.92
        Assert.Equal(800, result.Damage.FinalCritValue, 6);
        Assert.Equal(0.08, result.Damage.CritChance, 6);
        Assert.Equal(1.92, result.Damage.CritDamageMultiplier, 6);
        Assert.Equal(1.0 + 0.08 * 0.92, result.Damage.CritExpectedMultiplier, 6);

        // 攻速 = 1.0 × (1 + 36% + 18%) = 1.54 → 间隔 1 / 1.54
        Assert.Equal(1.54, result.Damage.Speed, 6);
        Assert.Equal(1.0 / 1.54, result.Damage.IntervalSeconds, 6);

        // 移动速度 = 6.5 × (1 + 22%) = 7.93
        Assert.Equal(7.93, result.Character.MovementSpeed, 6);

        // 追忆汇总随结果返回
        Assert.Equal(3, result.Memories.TraitLevelFromMemoryLevel); // 本源 30 级 +1，奋进 50 级 +2
        Assert.Equal(3, result.Memories.TraitLevelBonus);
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

        // 奋进：基础攻击速度 36%（法术不吃）+ 随机攻击与施法速度 T0（+18% 同时作用于施法速度）
        state.Memories.Progress.SetRarity(MemoryRarity.Pinnacle);
        state.Memories.Progress.SetLevel(50);
        state.Memories.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "攻击速度"));
        state.Memories.Progress.SetRandom(0, Affix(Progress, MemoryAffixSlot.Random, "攻击与施法速度"), 0);

        // 本源：随机法术暴击值 T1（+80%）生效、随机攻击暴击值 T0（+104%）对法术不生效
        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetLevel(10);
        state.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "法术暴击值"), 1);
        state.Memories.Origin.SetRandom(1, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 0);

        DamageResult damage = DamageCalculator.Calculate(state);

        Assert.Equal(1.18, damage.Speed, 6);            // 仅 +18% 施法速度
        Assert.Equal(900, damage.FinalCritValue, 6);    // 500 × (1 + 80%)
        Assert.Equal(0.09, damage.CritChance, 6);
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

        // 守己 卓越 40 级：基础最大生命 +271、基础护甲值、固有最大生命 T1（+14%）、固有护甲值 T1（+30%）
        state.Memories.Discipline.SetRarity(MemoryRarity.Excellent);
        state.Memories.Discipline.SetLevel(40);
        state.Memories.Discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "最大生命"));
        state.Memories.Discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "最大生命"), 0);
        state.Memories.Discipline.SetInherent(1, Affix(Discipline, MemoryAffixSlot.Inherent, "护甲值"), 0);

        // 奋进 卓越 40 级：基础移动速度（40 级 → 第 9 档 24.7%）
        state.Memories.Progress.SetRarity(MemoryRarity.Excellent);
        state.Memories.Progress.SetLevel(40);
        state.Memories.Progress.SetBaseAffix(Affix(Progress, MemoryAffixSlot.Base, "移动速度"));

        SurvivalResult survival = SurvivalCalculator.Calculate(state);

        // 最大生命 = (1207 + 271) × 1.14 = 1684.92
        Assert.Equal(1684.92, survival.MaxLife, 6);
        Assert.Equal(1684.92, survival.EffectivePool, 6);

        // 基础移动速度 40 级 = 24.7% → 6.5 × 1.247 = 8.1055
        Assert.Equal(8.1055, BuildCalculator.MovementSpeed(state), 6);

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
        state.Memories.Discipline.SetLevel(50);
        state.Memories.Discipline.SetBaseAffix(Affix(Discipline, MemoryAffixSlot.Base, "护甲值"));
        state.Memories.Discipline.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "护甲值"), 0);   // +30%
        state.Memories.Discipline.SetInherent(1, Affix(Discipline, MemoryAffixSlot.Inherent, "闪避值"), 0);   // +30%

        MemorySummary summary = MemoryCalculator.Summarize(state.Memories);
        double baseArmor = Affix(Discipline, MemoryAffixSlot.Base, "护甲值").ValueForLevel(50);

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

        // 本源：随机持续伤害 T0（+68%）生效；随机攻击暴击值 / 暴击伤害不参与持续点伤
        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetLevel(10);
        state.Memories.Origin.SetRandom(0, Affix(Origin, MemoryAffixSlot.Random, "持续伤害"), 0);
        state.Memories.Origin.SetRandom(1, Affix(Origin, MemoryAffixSlot.Random, "攻击暴击值"), 0);
        state.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "暴击伤害"), 0);

        DamageResult damage = DamageCalculator.Calculate(state);

        Assert.Equal(1.68, damage.IncreasedMultiplier, 6);
        Assert.Equal(168, damage.ExpectedDps, 6);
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
        loadout.Origin.SetLevel(30);
        loadout.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);

        // 守己的追忆（对应特性 2）：未强化、无词条 → +0 → 特性 2 等级 = 1
        // 奋进的追忆（对应特性 3）：至臻 50 级（+2）、无词条 → +2 → 特性 3 等级 = 3
        loadout.Progress.SetRarity(MemoryRarity.Pinnacle);
        loadout.Progress.SetLevel(50);

        MemorySummary summary = MemoryCalculator.Summarize(loadout);
        Assert.Equal(3, summary.TraitLevelBonusFor(MemoryKind.Origin));
        Assert.Equal(0, summary.TraitLevelBonusFor(MemoryKind.Discipline));
        Assert.Equal(2, summary.TraitLevelBonusFor(MemoryKind.Progress));
        Assert.Equal(4, summary.TraitLevelFor(MemoryKind.Origin));
        Assert.Equal(1, summary.TraitLevelFor(MemoryKind.Discipline));
        Assert.Equal(3, summary.TraitLevelFor(MemoryKind.Progress));
        Assert.Equal(5, summary.TraitLevelBonus); // 三个追忆累加仅作汇总参考

        // 单个追忆自身也暴露同一套加成（词条固定值只作用于该追忆对应的特性）
        Assert.Equal(3, loadout.Origin.TraitLevelBonus);
        Assert.Equal(2, loadout.Origin.TraitLevelFlat);
        Assert.Equal(0, loadout.Discipline.TraitLevelBonus);
        Assert.Equal(2, loadout.Progress.TraitLevelBonus);
        Assert.Equal(4, loadout.TraitLevelFor(MemoryKind.Origin));

        // 词条移动后，加成跟随追忆：把守己的追忆也放一条「+2 英雄特性等级」
        loadout.Discipline.SetInherent(1, Affix(Discipline, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(2, loadout.TraitLevelBonusFor(MemoryKind.Discipline));
        Assert.Equal(3, loadout.TraitLevelFor(MemoryKind.Discipline));
        Assert.Equal(4, loadout.TraitLevelFor(MemoryKind.Origin)); // 不受影响（仍为 基础 1 + 30 级 +1 + 词条 +2）
    }

    [Fact]
    public void TraitLevel_TwoSourcesStack_OnSameMemory()
    {
        var state = new MemoryState(MemoryKind.Discipline);
        state.SetRarity(MemoryRarity.Pinnacle);

        state.SetLevel(29);
        Assert.Equal(0, state.TraitLevelBonus);

        state.SetLevel(30); // 30 级 +1
        Assert.Equal(1, state.TraitLevelBonus);

        state.SetLevel(49);
        Assert.Equal(1, state.TraitLevelBonus);

        state.SetLevel(50); // 50 级再 +1 → 2
        Assert.Equal(2, state.TraitLevelBonus);

        // 词条 +2 叠加在等级加成之上 → 4
        state.SetInherent(0, Affix(Discipline, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(2, state.TraitLevelFlat);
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
        Assert.Equal(0, state.MemoryTraitLevelBonusFor(MemoryKind.Origin)); // 默认空装配
        Assert.Equal(1, state.TraitLevelForMemory(MemoryKind.Origin));      // 基础 1 级

        state.Memories.Origin.SetRarity(MemoryRarity.Rare);
        state.Memories.Origin.SetLevel(30);
        state.Memories.Origin.SetInherent(0, Affix(Origin, MemoryAffixSlot.Inherent, "英雄特性等级"), 0);
        Assert.Equal(3, state.MemoryTraitLevelBonusFor(MemoryKind.Origin));
        Assert.Equal(4, state.TraitLevelForMemory(MemoryKind.Origin));
        Assert.Equal(0, state.MemoryTraitLevelBonusFor(MemoryKind.Discipline)); // 只作用于对应追忆
        Assert.Equal(1, state.TraitLevelForMemory(MemoryKind.Progress));
    }
}
