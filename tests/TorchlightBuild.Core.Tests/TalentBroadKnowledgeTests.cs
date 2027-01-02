using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>
/// 核心天赋「博闻强识」（钢铁先锋 <c>Steel_Vanguard</c> 核心天赋 <c>c-24-2</c>）机制测试（2027-01-02）：
/// <list type="bullet">
///   <item>词条原文：「额外 +100% 贯注技能伤害 / +50% 贯注技能魔力封印补偿 / 允许在主动技能槽位装备贯注技能」。</item>
///   <item>未点出时主动技能 5 行（含第 1 行核心技能位）只接受主动技能，贯注被动仍抛异常；
///         点出后（天赋板 id + 核心天赋 id 双重校验）主动 5 行可装备 10 个贯注被动（含精密版），非贯注被动仍不可。</item>
///   <item>取消选择 / 未解锁时主动槽中的贯注被动被清理（第 1 行按默认技能回填），其 20% 魔力封印与 +50% 贯注补偿照常结算。</item>
///   <item>导入导出先天赋后技能：已点出时可往返，未点出时跳过并给出「博闻强识」警告。</item>
/// </list>
/// </summary>
public sealed class TalentBroadKnowledgeTests
{
    private const string FocusFocusId = "Flame_Focus";
    private const string FocusAcutenessId = "Acuteness_Focus";
    private const string FocusThunderId = "Thunder_Focus";

    private static Skill Skill(string id) => SkillDatabase.Default.Find(id)!;

    private static BuildAffixList ListOf(params string[] texts)
    {
        var lines = texts.Select(t => new BuildAffixLine("前缀 1", "T2", "测试", t, IsEmpty: false)).ToArray();
        var group = new BuildAffixGroup("装备", "武器1", "测试物品", string.Empty, "#FFFFFF", lines);
        return new BuildAffixList(new[] { group }, Array.Empty<BuildAffixTab>(), 1, lines.Length, 0);
    }

    private static void AllocatePoints(BuildState state, int slot, int count)
    {
        TalentBoardAllocation allocation = state.Talents.GetSlot(slot)!;
        int guard = 0;
        while (allocation.Spent < count && guard++ < 200)
        {
            TalentTreeNode? next = allocation.Tree.Nodes
                .Where(n => allocation.CanAllocate(n.Id, state.Talents.Remaining(state.TalentPoints)) == TalentAllocateBlock.None)
                .OrderBy(n => n.Column)
                .ThenBy(n => n.Row)
                .FirstOrDefault();
            Assert.NotNull(next);
            Assert.True(state.Talents.TryAllocate(slot, next!.Id, state.TalentPoints));
        }

        Assert.True(allocation.Spent >= count);
    }

    private static BuildState StateWithBroadKnowledge(bool select = true)
    {
        var state = new BuildState { Level = 100 };
        TalentBoard board = TalentDatabase.Default.Find(TalentUnlockRules.BroadKnowledgeBoardId)!;
        const int slot = 2; // 钢铁先锋为进阶板，放入 2 号槽
        state.Talents.SetBoard(slot, board);
        AllocatePoints(state, slot, 24);
        Assert.True(state.Talents.TrySelectCore(slot, TalentUnlockRules.BroadKnowledgeCoreId));
        if (select)
        {
            state.NotifyTalentsChanged();
        }

        return state;
    }

    [Fact]
    public void BroadKnowledgeAffix_Description_IsSplitIntoThreeMechanicLines()
    {
        TalentBoard board = TalentDatabase.Default.Find(TalentUnlockRules.BroadKnowledgeBoardId)!;
        Assert.Equal("钢铁先锋", board.Name);
        TalentCoreNode core = board.Tree.CoreNodes.Single(c => c.Id == TalentUnlockRules.BroadKnowledgeCoreId);
        Assert.Equal(TalentUnlockRules.BroadKnowledgeName, core.Name);

        string[] lines = core.Description.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("额外 +100% 贯注技能伤害", lines);
        Assert.Contains("+50% 贯注技能魔力封印补偿", lines);
        Assert.Contains(TalentUnlockRules.AllowFocusInActiveSlotsText, lines);
        Assert.Contains(lines, l => l.Contains("神格生效上限：1", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("魔力封印补偿允许", StringComparison.Ordinal));
    }

    [Fact]
    public void Unlock_Requires_SteelVanguard_c24_2_NotSameCoreOnOtherBoard()
    {
        var state = new BuildState { Level = 100 };
        Assert.False(state.Skills.FocusInActiveSlotsUnlocked);

        // 其他天赋板上的同名核心天赋 id（c-24-2）不触发解锁
        TalentBoard? other = TalentDatabase.Default.BoardsForSlot(2)
            .FirstOrDefault(b => b.Id != TalentUnlockRules.BroadKnowledgeBoardId
                && b.Tree.CoreNodes.Any(c => c.Id == TalentUnlockRules.BroadKnowledgeCoreId));
        Assert.NotNull(other);
        state.Talents.SetBoard(2, other!);
        AllocatePoints(state, 2, 24);
        Assert.True(state.Talents.TrySelectCore(2, TalentUnlockRules.BroadKnowledgeCoreId));
        state.NotifyTalentsChanged();
        Assert.False(state.Skills.FocusInActiveSlotsUnlocked);
        Assert.Throws<ArgumentException>(() => state.Skills.SetSkill(false, 0, FocusFocusId));

        // 换成钢铁先锋但选的是同板其他核心天赋，同样不解锁
        TalentBoard steel = TalentDatabase.Default.Find(TalentUnlockRules.BroadKnowledgeBoardId)!;
        state.Talents.SetBoard(2, steel);
        AllocatePoints(state, 2, 24);
        TalentCoreNode otherCore = steel.Tree.CoreNodes
            .First(c => c.Id != TalentUnlockRules.BroadKnowledgeCoreId && c.RequiredPoints <= 24);
        Assert.True(state.Talents.TrySelectCore(2, otherCore.Id));
        state.NotifyTalentsChanged();
        Assert.False(state.Skills.FocusInActiveSlotsUnlocked);
        Assert.Throws<ArgumentException>(() => state.Skills.SetSkill(false, 0, FocusFocusId));

        // 选定博闻强识（c-24-2）后才解锁
        Assert.True(state.Talents.TrySelectCore(2, TalentUnlockRules.BroadKnowledgeCoreId));
        state.NotifyTalentsChanged();
        Assert.True(state.Skills.FocusInActiveSlotsUnlocked);
        state.Skills.SetSkill(false, 0, FocusFocusId);
        Assert.Equal(FocusFocusId, state.Skills.GetSkill(false, 0));
    }

    [Fact]
    public void Unlocked_FocusSkills_CanEquipInAllActiveRows_UpToLevel40_OtherPassivesStillRejected()
    {
        BuildState state = StateWithBroadKnowledge();
        Assert.True(state.Skills.FocusInActiveSlotsUnlocked);

        var focusPassives = SkillDatabase.Default.PassiveSkills.Where(TalentUnlockRules.IsFocusSkill).ToList();
        Assert.Equal(10, focusPassives.Count);

        int index = 0;
        foreach (Skill focus in focusPassives)
        {
            int row = index % SkillLoadout.ActiveRowCount;
            state.Skills.SetSkill(false, row, focus.Id);
            Assert.Equal(focus.Id, state.Skills.GetSkill(false, row));
            // 贯注被动最高 40 级：主动槽中的贯注被动同样可设到 40 级
            state.Skills.SetSkillLevel(false, row, 40);
            Assert.Equal(40, state.Skills.GetSkillLevel(false, row));
            index++;
        }

        Assert.All(Enumerable.Range(0, SkillLoadout.ActiveRowCount),
            row => Assert.True(TalentUnlockRules.IsFocusSkill(Skill(state.Skills.GetSkill(false, row)!))));

        // 非贯注被动、辅助仍不能进主动槽；主动技能仍可放入；贯注被动也可照常放被动槽
        Assert.Throws<ArgumentException>(() => state.Skills.SetSkill(false, 0, "Fearless"));
        Assert.Throws<ArgumentException>(() => state.Skills.SetSkill(false, 0, "Focus_Buff"));
        Assert.Throws<ArgumentException>(() => state.Skills.SetSkill(false, 0, "Seal_Conversion"));
        state.Skills.SetSkill(false, 4, "Leap_Attack");
        Assert.Equal("Leap_Attack", state.Skills.GetSkill(false, 4));
        state.Skills.SetSkill(true, 0, FocusFocusId);
        Assert.Equal(FocusFocusId, state.Skills.GetSkill(true, 0));

        // 独立构造（未传解锁委托）的技能栏恒为未解锁
        var standalone = new SkillLoadout();
        Assert.False(standalone.FocusInActiveSlotsUnlocked);
        Assert.Throws<ArgumentException>(() => standalone.SetSkill(false, 0, FocusFocusId));
    }

    [Fact]
    public void DeselectingBroadKnowledge_ClearsFocusFromActiveSlots_AndRestoresDefaultFirstSkill()
    {
        BuildState state = StateWithBroadKnowledge();
        state.Skills.SetFirstActiveDefaultSkill("Leap_Attack", applyNow: false);
        state.Skills.SetSkill(false, 0, FocusFocusId);
        state.Skills.SetSkillLevel(false, 0, 40);

        // 第 3 行放锐利贯注并挂一个兼容辅助，验证取消后连带清空辅助槽
        Skill acuteness = Skill(FocusAcutenessId);
        Skill support = SkillDatabase.Default.SupportSkills
            .First(s => SkillSupportRules.CanEquipInSlot(acuteness, s, 0));
        state.Skills.SetSkill(false, 2, FocusAcutenessId);
        state.Skills.SetSupport(false, 2, 0, support.Id);
        Assert.Equal(support.Id, state.Skills.GetSupport(false, 2, 0));

        // 解锁状态下清理是空操作
        Assert.False(state.Skills.RemoveFocusFromActiveSlotsIfLocked());
        Assert.Equal(FocusFocusId, state.Skills.GetSkill(false, 0));

        // 取消核心选择 → 通知后主动槽贯注被清理；第 1 行回填默认主动技能（等级重置 20）
        Assert.True(state.Talents.TryDeselectCore(2, TalentUnlockRules.BroadKnowledgeCoreId));
        state.NotifyTalentsChanged();
        Assert.False(state.Skills.FocusInActiveSlotsUnlocked);
        Assert.Equal("Leap_Attack", state.Skills.GetSkill(false, 0));
        Assert.Equal(20, state.Skills.GetSkillLevel(false, 0));
        Assert.Null(state.Skills.GetSkill(false, 2));
        Assert.Null(state.Skills.GetSupport(false, 2, 0));

        // 失去解锁后不能再把贯注被动放入主动槽
        Assert.Throws<ArgumentException>(() => state.Skills.SetSkill(false, 2, FocusAcutenessId));
    }

    [Fact]
    public void BuildAffixList_FocusGroup_IncludesActiveSlotFocusSkills_OnlyWhenUnlocked()
    {
        BuildState state = StateWithBroadKnowledge();
        state.Skills.SetSkill(false, 0, FocusFocusId);
        state.Skills.SetSkillLevel(false, 0, 20);
        state.Skills.SetSkill(false, 2, FocusAcutenessId);
        state.Skills.SetSkillLevel(false, 2, 20);

        BuildAffixList list = BuildAffixListBuilder.Build(state);
        BuildAffixGroup flame = list.Groups.Single(g => g.SourceTab == "技能"
            && g.SourceBadge == "贯注" && g.ItemTitle == "熔火贯注");
        Assert.Contains("主动栏第 1 槽", flame.ItemSubtitle);
        Assert.Contains(flame.Lines, l => l.IncludeInCalculation
            && l.Text.StartsWith("额外 ", StringComparison.Ordinal) && l.Text.Contains("火焰伤害"));

        BuildAffixGroup acuteness = list.Groups.Single(g => g.SourceTab == "技能"
            && g.SourceBadge == "贯注" && g.ItemTitle == "锐利贯注");
        Assert.Contains("主动栏第 3 槽", acuteness.ItemSubtitle);

        // 天赋板 2 分组包含博闻强识核心词条原文，且「额外 +100% 贯注技能伤害」按所选技能「贯注」标签生效
        BuildAffixGroup talentGroup = list.Groups.Single(g => g.SourceTab == "天赋" && g.SourceBadge == "天赋板 2");
        Assert.Contains(talentGroup.Lines, l => l.Name == TalentUnlockRules.BroadKnowledgeName
            && l.Text.Contains("额外 +100% 贯注技能伤害", StringComparison.Ordinal)
            && l.Text.Contains(TalentUnlockRules.AllowFocusInActiveSlotsText, StringComparison.Ordinal));
        var focusExtra = AffixStatCalculator.ComputeExtraDamageByElement(list, Skill(FocusFocusId));
        Assert.Contains(focusExtra.AllContributions,
            c => c.Kind == StatAffixContributionKind.Extra
                && c.Text.Contains("额外 +100% 贯注技能伤害", StringComparison.Ordinal));
        var activeExtra = AffixStatCalculator.ComputeExtraDamageByElement(list, Skill("Chromatic_Shot"));
        Assert.DoesNotContain(activeExtra.AllContributions,
            c => c.Text.Contains("额外 +100% 贯注技能伤害", StringComparison.Ordinal));

        // 未点出博闻强识时，贯注分组只扫描被动栏（没有被动的场景不产生主动栏贯注分组）
        var locked = new BuildState();
        locked.Skills.SetSkill(true, 0, FocusFocusId);
        BuildAffixGroup lockedFlame = BuildAffixListBuilder.Build(locked).Groups.Single(g => g.SourceTab == "技能"
            && g.SourceBadge == "贯注" && g.ItemTitle == "熔火贯注");
        Assert.Contains("被动栏第 1 槽", lockedFlame.ItemSubtitle);
        Assert.DoesNotContain("主动栏", lockedFlame.ItemSubtitle);
    }

    [Fact]
    public void AllFocusPassives_AreBuffOnly_AndFlintDerivedSkillStaysDotOnly()
    {
        foreach (Skill focus in SkillDatabase.Default.PassiveSkills.Where(TalentUnlockRules.IsFocusSkill))
        {
            Assert.Equal(new[] { DamageCalcMode.Buff }, SkillCalcModeRules.AllowedModes(focus));
            Assert.Equal(DamageCalcMode.Buff, SkillCalcModeRules.DefaultMode(focus));
        }

        // 携带火石的熔火贯注派生技能（熔火打击）仍只允许「持续」
        Skill derived = FlameFocusFlintSkill.BuildDerivedSkill(Skill(FocusFocusId));
        Assert.Equal(new[] { DamageCalcMode.Dot }, SkillCalcModeRules.AllowedModes(derived));
        Assert.Equal(DamageCalcMode.Dot, SkillCalcModeRules.DefaultMode(derived));
    }

    [Fact]
    public void BroadKnowledge_Extra100PercentFocusDamage_AppliesOnlyToFocusSkill()
    {
        BuildAffixList list = ListOf(
            "额外 +100% 贯注技能伤害",
            "+50% 贯注技能魔力封印补偿",
            TalentUnlockRules.AllowFocusInActiveSlotsText);

        // 贯注技能：额外 +100% 技能伤害 → 各元素额外乘区 ×2
        var focusStats = AffixStatCalculator.ComputeExtraDamageByElement(list, Skill(FocusFocusId));
        foreach (double factor in focusStats.Factors)
        {
            Assert.Equal(2.0, factor, 6);
        }

        Assert.Contains(focusStats.AllContributions,
            c => c.Kind == StatAffixContributionKind.Extra && Math.Abs(c.Value - 100) < 1e-9
                && c.Text.Contains("贯注技能伤害", StringComparison.Ordinal));

        // 非贯注主动技能 / 非贯注被动：不适用（额外乘区保持 ×1）
        var activeStats = AffixStatCalculator.ComputeExtraDamageByElement(list, Skill("Chromatic_Shot"));
        Assert.All(activeStats.Factors, factor => Assert.Equal(1.0, factor, 6));
        Assert.DoesNotContain(activeStats.AllContributions,
            c => c.Text.Contains("贯注技能伤害", StringComparison.Ordinal));

        var otherPassiveStats = AffixStatCalculator.ComputeExtraDamageByElement(list, Skill("Fearless"));
        Assert.All(otherPassiveStats.Factors, factor => Assert.Equal(1.0, factor, 6));
    }

    [Fact]
    public void ManaSeal_ActiveSlotFocus_Counts20Percent_AndTalentCompensationApplies()
    {
        var activeFocus = new[]
        {
            new PassiveSkillReservationInput(FocusFocusId, 20, Array.Empty<(string, int)>(), Row: 0, IsActiveSlot: true),
        };

        // 固定 20% 魔力封印 + 博闻强识「+50% 贯注技能魔力封印补偿」：1000 × 20% ÷ (1 + 50%) = 133.33
        ManaSealResult withComp = ManaSealCalculator.Calculate(
            ListOf("+50% 贯注技能魔力封印补偿"), activeFocus, 1000, 1000);
        Assert.Equal(1000 * 0.2 / 1.5, withComp.ReservedMana, 6);
        Assert.Equal(0, withComp.ReservedLife, 6);
        Assert.Contains(withComp.Contributions, c => c.Text.Contains("熔火贯注", StringComparison.Ordinal)
            && c.Text.Contains("固定保留 20%", StringComparison.Ordinal)
            && c.Text.Contains("13.33%", StringComparison.Ordinal));

        // 无补偿词缀：固定 20% 全额保留
        ManaSealResult noComp = ManaSealCalculator.Calculate(
            ListOf("额外 +100% 贯注技能伤害"), activeFocus, 1000, 1000);
        Assert.Equal(200, noComp.ReservedMana, 6);
    }

    [Fact]
    public void ManaSeal_ActiveSlotFocus_IgnoresPassiveRowGrantedSupports()
    {
        Skill seal = Skill("Seal_Conversion");
        BuildAffixList list = ListOf($"所有被动技能栏被 20 级的{seal.Name}辅助");

        // 主动槽中的贯注被动不受「所有被动技能栏被 N 级封印转化辅助」影响（仍为魔力封印）
        var active = new[]
        {
            new PassiveSkillReservationInput(FocusFocusId, 20, Array.Empty<(string, int)>(), Row: 0, IsActiveSlot: true),
        };
        ManaSealResult activeResult = ManaSealCalculator.Calculate(list, active, 1000, 1000);
        Assert.Equal(200, activeResult.ReservedMana, 6);
        Assert.Equal(0, activeResult.ReservedLife, 6);

        // 对照组：同一技能作为被动栏输入（IsActiveSlot=false）时，词缀授予的封印转化生效 → 生命封印
        var passive = new[]
        {
            new PassiveSkillReservationInput(FocusFocusId, 20, Array.Empty<(string, int)>(), Row: 0, IsActiveSlot: false),
        };
        ManaSealResult passiveResult = ManaSealCalculator.Calculate(list, passive, 1000, 1000);
        Assert.Equal(0, passiveResult.ReservedMana, 6);
        Assert.True(passiveResult.ReservedLife > 0);
    }

    [Fact]
    public void BuildDataTransfer_RoundTrips_FocusSkillInActiveSlot_AndWarnsWhenLocked()
    {
        BuildState source = StateWithBroadKnowledge();
        source.Skills.SetSkill(false, 0, FocusFocusId);
        source.Skills.SetSkillLevel(false, 0, 40);
        source.Skills.SetSupport(false, 0, 2, FlameFocusFlintSkill.FlintSupportId);
        source.Skills.SetSupportLevel(false, 0, 2, 20);
        source.Skills.SetSupportTier(false, 0, 2, 1);
        source.Skills.SetSkill(false, 3, FocusThunderId);
        source.Skills.SetSkillLevel(false, 3, 40);

        string json = BuildDataTransfer.Serialize(source);
        var target = new BuildState { Level = 100 };
        BuildImportSummary summary = BuildDataTransfer.ImportJson(target, json);
        Assert.Empty(summary.Warnings);
        Assert.True(target.Skills.FocusInActiveSlotsUnlocked);
        Assert.Equal(FocusFocusId, target.Skills.GetSkill(false, 0));
        Assert.Equal(40, target.Skills.GetSkillLevel(false, 0));
        Assert.Equal(FlameFocusFlintSkill.FlintSupportId, target.Skills.GetSupport(false, 0, 2));
        Assert.Equal(1, target.Skills.GetSupportTier(false, 0, 2));
        Assert.Equal(FocusThunderId, target.Skills.GetSkill(false, 3));
        Assert.Equal(40, target.Skills.GetSkillLevel(false, 3));

        // 主动槽中的熔火贯注 + 火石：同样可派生熔火打击
        Skill? derived = FlameFocusFlintSkill.TryBuildForRow(target.Skills, isPassive: false, 0);
        Assert.NotNull(derived);
        Assert.Contains("持续伤害", derived!.Tags);

        // 剔除天赋（未点出博闻强识）后导入：跳过主动槽贯注并给出警告，第 1 行回填默认主动技能
        BuildDataSnapshot lockedSnapshot = BuildDataTransfer.Parse(json);
        lockedSnapshot.Talents = new TalentSnapshot();
        var locked = new BuildState { Level = 100 };
        BuildImportSummary lockedSummary = BuildDataTransfer.Import(locked, lockedSnapshot);
        Assert.False(locked.Skills.FocusInActiveSlotsUnlocked);
        Assert.Contains(lockedSummary.Warnings, w => w.Contains("博闻强识", StringComparison.Ordinal)
            && w.Contains("熔火贯注", StringComparison.Ordinal));
        Assert.NotEqual(FocusFocusId, locked.Skills.GetSkill(false, 0));
        Assert.Null(locked.Skills.GetSkill(false, 3));
        Assert.Null(locked.Skills.GetSupport(false, 3, 0));
    }
}
