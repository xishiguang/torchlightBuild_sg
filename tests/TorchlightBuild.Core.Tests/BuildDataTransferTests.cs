using Xunit;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Tests;

public class BuildDataTransferTests
{
    private static BuildState BuildRichState()
    {
        var state = new BuildState();

        // 角色：非默认英雄、等级、特性、追忆
        Hero hero = HeroDatabase.Default.Heroes.First(h => h.Id != BuildState.DefaultHeroId);
        state.SelectedHeroId = hero.Id;
        state.Level = 88;

        MemoryDefinition originDef = MemoryDatabase.Default.Find(MemoryKind.Origin)!;
        MemoryState origin = state.Memories.Origin;
        origin.SetRarity(MemoryRarity.Excellent);
        origin.SetBaseAffix(originDef.BaseAffixes[0]);
        origin.SetInherent(0, originDef.InherentAffixes[0], tierIndex: 1, ratio: 0.42);
        origin.SetInherent(1, originDef.InherentAffixes[1], tierIndex: 0, ratio: 0.77);
        origin.SetRandom(0, originDef.RandomAffixes[0], tierIndex: 1, ratio: 0.31);
        // 槽 2（Discipline）保持无词条，验证导入会清掉目标原有追忆

        var selection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        if (!hero.IsTree)
        {
            foreach (HeroTraitGroup group in hero.ChoiceGroups)
            {
                if (group.Traits.Count > 1)
                {
                    selection.Select(group.Traits[^1].Id);
                    break;
                }
            }
        }

        state.HeroTraits = selection;
        if (HeroDefaultSkills.ResolveSkillId(hero) is { } firstDefault)
        {
            state.Skills.SetFirstActiveDefaultSkill(firstDefault, applyNow: true);
        }

        // 装备：一把单手武器（双持到武器1/2）+ 头盔 + 一件混合档位传奇
        string clawTypeId = EquipmentDatabase.Default.Equipments
            .First(e => e.Category == EquipmentCategory.OneHand).Id;
        string baseId = EquipmentBaseDatabase.Default.ByTypeId(clawTypeId).First().Id;
        EquipmentInstance claw = state.Equipment.Add(clawTypeId, 100, baseId);
        EquipmentAffixSet clawSet = claw.AffixSet!;
        var prefixDef = clawSet.Prefixes.First(p => !p.IsPinnacle);
        var suffixDef = clawSet.Suffixes.First(s => !s.IsPinnacle);
        Assert.True(claw.SetPrefix(0, prefixDef, clawSet.Prefixes[1].Tiers.First(t => t.Level <= 100).Tier, new[] { 5.5 }));
        Assert.True(claw.SetSuffix(1, suffixDef, null, null));
        Assert.True(state.Equipment.Equip(claw.InstanceId, EquipmentLoadout.Weapon1Slot));
        Assert.True(state.Equipment.Equip(claw.InstanceId, EquipmentLoadout.Weapon2Slot));

        string helmetTypeId = EquipmentDatabase.Default.Equipments
            .First(e => e.Category == EquipmentCategory.Head).Id;
        EquipmentInstance helmet = state.Equipment.AddBase(EquipmentBaseDatabase.Default.ByTypeId(helmetTypeId).First().Id, 96);
        Assert.True(state.Equipment.Equip(helmet.InstanceId, EquipmentLoadout.HelmetSlot));

        LegendaryEquipmentDefinition legDef = LegendaryEquipmentDatabase.Default.Items
            .First(l => l.Entries.Count(e => e.Affix is not null) >= 2);
        EquipmentInstance legendary = state.Equipment.AddLegendary(legDef);
        legendary.SetLegendaryEntryTier(0, "0");

        // 技能
        state.Skills.SetSkill(false, 1, SkillDatabase.Default.ActiveSkills[3].Id);
        state.Skills.SetSkillLevel(false, 1, 15);
        Skill support = SkillDatabase.Default.SupportSkills[0];
        state.Skills.SetSupport(false, 1, 0, support.Id);
        state.Skills.SetSupportLevel(false, 1, 0, 27);
        state.Skills.SetSkill(true, 0, SkillDatabase.Default.PassiveSkills[0].Id);
        state.Skills.SetSkillLevel(true, 0, 33);

        // 天赋：1 号神板（含实际加点）+ 2 号进阶板（仅选板未加点）
        TalentDatabase talentDb = TalentDatabase.Default;
        TalentBoard godBoard = talentDb.Gods[0];
        state.Talents.SetBoard(1, godBoard);
        foreach (TalentTreeNode node in godBoard.Tree.Nodes)
        {
            state.Talents.TryAllocate(1, node.Id, 500);
            state.Talents.TryAllocate(1, node.Id, 500);
        }

        TalentBoard advBoard = talentDb.AdvancedBoards[0];
        state.Talents.SetBoard(2, advBoard);

        return state;
    }

    [Fact]
    public void RoundTrip_PreservesAllFourCategories_AndWipesOriginalData()
    {
        BuildState source = BuildRichState();
        string json = BuildDataTransfer.Serialize(source, "0.1.0");
        Assert.Contains(source.SelectedHeroId, json);
        Assert.Contains("Excellent", json);

        // 目标状态放入与源不同的“原有数据”，导入后应被清空替换
        var target = new BuildState { Level = 42, SelectedHeroId = BuildState.DefaultHeroId };
        EquipmentBaseDefinition beltBase = EquipmentBaseDatabase.Default.ByCategory(EquipmentCategory.Belt).First();
        EquipmentInstance staleItem = target.Equipment.AddBase(beltBase.Id, 80);
        target.Equipment.Equip(staleItem.InstanceId, EquipmentLoadout.BeltSlot);
        target.Skills.SetSkill(true, 3, SkillDatabase.Default.PassiveSkills[^1].Id);
        target.Talents.SetBoard(4, TalentDatabase.Default.AdvancedBoards[5]);
        MemoryDefinition discDef = MemoryDatabase.Default.Find(MemoryKind.Discipline)!;
        target.Memories.Discipline.SetInherent(0, discDef.InherentAffixes[0], 0, 0.2);
        target.HeroTraits?.Select(target.HeroTraits.Hero.ChoiceGroups.First(g => g.Traits.Count > 1).Traits[^1].Id);
        var targetTraitsBefore = target.HeroTraits;

        EquipmentLoadout eqRef = target.Equipment;
        SkillLoadout skillRef = target.Skills;
        TalentLoadout talentRef = target.Talents;

        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);

        // 原地修改同一 Loadout 实例
        Assert.Same(eqRef, target.Equipment);
        Assert.Same(skillRef, target.Skills);
        Assert.Same(talentRef, target.Talents);
        Assert.NotSame(targetTraitsBefore, target.HeroTraits);

        // 角色
        Assert.Equal(source.SelectedHeroId, target.SelectedHeroId);
        Assert.Equal(source.Level, target.Level);
        Assert.Equal(source.HeroTraits!.SelectedTraitIds.OrderBy(x => x), target.HeroTraits!.SelectedTraitIds.OrderBy(x => x));
        Assert.Equal(MemoryRarity.Excellent, target.Memories.Origin.Rarity);
        Assert.Equal(source.Memories.Origin.BaseAffix?.Definition.Id, target.Memories.Origin.BaseAffix?.Definition.Id);
        Assert.Equal(2, target.Memories.Origin.InherentAffixes.Count(a => a is not null));
        Assert.Equal(1, target.Memories.Origin.RandomAffixes.Count(a => a is not null));
        Assert.Equal(0.42, target.Memories.Origin.InherentAffixes[0]!.Ratio, 6);
        Assert.Equal(source.Memories.Origin.InherentAffixes[0]!.TierIndex, target.Memories.Origin.InherentAffixes[0]!.TierIndex);
        Assert.False(target.Memories.Discipline.HasAnyAffix); // 原有追忆词条被清空

        // 装备
        Assert.Equal(source.Equipment.Library.Count, target.Equipment.Library.Count);
        Assert.DoesNotContain(target.Equipment.Library, i => i.Base.Id == beltBase.Id);
        Assert.NotNull(target.Equipment.GetEquipped(EquipmentLoadout.Weapon1Slot));
        Assert.Same(target.Equipment.GetEquipped(EquipmentLoadout.Weapon1Slot), target.Equipment.GetEquipped(EquipmentLoadout.Weapon2Slot)); // 双持保留
        Assert.Null(target.Equipment.GetEquipped(EquipmentLoadout.BeltSlot)); // 原有腰带已卸下
        Assert.Equal(source.Equipment.GetEquipped(EquipmentLoadout.HelmetSlot)!.Base.Id, target.Equipment.GetEquipped(EquipmentLoadout.HelmetSlot)?.Base.Id);
        EquipmentInstance sourceLeg = source.Equipment.Library.First(i => i.IsLegendary);
        EquipmentInstance targetLeg = Assert.Single(target.Equipment.Library, i => i.IsLegendary);
        Assert.Equal(sourceLeg.Legendary!.Id, targetLeg.Legendary!.Id);
        Assert.Equal("0", targetLeg.LegendaryEntryTierAt(0));
        EquipmentInstance sourceClaw = source.Equipment.Library.First(i => !i.IsLegendary && i.Definition.Category == EquipmentCategory.OneHand);
        EquipmentInstance targetClaw = target.Equipment.GetEquipped(EquipmentLoadout.Weapon1Slot)!;
        Assert.Equal(sourceClaw.Prefixes[0]!.Affix.Id, targetClaw.Prefixes[0]!.Affix.Id);
        Assert.Equal(sourceClaw.Prefixes[0]!.Tier.Tier, targetClaw.Prefixes[0]!.Tier.Tier);
        Assert.Equal(sourceClaw.Prefixes[0]!.RollValues, targetClaw.Prefixes[0]!.RollValues);
        Assert.Equal(sourceClaw.Suffixes[1]!.Affix.Id, targetClaw.Suffixes[1]!.Affix.Id);

        // 技能
        for (int pass = 0; pass < 2; pass++)
        {
            bool isPassive = pass == 1;
            int rows = isPassive ? 4 : 5;
            for (int r = 0; r < rows; r++)
            {
                Assert.Equal(source.Skills.GetSkill(isPassive, r), target.Skills.GetSkill(isPassive, r));
                Assert.Equal(source.Skills.GetSkillLevel(isPassive, r), target.Skills.GetSkillLevel(isPassive, r));
                for (int s = 0; s < 5; s++)
                {
                    Assert.Equal(source.Skills.GetSupport(isPassive, r, s), target.Skills.GetSupport(isPassive, r, s));
                    Assert.Equal(source.Skills.GetSupportLevel(isPassive, r, s), target.Skills.GetSupportLevel(isPassive, r, s));
                }
            }
        }

        // 天赋
        for (int slot = 1; slot <= 4; slot++)
        {
            TalentBoardAllocation? a = source.Talents.GetSlot(slot);
            TalentBoardAllocation? b = target.Talents.GetSlot(slot);
            Assert.Equal(a?.Board.Id, b?.Board.Id);
            if (a is not null && b is not null)
            {
                Assert.Equal(a.Spent, b.Spent);
                foreach (TalentTreeNode node in a.Board.Tree.Nodes)
                {
                    Assert.Equal(a.PointsOf(node.Id), b.PointsOf(node.Id));
                }

                foreach (TalentCoreNode core in a.Board.Tree.CoreNodes)
                {
                    Assert.Equal(a.IsCoreSelected(core.Id), b.IsCoreSelected(core.Id));
                }
            }
        }

        Assert.Equal(3, summary.LibraryEquipmentCount);
        Assert.Equal(3, summary.EquippedCount); // 武器1、武器2（同一把双持）+ 头盔
    }

    [Fact]
    public void RoundTrip_VoraxWithStitchedLegendary_PreservesStitchedAffixes()
    {
        VoraxDatabase vdb = VoraxDatabase.Default;
        var pair = vdb.Limbs
            .SelectMany(limb => LegendaryEquipmentDatabase.Default.Items
                .Where(leg => leg.Affixes.Count > 0 && vdb.IsLegendaryAllowed(limb, leg))
                .Select(leg => (limb, leg)))
            .First();

        var source = new BuildState();
        EquipmentInstance vorax = source.Equipment.AddVorax(pair.limb, 100);
        Assert.True(vorax.SetStitchedLegendary(pair.leg, LegendaryAffixTier.CorrodedTier));
        Assert.True(vorax.SetStitchedPrefix(0, pair.leg.Affixes[0], "0", null));
        Assert.True(vorax.SetStitchedSuffix(1, pair.leg.Affixes[^1], "1", null));

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState();
        target.Equipment.AddBase(EquipmentBaseDatabase.Default.ByCategory(EquipmentCategory.Belt).First().Id, 90);

        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);

        Assert.Equal(1, summary.LibraryEquipmentCount);
        EquipmentInstance imported = Assert.Single(target.Equipment.Library);
        Assert.True(imported.IsVorax);
        Assert.Equal(pair.limb.Id, imported.VoraxLimb!.Id);
        Assert.Equal(pair.leg.Id, imported.StitchedLegendary!.Id);
        Assert.Equal("0", imported.StitchedLegendaryTier);
        Assert.NotNull(imported.Prefixes[0]);
        Assert.True(imported.Prefixes[0]!.Affix.IsStitchedLegendary);
        Assert.Equal(vorax.Prefixes[0]!.Affix.Id, imported.Prefixes[0]!.Affix.Id);
        Assert.Equal("0", imported.Prefixes[0]!.Tier.Tier);
        Assert.NotNull(imported.Suffixes[1]);
        Assert.Equal(vorax.Suffixes[1]!.Affix.Id, imported.Suffixes[1]!.Affix.Id);
        Assert.Equal("1", imported.Suffixes[1]!.Tier.Tier);
    }

    [Fact]
    public void Import_InvalidJsonOrUnsupportedVersion_ThrowsAndDoesNotClearOriginal()
    {
        var state = new BuildState { Level = 77 };
        EquipmentBaseDefinition beltBase = EquipmentBaseDatabase.Default.ByCategory(EquipmentCategory.Belt).First();
        EquipmentInstance item = state.Equipment.AddBase(beltBase.Id, 90);
        Assert.True(state.Equipment.Equip(item.InstanceId, EquipmentLoadout.BeltSlot));

        Assert.Throws<ArgumentException>(() => BuildDataTransfer.ImportJson(state, "this is not json"));
        Assert.Throws<ArgumentException>(() => BuildDataTransfer.ImportJson(state, ""));
        Assert.Throws<ArgumentException>(() => BuildDataTransfer.ImportJson(state, "{\"formatVersion\": 999}"));

        Assert.Equal(77, state.Level);
        Assert.Single(state.Equipment.Library);
        Assert.NotNull(state.Equipment.GetEquipped(EquipmentLoadout.BeltSlot));
    }

    [Fact]
    public void RoundTrip_Preserves_Legendary_Entry_Roll_Values_And_Legacy_Defaults_Max()
    {
        var source = new BuildState();
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Items
            .First(l => l.Entries.Any(e => e.Affix is { } a && a.T1.HasRange && a.T0.HasRange));
        EquipmentInstance leg = source.Equipment.AddLegendary(def);
        int entryIdx = Enumerable.Range(0, def.Entries.Count).First(i => def.Entries[i].Affix is { } a && a.T1.HasRange && a.T0.HasRange);
        Assert.True(leg.SetLegendaryEntryTier(entryIdx, "0"));
        LegendaryAffixTier t0 = def.Entries[entryIdx].Affix!.T0;
        int rIdx = Enumerable.Range(0, t0.Ranges.Count).First(i => t0.Ranges[i].HasRange);
        double chosen = t0.Ranges[rIdx].RollValues().First();
        Assert.True(leg.SetLegendaryEntryRoll(entryIdx, rIdx, chosen));

        string json = BuildDataTransfer.Serialize(source, "0.1.0");
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        EquipmentInstance imported = Assert.Single(target.Equipment.Library);
        Assert.Equal("0", imported.LegendaryEntryTierAt(entryIdx));
        Assert.Equal(chosen, imported.LegendaryEntryRollValuesAt(entryIdx)[rIdx], 6);
        Assert.Equal(leg.LegendaryAffixLines, imported.LegendaryAffixLines);

        // 旧版本导出文件没有 legendaryEntryRolls 字段时，导入后默认满值且不报错
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var libArray = node["equipment"]!["library"]!.AsArray();
        foreach (var item in libArray)
        {
            item!.AsObject().Remove("legendaryEntryRolls");
        }

        var legacyTarget = new BuildState();
        BuildDataTransfer.ImportJson(legacyTarget, node.ToJsonString());
        EquipmentInstance legacyImported = Assert.Single(legacyTarget.Equipment.Library);
        Assert.Equal(t0.Ranges.Select(r => r.Max).ToArray(), legacyImported.LegendaryEntryRollValuesAt(entryIdx).ToArray());
    }

    [Fact]
    public void RoundTrip_Preserves_LoneWalkers_Aura_Choice_And_Level_Roll()
    {
        var source = new BuildState();
        LegendaryEquipmentDefinition def = LegendaryEquipmentDatabase.Default.Find("lone-walkers-boots")!;
        EquipmentInstance leg = source.Equipment.AddLegendary(def);
        Assert.True(leg.SetLegendaryEntryTier(0, "0"));
        Assert.True(leg.SetLegendaryEntryChoice(0, 2)); // 深层苦痛
        Assert.True(leg.SetLegendaryEntryRoll(0, 0, 28));

        string json = BuildDataTransfer.Serialize(source, "0.1.0");
        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        EquipmentInstance imported = Assert.Single(target.Equipment.Library);
        Assert.Equal(2, imported.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal("0", imported.LegendaryEntryTierAt(0));
        Assert.Equal(28, imported.LegendaryEntryRollValuesAt(0)[0], 6);
        Assert.Equal("你拥有 28 级精密 深层苦痛", imported.LegendaryAffixLines[0]);
        Assert.Equal(leg.LegendaryAffixLines, imported.LegendaryAffixLines);

        // 旧版导出文件无 legendaryEntryChoiceIds 字段时默认第一个候选，不报错
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        foreach (var item in node["equipment"]!["library"]!.AsArray())
        {
            item!.AsObject().Remove("legendaryEntryChoiceIds");
        }

        var legacyTarget = new BuildState();
        BuildDataTransfer.ImportJson(legacyTarget, node.ToJsonString());
        EquipmentInstance legacyImported = Assert.Single(legacyTarget.Equipment.Library);
        Assert.Equal(0, legacyImported.LegendaryEntryChoiceIndexAt(0));
        Assert.Equal(28, legacyImported.LegendaryEntryRollValuesAt(0)[0], 6);
        Assert.Equal("你拥有 28 级精密 法术增幅", legacyImported.LegendaryAffixLines[0]);
    }

    [Fact]
    public void RoundTrip_PreservesEquipmentRemarkName_AndInvalidRemarkIsIgnoredWithWarning()
    {
        BuildState source = BuildRichState();
        EquipmentInstance claw = source.Equipment.Library.First(i => !i.IsLegendary && i.Definition.Category == EquipmentCategory.OneHand);
        claw.SetRemarkName("毕业主手");
        EquipmentInstance legendary = source.Equipment.Library.First(i => i.IsLegendary);
        legendary.SetRemarkName("光环鞋");
        string json = BuildDataTransfer.Serialize(source, "0.1.0");
        Assert.Contains("毕业主手", json);

        var target = new BuildState();
        BuildDataTransfer.ImportJson(target, json);

        EquipmentInstance importedClaw = target.Equipment.Library.First(i => !i.IsLegendary && i.Definition.Category == EquipmentCategory.OneHand);
        Assert.Equal("毕业主手", importedClaw.RemarkName);
        Assert.Equal("毕业主手", importedClaw.DisplayName);
        EquipmentInstance importedLegendary = target.Equipment.Library.First(i => i.IsLegendary);
        Assert.Equal("光环鞋", importedLegendary.RemarkName);
        Assert.Equal("光环鞋", importedLegendary.DisplayName);

        // 非法备注名（超过长度上限）：忽略该备注名并给出警告，其余数据照常导入
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        string tooLong = new string('长', EquipmentInstance.MaxRemarkNameLength + 1);
        foreach (var item in node["equipment"]!["library"]!.AsArray())
        {
            item!["remarkName"] = tooLong;
        }

        var invalidTarget = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(invalidTarget, node.ToJsonString());
        Assert.All(invalidTarget.Equipment.Library, i => Assert.False(i.HasRemarkName));
        Assert.All(invalidTarget.Equipment.Library, i => Assert.Equal(i.DefaultDisplayName, i.DisplayName));
        Assert.Contains(summary.Warnings, w => w.Contains("备注名", StringComparison.Ordinal) && w.Contains("已忽略", StringComparison.Ordinal));
    }

    [Fact]
    public void Import_Skips_Exclusive_Support_In_Wrong_Slot_With_Warning()
    {
        var source = new BuildState();
        source.Skills.SetSkill(false, 0, "Focused_Shot");
        source.Skills.SetSupport(false, 0, 2, "Focused_Shot_Aspire_Magnificent");
        source.Skills.SetSupport(false, 0, 4, "Focused_Shot_Building_Momentum_Noble");
        string json = BuildDataTransfer.Serialize(source, "0.1.0");

        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var supports = node["skills"]!["rows"]![0]!["supports"]!.AsArray();
        var magnificent = supports[2]!.DeepClone();
        supports[2] = null;
        supports[0] = magnificent; // 把华贵专属辅助挪到第 1 槽（非法）

        var target = new BuildState();
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, node.ToJsonString());
        Assert.Null(target.Skills.GetSupport(false, 0, 0));
        Assert.Null(target.Skills.GetSupport(false, 0, 2));
        Assert.Equal("Focused_Shot_Building_Momentum_Noble", target.Skills.GetSupport(false, 0, 4));
        Assert.Contains(summary.Warnings, w => w.Contains("仅限装备在第 3 个辅助技能槽", StringComparison.Ordinal));
    }
}
