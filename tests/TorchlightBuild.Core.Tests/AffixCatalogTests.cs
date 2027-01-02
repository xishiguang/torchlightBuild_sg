using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Items;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;
using Xunit;

namespace TorchlightBuild.Core.Tests;

/// <summary>校验「词缀库」页的词缀总览：七个真实来源词缀库（追忆 / 天赋 / 装备 / 高塔序列 / 传奇装备（固定词缀 + 占位文本候选词缀）/ 追忆复苏 / 神格棱镜）与技能库（主动 / 辅助 / 被动 / 触媒）全部登记、字段映射与关键词搜索；不收录无来源的通用占位词条。</summary>
public class AffixCatalogTests
{
    private static readonly MemoryDatabase Db = MemoryDatabase.Default;
    private static readonly TalentAffixLibrary Talent = TalentAffixLibrary.Default;
    private static readonly EquipmentAffixDatabase EquipmentAffixes = EquipmentAffixDatabase.Default;
    private static readonly TowerSequenceAffixDatabase TowerSequences = TowerSequenceAffixDatabase.Default;
    private static readonly LegendaryEquipmentDatabase Legendary = LegendaryEquipmentDatabase.Default;
    private static readonly MemoryRevivalDatabase Revival = MemoryRevivalDatabase.Default;
    private static readonly SkillDatabase Skills = SkillDatabase.Default;
    private static readonly PrismDatabase Prisms = PrismDatabase.Default;
    private static readonly IReadOnlyList<AffixCatalogEntry> All = AffixCatalogBuilder.Build();

    private static AffixCatalogEntry ById(string id) => All.Single(e => e.Id == id);

    [Fact]
    public void Build_ListsEveryAffixFromAllLibraries()
    {
        // 追忆词缀库 234 条 + 天赋词缀库 1014 条 + 装备词缀库 2534 条 + 武器高塔序列词缀库 111 条
        // + 传奇装备词缀 1670 条（固定词缀 1437 + 占位文本候选词缀 233）+ 追忆复苏词缀 83 条 + 技能库 766 条
        // + 神格棱镜词缀库 200 条（基础 33 + 影响范围 7 + 天赋还获得 66（全部两档）+ 传奇机制 28（14 两档 + 12 同值 + 2 诡幻专属）+ 异化核心 66）
        Assert.Equal(Db.Affixes.Count + Talent.Count + EquipmentAffixes.AffixCount + TowerSequences.AffixCount + Legendary.AffixCount + Legendary.ChoiceAffixCount + Revival.Count + Skills.Count,
            All.Count(e => e.Library != AffixCatalogBuilder.PrismLibraryLabel));
        Assert.Equal(6412 + 200, All.Count);

        Assert.Equal(Db.Affixes.Count, All.Count(e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel));
        Assert.Equal(Talent.Count, All.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(EquipmentAffixes.AffixCount, All.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel));
        Assert.Equal(TowerSequences.AffixCount, All.Count(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel));
        Assert.Equal(Legendary.AffixCount + Legendary.ChoiceAffixCount, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel));
        Assert.Equal(Revival.Count, All.Count(e => e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel));
        Assert.Equal(234, All.Count(e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel));
        Assert.Equal(1014, All.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(2534, All.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel));
        Assert.Equal(111, All.Count(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel));
        Assert.Equal(1670, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel));
        Assert.Equal(1437, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && !e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)));
        Assert.Equal(233, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)));
        Assert.Equal(83, All.Count(e => e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel));

        // 技能库 766 条：主动 214 / 被动 55 / 普通辅助 155 / 华贵辅助 148 / 崇高辅助 165 / 触媒 29
        Assert.Equal(Skills.Count, All.Count(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel));
        Assert.Equal(766, All.Count(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel));
        Assert.Equal(214, All.Count(e => e.Category == AffixCatalogBuilder.SkillActiveCategory));
        Assert.Equal(55, All.Count(e => e.Category == AffixCatalogBuilder.SkillPassiveCategory));
        Assert.Equal(155, All.Count(e => e.Category == AffixCatalogBuilder.SkillNormalSupportCategory));
        Assert.Equal(148, All.Count(e => e.Category == AffixCatalogBuilder.SkillMagnificentSupportCategory));
        Assert.Equal(165, All.Count(e => e.Category == AffixCatalogBuilder.SkillNobleSupportCategory));
        Assert.Equal(29, All.Count(e => e.Category == AffixCatalogBuilder.SkillActivationMediumCategory));
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel), e =>
        {
            Assert.StartsWith("skill.", e.Id);
            Assert.False(e.IsExtra);
            Assert.Equal("普通", e.KindLabel);
            Assert.Equal(AffixCatalogBuilder.SkillTierPanelTitle, e.TierPanelTitle);
        });

        // 神格棱镜词缀库 200 条：基础 33 / 影响范围 7 / 天赋还获得 66 / 传奇机制 28 / 异化核心 66
        Assert.Equal(200, All.Count(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel));
        Assert.Equal(33, All.Count(e => e.Category == AffixCatalogBuilder.PrismBaseCategory));
        Assert.Equal(7, All.Count(e => e.Category == AffixCatalogBuilder.PrismRangeCategory));
        Assert.Equal(66, All.Count(e => e.Category.StartsWith(AffixCatalogBuilder.PrismRareCategory, StringComparison.Ordinal)));
        Assert.Equal(28, All.Count(e => e.Category == AffixCatalogBuilder.PrismLegendaryCategory));
        Assert.Equal(66, All.Count(e => e.Category == AffixCatalogBuilder.PrismAlteredCategory));
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel), e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Name));
            Assert.Equal(AffixCatalogBuilder.PrismLibraryLabel, e.Library);
        });

        // 全部条目 id 唯一、展示字段不为空
        Assert.Equal(All.Count, All.Select(e => e.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(All, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.Category));
            Assert.False(string.IsNullOrWhiteSpace(entry.EffectText));
            Assert.False(string.IsNullOrWhiteSpace(entry.TierText));
            Assert.NotEmpty(entry.Tags);
            Assert.False(string.IsNullOrWhiteSpace(entry.TierPanelTitle));
        });
    }

    [Fact]
    public void Build_AppendsTalentAffixesAfterMemory()
    {
        // 前 234 条为追忆词缀；随后 1014 条为天赋词缀（与天赋词缀库同顺序）
        Assert.Equal(
            Talent.All.Select(a => a.Id),
            All.Skip(234).Take(Talent.Count).Select(e => e.Id));
        Assert.All(All.Skip(234).Take(Talent.Count), e => Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library));
    }

    [Fact]
    public void Build_AppendsEquipmentAffixesAfterTalent()
    {
        // 天赋词缀之后 2534 条为装备词缀（与装备词缀库同顺序：38 种装备类型 → 前缀 → 后缀 → 基础词缀 → 侵蚀基底）
        Assert.Equal(
            EquipmentAffixes.AllAffixes.Select(a => a.Id),
            All.Skip(234 + Talent.Count).Take(EquipmentAffixes.AffixCount).Select(e => e.Id));
        Assert.All(All.Skip(234 + Talent.Count).Take(EquipmentAffixes.AffixCount),
            e => Assert.Equal(AffixCatalogBuilder.EquipmentLibraryLabel, e.Library));

        // 第一条 = 爪 初阶前缀「最大魔力」；装备词缀最后一条 = 腰带 侵蚀基底
        Assert.Equal("equipment.claw.prefix.106010080", All[234 + Talent.Count].Id);
        Assert.Equal("equipment.belt.corrosion.60062319", All[234 + Talent.Count + EquipmentAffixes.AffixCount - 1].Id);
    }

    [Fact]
    public void Build_AppendsTowerSequenceAffixesAfterEquipment()
    {
        // 装备词缀之后 111 条为武器高塔序列词缀（与高塔序列词缀库同顺序：中阶序列 → 高阶序列，序列内按页面顺序）
        const int start = 234 + 1014 + 2534;
        Assert.Equal(3782, start);
        Assert.Equal(
            TowerSequences.AllAffixes.Select(a => a.Id),
            All.Skip(start).Take(TowerSequences.AffixCount).Select(e => e.Id));
        Assert.All(All.Skip(start).Take(TowerSequences.AffixCount),
            e => Assert.Equal(AffixCatalogBuilder.TowerSequenceLibraryLabel, e.Library));

        // 第一条 = 中阶序列 1|2|6 · 单手武器「额外 +8% 主手武器伤害」；最后一条 = 高阶序列 2|5|6|7 · 盾牌
        Assert.Equal("tower-sequence.mid-1-2-6.160401001", All[start].Id);
        Assert.Equal("tower-sequence.high-2-5-6-7.160587080", All[start + TowerSequences.AffixCount - 1].Id);
    }

    [Fact]
    public void Build_AppendsLegendaryAffixesAfterTowerSequence()
    {
        // 高塔序列之后：先 1437 条固定传奇词缀（与传奇装备库同顺序：38 个装备类型顺序 → 页面内卡片顺序 → 卡片上的词缀顺序），
        // 再 233 条占位文本候选词缀（按装备顺序 → 装备内候选去重顺序）
        const int start = 234 + 1014 + 2534 + 111;
        Assert.Equal(3893, start);
        Assert.Equal(
            Legendary.AllAffixes.Select(a => a.Id),
            All.Skip(start).Take(Legendary.AffixCount).Select(e => e.Id));
        Assert.All(All.Skip(start).Take(Legendary.AffixCount), e =>
        {
            Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, e.Library);
            Assert.DoesNotContain(AffixCatalogBuilder.LegendaryChoicePoolTag, e.Tags);
        });
        Assert.Equal(1437, All.Skip(start).Take(Legendary.AffixCount).Count());

        // 第一条 = 爪「不落之月」第 1 条词缀；最后一条固定词缀 = 腰带「悼神」的最后一条固定词缀
        Assert.Equal("legendary.eternal-moon.51270311", All[start].Id);
        Assert.Equal("legendary.pantheons-elegy.51534331", All[start + Legendary.AffixCount - 1].Id);
        Assert.Equal("爪 · 不落之月", All[start].Category);
        Assert.Equal("腰带 · 悼神", All[start + Legendary.AffixCount - 1].Category);

        // 候选词缀段（开始下标 5330）：与传奇装备库 AllChoiceAffixes 同顺序；第一条 = 刎颈之刻候选，最后一条 = 悼神「炼金术士的悼言」
        const int choiceStart = start + 1437;
        Assert.Equal(5330, choiceStart);
        Assert.Equal(
            Legendary.AllChoiceAffixes.Select(a => a.Id),
            All.Skip(choiceStart).Take(Legendary.ChoiceAffixCount).Select(e => e.Id));
        Assert.All(All.Skip(choiceStart).Take(Legendary.ChoiceAffixCount), e =>
        {
            Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, e.Library);
            Assert.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag, e.Tags);
        });
        Assert.Equal(233, All.Skip(choiceStart).Take(Legendary.ChoiceAffixCount).Count());
        Assert.Equal("legendary.throat-slasher.51270731", All[choiceStart].Id);
        Assert.Equal("legendary.pantheons-elegy.55534361", All[choiceStart + Legendary.ChoiceAffixCount - 1].Id);

        // 占位文本行（如「<随机一条攻击或法术物理点伤>」）的候选词缀已入词缀库：五芒星盘 5 组 × 2 条 = 10 条
        Assert.Equal(10, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.Category == "项链 · 五芒星盘"));
    }

    [Fact]
    public void Build_MapsLegendaryAffixFields()
    {
        // 匕首「求告匕首」第 1 条词缀：来源 = 类型 · 传奇装备名；词缀名 = 侵蚀档（T0）文本模板；效果 = 侵蚀档文本；档位 = 2 档（T0 侵蚀最好）
        AffixCatalogEntry physical = ById("legendary.imploration-dagger.51280411");
        Assert.Equal("#% 该装备物理伤害", physical.Name);
        Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, physical.Library);
        Assert.Equal("匕首 · 求告匕首", physical.Category);
        Assert.False(physical.IsExtra);
        Assert.Equal("普通", physical.KindLabel);
        Assert.Equal("+(110-150)% 该装备物理伤害", physical.EffectText);
        Assert.Equal("2 档（T0 侵蚀最好）", physical.TierText);
        Assert.Equal(AffixCatalogBuilder.LegendaryTierText, physical.TierText);
        Assert.Equal(new[] { "传奇装备", "匕首", "求告匕首" }, physical.Tags);
        // 展开面板两档：T0 侵蚀（侵蚀词缀）→ T1（普通词缀），由好到差
        Assert.Equal(new[] { "T0 侵蚀", "T1" }, physical.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { AffixCatalogBuilder.LegendaryCorrodedTierLabel, AffixCatalogBuilder.LegendaryNormalTierLabel }, physical.Tiers.Select(t => t.Label));
        Assert.Equal("+(110-150)% 该装备物理伤害", physical.Tiers[0].Text);
        Assert.Equal("+(90-100)% 该装备物理伤害", physical.Tiers[1].Text);
        Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, physical.TierPanelTitle);
        Assert.Equal("档位数值（由好到差）", physical.TierPanelTitle);

        // 全部固定传奇词缀：两档（T0 侵蚀 / T1）、效果 = 侵蚀档文本、来源列以装备类型开头、标签固定 3 个
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && !e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)), e =>
        {
            Assert.Equal(new[] { "T0 侵蚀", "T1" }, e.Tiers.Select(t => t.Label));
            Assert.Equal(e.EffectText, e.Tiers[0].Text);
            Assert.Equal("2 档（T0 侵蚀最好）", e.TierText);
            Assert.Equal(3, e.Tags.Count);
            Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, e.Tags[0]);
            Assert.Equal(e.Category, $"{e.Tags[1]} · {e.Tags[2]}");
            Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, e.TierPanelTitle);
        });

        // 候选传奇词缀：同样两档，标签 = 传奇装备 · 类型 · 装备名 · 随机词缀 · 所属占位文本
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)), e =>
        {
            Assert.Equal(new[] { "T0 侵蚀", "T1" }, e.Tiers.Select(t => t.Label));
            Assert.Equal(e.EffectText, e.Tiers[0].Text);
            Assert.Equal("2 档（T0 侵蚀最好）", e.TierText);
            Assert.True(e.Tags.Count >= 5);
            Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, e.Tags[0]);
            Assert.Equal(e.Category, $"{e.Tags[1]} · {e.Tags[2]}");
            Assert.Equal(AffixCatalogBuilder.LegendaryChoicePoolTag, e.Tags[3]);
            Assert.All(e.Tags.Skip(4), tag => Assert.True(tag.StartsWith('<') && tag.EndsWith('>')));
            Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, e.TierPanelTitle);
        });

        // 五芒星盘候选词缀：攻击 / 法术物理点伤（T1 → T0），标签带上所属占位文本
        AffixCatalogEntry pentagramPhysical = ById("legendary.pentagram-astrolabe.51521401");
        Assert.Equal("攻击附加 # - # 点物理伤害", pentagramPhysical.Name);
        Assert.Equal("项链 · 五芒星盘", pentagramPhysical.Category);
        Assert.Equal("攻击附加 (11-13) - (13-15) 点物理伤害", pentagramPhysical.EffectText);
        Assert.Equal("攻击附加 (5-7) - (7-9) 点物理伤害", pentagramPhysical.Tiers[1].Text);
        Assert.Equal(new[] { "传奇装备", "项链", "五芒星盘", "随机词缀", "<随机一条攻击或法术物理点伤>" }, pentagramPhysical.Tags);
        AffixCatalogEntry pentagramSpell = ById("legendary.pentagram-astrolabe.51521411");
        Assert.Equal("法术附加 # - # 点物理伤害", pentagramSpell.Name);
        Assert.Equal("法术附加 (5-7) - (7-9) 点物理伤害", pentagramSpell.Tiers[1].Text);

        // 多行相同占位文本共享候选池的装备：幻造奇美拉 3 行相同占位文本只列 65 条候选（不重复），另有 3 条固定词缀
        Assert.Equal(68, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.Category == "力量鞋子 · 幻造奇美拉"));
        Assert.Equal(65, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && e.Category == "力量鞋子 · 幻造奇美拉" && e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)));
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
                && e.Category == "力量鞋子 · 幻造奇美拉" && e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)),
            e => Assert.Equal(new[] { "传奇装备", "力量鞋子", "幻造奇美拉", "随机词缀", "<随机一条传奇词缀>" }, e.Tags));

        // 侵蚀后文案变化 + 额外词条：智慧胸甲「恶劫」第 4 条 T1「额外 -25% 恶化持续时间」→ T0 多一行「+(15-30)% 恶化伤害」
        AffixCatalogEntry blight = ById("legendary.blight.80935301");
        Assert.Equal("额外 #% 恶化持续时间 / #% 恶化伤害", blight.Name);
        Assert.Equal("智慧胸甲 · 恶劫", blight.Category);
        Assert.True(blight.IsExtra);
        Assert.Equal("额外", blight.KindLabel);
        Assert.Equal("额外 -25% 恶化持续时间\n+(15-30)% 恶化伤害", blight.EffectText);
        Assert.Equal("额外 -25% 恶化持续时间", blight.Tiers[1].Text);
        Assert.Equal(new[] { "传奇装备", "智慧胸甲", "恶劫" }, blight.Tags);

        // 页面编号不规整的 T1 / T0 配对（恶劫 89035311 → 80935310）：id 用 T1 的 modifierId，仍可命中
        AffixCatalogEntry deterioration = ById("legendary.blight.89035311");
        Assert.Equal("敌人每拥有一层恶化，额外 #% 受到的恶化伤害，上限 # 层", deterioration.Name);
        Assert.Equal("敌人每拥有一层恶化，额外 +(12-15)% 受到的恶化伤害，上限 8 层", deterioration.EffectText);
        Assert.Equal("敌人每拥有一层恶化，额外 +(8-10)% 受到的恶化伤害，上限 8 层", deterioration.Tiers[1].Text);
        Assert.True(deterioration.IsExtra);

        // 侵蚀后文案改写：戒指「污秽祝祷」第 1 条 T1「+1 灵动祝福层数上限」→ T0 多一行「额外 +10% 伤害」；同名 3 个形态都是「戒指 · 污秽祝祷」
        AffixCatalogEntry agility = ById("legendary.unholy-prayer.54526501");
        Assert.Equal("# 灵动祝福层数上限 / 额外 #% 伤害", agility.Name);
        Assert.Equal("戒指 · 污秽祝祷", agility.Category);
        Assert.Equal("+1 灵动祝福层数上限\n额外 +10% 伤害", agility.EffectText);
        Assert.Equal("+1 灵动祝福层数上限", agility.Tiers[1].Text);
        Assert.True(agility.IsExtra);
        Assert.Equal(6, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.Category == "戒指 · 污秽祝祷"));
        Assert.Equal(2, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.Id.StartsWith("legendary.unholy-prayer-2.", StringComparison.Ordinal)));
        Assert.Equal(2, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.Id.StartsWith("legendary.unholy-prayer-3.", StringComparison.Ordinal)));

        // 纯文本词缀（两档都没有数值项）：海妖面甲「免疫冰结」→「免疫冰封」
        AffixCatalogEntry immune = ById("legendary.siren-faceguard.51421351");
        Assert.Equal("免疫冰封", immune.Name);
        Assert.Equal("免疫冰封", immune.EffectText);
        Assert.Equal("免疫冰结", immune.Tiers[1].Text);
        Assert.Equal("智慧头部 · 海妖面甲", immune.Category);
        Assert.False(immune.IsExtra);

        // 只有 T1 档带「额外」写法（侵蚀后文案改掉）：仍标记为额外词条
        AffixCatalogEntry severed = ById("legendary.severed-wrist.51320161");
        Assert.True(severed.IsExtra);
        Assert.StartsWith("[合力]", severed.EffectText);
        Assert.Equal("额外 +(20-35)% 主手武器伤害", severed.Tiers[1].Text);

        // 额外标记总数：固定传奇词缀 220 条 + 候选传奇词缀 46 条（T0 / T1 任一档含「额外 +N / 额外 N%」写法）
        Assert.Equal(220, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && !e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag) && e.IsExtra));
        Assert.Equal(46, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag) && e.IsExtra));
        Assert.Equal(266, All.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel && e.IsExtra));
        Assert.False(ById("legendary.silent-aria.51341081").IsExtra);   // 暴击无法造成额外伤害
        Assert.False(ById("legendary.malevolent-hand.52431641").IsExtra); // 你可以施加 1 个额外诅咒
    }

    [Fact]
    public void Filter_ByLegendaryKeywords_MatchesLibraryTypeItemNameAndTier()
    {
        // 词缀库名「传奇装备」：全部 1670 条（固定词缀 1437 + 占位文本候选词缀 233）
        IReadOnlyList<AffixCatalogEntry> legendary = AffixCatalogBuilder.Filter(All, "传奇装备");
        Assert.Equal(Legendary.AffixCount + Legendary.ChoiceAffixCount, legendary.Count);
        Assert.Equal(1670, legendary.Count);
        Assert.Equal(1437, legendary.Count(e => !e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)));
        Assert.Equal(233, legendary.Count(e => e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)));
        Assert.All(legendary, e => Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, e.Library));

        // 装备类型名：「传奇装备 匕首」22 条（匕首 4 件传奇装备的全部词缀）；「传奇装备 法杖」33 条；「力量盾牌 传奇装备」22 条
        IReadOnlyList<AffixCatalogEntry> dagger = AffixCatalogBuilder.Filter(All, "传奇装备 匕首");
        Assert.Equal(22, dagger.Count);
        Assert.All(dagger, e =>
        {
            Assert.Equal(AffixCatalogBuilder.LegendaryLibraryLabel, e.Library);
            Assert.StartsWith("匕首 · ", e.Category);
        });
        Assert.Equal(33, AffixCatalogBuilder.Filter(All, "传奇装备 法杖").Count);
        Assert.Equal(22, AffixCatalogBuilder.Filter(All, "力量盾牌 传奇装备").Count);
        Assert.All(AffixCatalogBuilder.Filter(All, "力量盾牌 传奇装备"), e => Assert.StartsWith("力量盾牌 · ", e.Category));

        // 传奇装备名：求告匕首 5 条；「匕首 求告匕首」5 条；污秽祝祷 6 条（3 个形态 × 2 条）；「传奇装备 求告匕首」5 条
        Assert.Equal(5, AffixCatalogBuilder.Filter(All, "求告匕首").Count);
        IReadOnlyList<AffixCatalogEntry> imploration = AffixCatalogBuilder.Filter(All, "匕首 求告匕首");
        Assert.Equal(5, imploration.Count);
        Assert.Equal(
            new[]
            {
                "legendary.imploration-dagger.51280411", "legendary.imploration-dagger.51280421", "legendary.imploration-dagger.51280431",
                "legendary.imploration-dagger.51280441", "legendary.imploration-dagger.51280451",
            },
            imploration.Select(e => e.Id));
        Assert.All(imploration, e => Assert.Equal("匕首 · 求告匕首", e.Category));
        Assert.Equal(6, AffixCatalogBuilder.Filter(All, "污秽祝祷").Count);
        Assert.Equal(5, AffixCatalogBuilder.Filter(All, "传奇装备 求告匕首").Count);
        Assert.Equal(5, AffixCatalogBuilder.Filter(All, "legendary.imploration-dagger").Count);

        // 档位文本命中：T0 侵蚀（侵蚀词缀）命中全部 1670 条传奇装备词缀（固定 + 候选）
        Assert.Equal(1670, AffixCatalogBuilder.Filter(All, "传奇装备 T0 侵蚀").Count);
        Assert.Equal(1670, AffixCatalogBuilder.Filter(All, "侵蚀 传奇装备").Count);
        Assert.Equal(1670, AffixCatalogBuilder.Filter(All, "2 档 传奇装备").Count);

        // 效果文本（侵蚀档 T0）命中：「传奇装备 魔灵之源」命中智慧鞋子「森罗行迹」的固定词缀 1 条 + 3 行占位文本的候选池 10 条 = 11 条
        IReadOnlyList<AffixCatalogEntry> wraith = AffixCatalogBuilder.Filter(All, "传奇装备 魔灵之源");
        Assert.Equal(11, wraith.Count);
        AffixCatalogEntry verdant = Assert.Single(wraith, e => e.Id == "legendary.verdant-steps.514439111");
        Assert.Equal("智慧鞋子 · 森罗行迹", verdant.Category);
        Assert.Equal("自身每受 1 个魔灵之源影响，+(12-15)% 移动速度", verdant.EffectText);
        Assert.Equal("自身每受 1 个魔灵之源影响，+(10-12)% 移动速度", verdant.Tiers[1].Text);
        Assert.Equal(10, wraith.Count(e => e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)));
        Assert.All(wraith.Where(e => e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)),
            e => Assert.Equal("智慧鞋子 · 森罗行迹", e.Category));
        // 效果文本 / 标签命中（含占位文本标签）：额外 292 条、暴击 91 条、最大生命 144 条
        Assert.Equal(292, AffixCatalogBuilder.Filter(All, "传奇装备 额外").Count);
        Assert.Equal(91, AffixCatalogBuilder.Filter(All, "传奇装备 暴击").Count);
        Assert.Equal(144, AffixCatalogBuilder.Filter(All, "传奇装备 最大生命").Count);

        // 按占位文本标签搜索：随机一条传奇词缀 = 幻造奇美拉 65 条候选；五芒星盘 = 10 条候选
        IReadOnlyList<AffixCatalogEntry> chimeraPool = AffixCatalogBuilder.Filter(All, "随机一条传奇词缀");
        Assert.Equal(65, chimeraPool.Count);
        Assert.All(chimeraPool, e => Assert.Equal("力量鞋子 · 幻造奇美拉", e.Category));
        Assert.Equal(10, AffixCatalogBuilder.Filter(All, "五芒星盘").Count);
        Assert.Equal(233, AffixCatalogBuilder.Filter(All, "随机词缀").Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel));

        // 「侵蚀」会同时命中装备词缀库的「侵蚀基底」（352 条）、项链基础词缀「邪恶侵蚀诅咒」（1 条）、
        // 追忆复苏词缀「[甜痛] 拥有 20 级精密 侵蚀贯注增益」（1 条）、传奇装备固定 + 候选词缀 1670 条
        // 与技能库满级文本含「侵蚀」的 15 条技能
        IReadOnlyList<AffixCatalogEntry> corrosion = AffixCatalogBuilder.Filter(All, "侵蚀");
        Assert.Equal(1670 + 353 + 1 + 15, corrosion.Count);
        Assert.Equal(1670, corrosion.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel));
        Assert.Equal(352 + 1, corrosion.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel));
        Assert.Equal(1, corrosion.Count(e => e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel));
        Assert.Equal(15, corrosion.Count(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel));
        Assert.All(corrosion, e => Assert.True(
            e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            || e.Library == AffixCatalogBuilder.EquipmentLibraryLabel
            || e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel
            || e.Library == AffixCatalogBuilder.SkillLibraryLabel));
    }

    [Fact]
    public void Build_MapsTowerSequenceAffixFields()
    {
        // 中阶序列 1|2|6 · 单手武器：来源 = 适用武器类型；词缀 = 文本模板；档位 = 序列名；展开面板 = 序列信息
        AffixCatalogEntry claw = ById("tower-sequence.mid-1-2-6.160401001");
        Assert.Equal("额外 #% 主手武器伤害", claw.Name);
        Assert.Equal(AffixCatalogBuilder.TowerSequenceLibraryLabel, claw.Library);
        Assert.Equal("爪 / 手杖 / 单手锤 / 单手剑 / 单手斧 / 匕首 / 手枪", claw.Category);
        Assert.True(claw.IsExtra);
        Assert.Equal("额外", claw.KindLabel);
        Assert.Equal("额外 +8% 主手武器伤害", claw.EffectText);
        Assert.Equal("中阶序列 1|2|6", claw.TierText);
        Assert.Equal(
            new[] { "高塔序列", "中阶序列 1|2|6", "爪", "手杖", "单手锤", "单手剑", "单手斧", "匕首", "手枪" },
            claw.Tags);
        Assert.Equal(new[] { "序列", "芯片", "适用武器" }, claw.Tiers.Select(t => t.Label));
        Assert.Equal("中阶序列 1|2|6", claw.Tiers[0].Text);
        Assert.Equal("1 · 2 · 6", claw.Tiers[1].Text);
        Assert.Equal("爪 / 手杖 / 单手锤 / 单手剑 / 单手斧 / 匕首 / 手枪", claw.Tiers[2].Text);
        Assert.Equal(AffixCatalogBuilder.TowerSequenceTierPanelTitle, claw.TierPanelTitle);
        Assert.Equal("序列信息", claw.TierPanelTitle);
        Assert.NotEqual(AffixCatalogBuilder.DefaultTierPanelTitle, claw.TierPanelTitle);

        // 高阶序列 4|4|5|6 · 法杖：多行效果（效果列保留 \n）；芯片 4 · 4 · 5 · 6
        AffixCatalogEntry staff = ById("tower-sequence.high-4-4-5-6.160546032");
        Assert.Equal("额外 #% 伤害 / 额外 #% 施法速度", staff.Name);
        Assert.Equal("法杖", staff.Category);
        Assert.Equal("额外 +35% 伤害\n额外 -10% 施法速度", staff.EffectText);
        Assert.Equal("高阶序列 4|4|5|6", staff.TierText);
        Assert.True(staff.IsExtra);
        Assert.Equal("4 · 4 · 5 · 6", staff.Tiers[1].Text);
        Assert.Equal("法杖", staff.Tiers[2].Text);
        Assert.Equal(new[] { "高塔序列", "高阶序列 4|4|5|6", "法杖" }, staff.Tags);

        // 纯文本词条：高阶序列 3|3|6|7 · 盾牌「免疫控制类状态」→ 普通词条
        AffixCatalogEntry immune = ById("tower-sequence.high-3-3-6-7.160583080");
        Assert.Equal("免疫控制类状态", immune.Name);
        Assert.Equal("力量盾牌 / 敏捷盾牌 / 智慧盾牌", immune.Category);
        Assert.False(immune.IsExtra);
        Assert.Equal("普通", immune.KindLabel);
        Assert.Equal("免疫控制类状态", immune.EffectText);
        Assert.Equal("高阶序列 3|3|6|7", immune.TierText);
        Assert.Equal("3 · 3 · 6 · 7", immune.Tiers[1].Text);
        Assert.Equal("力量盾牌 / 敏捷盾牌 / 智慧盾牌", immune.Tiers[2].Text);

        // 所有高塔序列词缀的展开面板都是「序列信息」三段（序列 / 芯片 / 适用武器）
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel), e =>
        {
            Assert.Equal(AffixCatalogBuilder.TowerSequenceTierPanelTitle, e.TierPanelTitle);
            Assert.Equal(new[] { "序列", "芯片", "适用武器" }, e.Tiers.Select(t => t.Label));
            Assert.Equal(e.TierText, e.Tiers[0].Text);
            Assert.Equal(e.Category, e.Tiers[2].Text);
        });
    }

    [Fact]
    public void Build_MapsEquipmentAffixFields()
    {
        // 前缀（多 T 阶）：力量盾牌 初阶前缀「最大生命」，T0+ ~ T7 共 9 档
        AffixCatalogEntry prefix = ById("equipment.str-shield.prefix.104800080");
        Assert.Equal("# 最大生命", prefix.Name);
        Assert.Equal(AffixCatalogBuilder.EquipmentLibraryLabel, prefix.Library);
        Assert.Equal("力量盾牌 · 初阶前缀", prefix.Category);
        Assert.False(prefix.IsExtra);
        Assert.Equal("+(494-558) 最大生命", prefix.EffectText);
        Assert.Equal("9 档（T0+ 最好）", prefix.TierText);
        Assert.Equal(new[] { "装备", "力量盾牌", "初阶词缀" }, prefix.Tags);
        Assert.Equal(new[] { "T0+", "T0", "T1", "T2", "T3", "T4", "T5", "T6", "T7" }, prefix.Tiers.Select(t => t.Label));
        Assert.Equal("+(494-558) 最大生命", prefix.Tiers[0].Text);
        Assert.Equal("+(232-330) 最大生命", prefix.Tiers[2].Text);
        Assert.Equal("+(51-66) 最大生命", prefix.Tiers[^1].Text);
        Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, prefix.TierPanelTitle);

        // 百分比前缀 + 档位数不足 9 档：力量盾牌 初阶前缀「攻击与法术格挡率」（T0+ ~ T3）
        AffixCatalogEntry block = ById("equipment.str-shield.prefix.105800280");
        Assert.Equal("#% 攻击与法术格挡率", block.Name);
        Assert.Equal("力量盾牌 · 初阶前缀", block.Category);
        Assert.Equal("+(29-32)% 攻击与法术格挡率", block.EffectText);
        Assert.Equal("5 档（T0+ 最好）", block.TierText);
        Assert.Equal(new[] { "T0+", "T0", "T1", "T2", "T3" }, block.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "装备", "力量盾牌", "初阶词缀" }, block.Tags);

        // 后缀（至臻词缀）：力量盾牌 至臻后缀「异常伤害加深」，4 档
        AffixCatalogEntry suffix = ById("equipment.str-shield.suffix.140800680");
        Assert.Equal("#% 异常伤害加深", suffix.Name);
        Assert.Equal("力量盾牌 · 至臻后缀", suffix.Category);
        Assert.Equal("+(78-85)% 异常伤害加深", suffix.EffectText);
        Assert.Equal("4 档（T0+ 最好）", suffix.TierText);
        Assert.Equal(new[] { "装备", "力量盾牌", "至臻词缀" }, suffix.Tags);

        // 基础词缀（单档 T2）：力量盾牌 基础词缀「最大生命」
        AffixCatalogEntry baseAffix = ById("equipment.str-shield.base.1508000");
        Assert.Equal("# 最大生命", baseAffix.Name);
        Assert.Equal("力量盾牌 · 基础词缀", baseAffix.Category);
        Assert.Equal("+(54-74) 最大生命", baseAffix.EffectText);
        Assert.Equal("单档（T2）", baseAffix.TierText);
        Assert.Equal(new[] { "装备", "力量盾牌", "基础词缀" }, baseAffix.Tags);
        AffixCatalogTier baseTier = Assert.Single(baseAffix.Tiers);
        Assert.Equal("T2", baseTier.Label);
        Assert.Equal("+(54-74) 最大生命", baseTier.Text);

        // 侵蚀基底（单档 T0）：力量盾牌 侵蚀基底「火焰抗性上限」
        AffixCatalogEntry corrosion = ById("equipment.str-shield.corrosion.60068001");
        Assert.Equal("#% 火焰抗性上限", corrosion.Name);
        Assert.Equal("力量盾牌 · 侵蚀基底", corrosion.Category);
        Assert.Equal("+(1-2)% 火焰抗性上限", corrosion.EffectText);
        Assert.Equal("单档（T0）", corrosion.TierText);
        Assert.Equal(new[] { "装备", "力量盾牌", "侵蚀基底" }, corrosion.Tags);
        AffixCatalogTier corrosionTier = Assert.Single(corrosion.Tiers);
        Assert.Equal("T0", corrosionTier.Label);
        Assert.Equal("+(1-2)% 火焰抗性上限", corrosionTier.Text);

        // 没有 T0+ 的词缀（力量手套 初阶前缀「最大魔力」只有 T0 ~ T7）：最好档为 T0
        AffixCatalogEntry noBest = ById("equipment.str-gloves.prefix.140722900");
        Assert.Equal("8 档（T0 最好）", noBest.TierText);
        Assert.Equal(new[] { "T0", "T1", "T2", "T3", "T4", "T5", "T6", "T7" }, noBest.Tiers.Select(t => t.Label));
        Assert.Equal("+(121-156) 最大魔力", noBest.EffectText);

        // 额外词条写法：额外 +(45-50)% 创伤伤害 → IsExtra；普通「额外」用法不算
        AffixCatalogEntry extraPrefix = ById("equipment.claw.prefix.140012080");
        Assert.Equal("额外 #% 创伤伤害", extraPrefix.Name);
        Assert.True(extraPrefix.IsExtra);
        Assert.Equal("额外", extraPrefix.KindLabel);
        Assert.Equal("爪 · 至臻前缀", extraPrefix.Category);
        Assert.True(ById("equipment.claw.base.1500111").IsExtra);           // 额外 +(6-8)% 攻击伤害
        Assert.False(ById("equipment.dagger.corrosion.60060807").IsExtra); // (5-8)% 几率额外造成 1 层凋零
        Assert.False(ById("equipment.dex-helmet.base.1507121").IsExtra);   // 对法术伤害，闪避值不再默认额外降低
        Assert.Equal(146, All.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel && e.IsExtra));
    }

    [Fact]
    public void Build_MapsTalentAffixFields()
    {
        // 天赋树节点（多行效果）：巨力之神 n-2-0
        AffixCatalogEntry node = ById("talent.God_of_Might.n-2-0");
        Assert.Equal("小型天赋", node.Name);
        Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, node.Library);
        Assert.Equal("巨力之神 · 小型天赋", node.Category);
        Assert.False(node.IsExtra);
        Assert.Equal("+10% 攻击暴击值\n+3% 暴击伤害", node.EffectText);
        Assert.Equal("上限 3 点", node.TierText);
        Assert.Equal(new[] { "天赋", "巨力之神", "小型天赋" }, node.Tags);
        Assert.Equal(new[] { "词条 1", "词条 2" }, node.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "+10% 攻击暴击值", "+3% 暴击伤害" }, node.Tiers.Select(t => t.Text));
        Assert.Equal(AffixCatalogBuilder.TalentTierPanelTitle, node.TierPanelTitle);
        Assert.Equal("效果词条", node.TierPanelTitle);
        Assert.NotEqual(AffixCatalogBuilder.DefaultTierPanelTitle, node.TierPanelTitle);

        // 单行效果：巨力之神 n-0-2 → 单条效果标「效果」
        AffixCatalogEntry single = ById("talent.God_of_Might.n-0-2");
        Assert.Equal("+9% 伤害", single.EffectText);
        Assert.Equal("上限 3 点", single.TierText);
        AffixCatalogTier only = Assert.Single(single.Tiers);
        Assert.Equal("效果", only.Label);
        Assert.Equal("+9% 伤害", only.Text);

        // 传奇中型天赋：上限 1 点；备注行不进入展开的效果词条
        AffixCatalogEntry legendary = ById("talent.God_of_Might.n-5-2");
        Assert.Equal("传奇中型天赋", legendary.Name);
        Assert.Equal("巨力之神 · 传奇中型天赋", legendary.Category);
        Assert.Equal("上限 1 点", legendary.TierText);
        Assert.Equal("+1 坚韧祝福层数上限\n（神格生效上限：1）", legendary.EffectText);
        AffixCatalogTier legendaryTier = Assert.Single(legendary.Tiers);
        Assert.Equal("效果", legendaryTier.Label);
        Assert.Equal("+1 坚韧祝福层数上限", legendaryTier.Text);

        // 核心天赋：名称 = 核心专名，档位 = N 点核心
        AffixCatalogEntry core = ById("talent.God_of_Might.c-12-0");
        Assert.Equal("淘汰", core.Name);
        Assert.Equal("巨力之神 · 核心天赋", core.Category);
        Assert.Equal("12 点核心", core.TierText);
        Assert.False(core.IsExtra);
        Assert.Equal("攻击击中时，淘汰生命值低于 18% 的敌人\n（神格生效上限：1）", core.EffectText);
        AffixCatalogTier coreTier = Assert.Single(core.Tiers);
        Assert.Equal("效果", coreTier.Label);
        Assert.Equal("攻击击中时，淘汰生命值低于 18% 的敌人", coreTier.Text);

        // 核心天赋（多行 + 额外词条）：势大力沉
        AffixCatalogEntry heavy = ById("talent.God_of_Might.c-24-0");
        Assert.Equal("势大力沉", heavy.Name);
        Assert.Equal("24 点核心", heavy.TierText);
        Assert.True(heavy.IsExtra);
        Assert.Equal("额外", heavy.KindLabel);
        Assert.Equal(new[] { "词条 1", "词条 2", "词条 3" }, heavy.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "-10% 攻击速度", "额外 +30% 攻击伤害", "额外 +30% 攻击造成的异常伤害" }, heavy.Tiers.Select(t => t.Text));

        // 追忆词缀的展开面板标题保持「档位数值（由好到差）」
        Assert.Equal(AffixCatalogBuilder.DefaultTierPanelTitle, ById("memory.origin.base.strength").TierPanelTitle);
    }

    [Fact]
    public void Build_OrdersMemoryAffixesByMemoryThenSlot()
    {
        // 前 78 条为本源的追忆（基础 5 → 固有 37 → 随机 36），随后守己、奋进
        Assert.All(All.Take(78), e => Assert.StartsWith("本源的追忆 · ", e.Category));
        Assert.All(All.Skip(78).Take(78), e => Assert.StartsWith("守己的追忆 · ", e.Category));
        Assert.All(All.Skip(156).Take(78), e => Assert.StartsWith("奋进的追忆 · ", e.Category));
    }

    [Fact]
    public void Build_MapsMemoryAffixFields()
    {
        // 基础词缀：3 档（至臻 / 卓越 / 稀有），至臻最好，效果取最好档文本
        MemoryAffixDefinition strength = Db[MemoryKind.Origin].PoolOf(MemoryAffixSlot.Base).First(a => a.Name == "力量");
        AffixCatalogEntry baseEntry = ById("memory.origin.base.strength");
        Assert.Equal("力量", baseEntry.Name);
        Assert.Equal(AffixCatalogBuilder.MemoryLibraryLabel, baseEntry.Library);
        Assert.Equal("本源的追忆 · 基础词条", baseEntry.Category);
        Assert.False(baseEntry.IsExtra);
        Assert.Equal(strength.TextAt(0), baseEntry.EffectText);
        Assert.Equal("3 档（至臻 最好）", baseEntry.TierText);
        Assert.Equal(new[] { "追忆", "本源的追忆", "基础词条" }, baseEntry.Tags);

        // 固有词缀：3 档（T1~T3）；随机词缀：4 档（T0~T3）
        MemoryAffixDefinition inherent = Db[MemoryKind.Origin].PoolOf(MemoryAffixSlot.Inherent).First(a => a.Name == "暴击伤害");
        AffixCatalogEntry inherentEntry = ById(inherent.Id);
        Assert.Equal("本源的追忆 · 固有词条", inherentEntry.Category);
        Assert.Equal(inherent.TextAt(0), inherentEntry.EffectText);
        Assert.Equal($"{inherent.TierCount} 档（1 最好）", inherentEntry.TierText);
        Assert.Equal(3, inherent.TierCount);

        MemoryAffixDefinition random = Db[MemoryKind.Progress].PoolOf(MemoryAffixSlot.Random).First(a => a.Name == "攻击与施法速度");
        AffixCatalogEntry randomEntry = ById(random.Id);
        Assert.Equal("奋进的追忆 · 随机词条", randomEntry.Category);
        Assert.Equal(random.TextAt(0), randomEntry.EffectText);
        Assert.Equal("4 档（0 最好）", randomEntry.TierText);
        Assert.All(Db.Affixes.All.Where(a => a.Slot == MemoryAffixSlot.Random), a => Assert.Equal(4, a.TierCount));
    }

    [Fact]
    public void Build_ExcludesUnsourcedGeneralSeedAffixes()
    {
        // AffixSeedData 中的 13 条占位示例词条没有真实来源（特性 / 装备 / 天赋 / 契灵 / 神格），不得出现在词缀库页
        AffixLibrary seed = AffixLibrary.CreateWithSeedData();
        Assert.Equal(13, seed.Count);
        Assert.DoesNotContain(All, e => seed.All.Any(s => s.Id == e.Id));
        Assert.Empty(AffixCatalogBuilder.Filter(All, "通用词条"));
        Assert.Equal(0, All.Count(e => e.TierText == "5 阶（t0+ 最好）"));
    }

    [Fact]
    public void Filter_EmptyQuery_ReturnsAllEntries()
    {
        Assert.Equal(All.Count, AffixCatalogBuilder.Filter(All, null).Count);
        Assert.Equal(All.Count, AffixCatalogBuilder.Filter(All, string.Empty).Count);
        Assert.Equal(All.Count, AffixCatalogBuilder.Filter(All, "   ").Count);
    }

    [Fact]
    public void Filter_ByKeyword_MatchesNameEffectCategoryIdAndTags()
    {
        // 名称 + 效果文本命中
        IReadOnlyList<AffixCatalogEntry> critDamage = AffixCatalogBuilder.Filter(All, "暴击伤害");
        Assert.Contains(critDamage, e => e.Id == "memory.origin.inherent.crit-damage");
        Assert.Contains(critDamage, e => e.Name == "冰冷技能暴击伤害");
        Assert.All(critDamage, e => Assert.Contains("暴击伤害", e.SearchText));
        Assert.DoesNotContain(critDamage, e => e.Id == "memory.origin.base.strength");

        // 来源（标签）命中：本源的追忆 5 + 37 + 36 = 78 条
        IReadOnlyList<AffixCatalogEntry> origin = AffixCatalogBuilder.Filter(All, "本源的追忆");
        Assert.Equal(78, origin.Count);
        Assert.All(origin, e => Assert.StartsWith("本源的追忆 · ", e.Category));

        // 档位文本命中（不区分大小写）：t0+ 命中装备词缀库中最好档为 T0+ 的 1396 条
        IReadOnlyList<AffixCatalogEntry> t0Plus = AffixCatalogBuilder.Filter(All, "t0+");
        Assert.Equal(1396, t0Plus.Count);
        Assert.All(t0Plus, e => Assert.Equal(AffixCatalogBuilder.EquipmentLibraryLabel, e.Library));

        // 已删除无来源的通用词条库
        Assert.Empty(AffixCatalogBuilder.Filter(All, "通用词条"));
    }

    [Fact]
    public void Filter_ByEquipmentKeywords_MatchesLibraryEquipmentKindAndName()
    {
        // 词缀库名「装备词缀」：全部 2534 条装备词缀（前缀 713 / 后缀 684 / 基础词缀 785 / 侵蚀基底 352）
        IReadOnlyList<AffixCatalogEntry> equipment = AffixCatalogBuilder.Filter(All, "装备词缀");
        Assert.Equal(EquipmentAffixes.AffixCount, equipment.Count);
        Assert.Equal(2534, equipment.Count);
        Assert.All(equipment, e => Assert.Equal(AffixCatalogBuilder.EquipmentLibraryLabel, e.Library));

        // 装备类型名：力量盾牌 装备词缀 13 + 20 + 17 + 9 = 59 条 + 高塔序列词缀（适用武器含力量盾牌）17 条 + 传奇装备词缀（力量盾牌 4 件）22 条 = 98 条
        IReadOnlyList<AffixCatalogEntry> shield = AffixCatalogBuilder.Filter(All, "力量盾牌");
        Assert.Equal(59 + 17 + 22, shield.Count);
        IReadOnlyList<AffixCatalogEntry> shieldEquipment = shield.Where(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel).ToList();
        Assert.Equal(59, shieldEquipment.Count);
        Assert.All(shieldEquipment, e => Assert.StartsWith("力量盾牌 · ", e.Category));
        Assert.Equal(17, shield.Count(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel));
        Assert.Equal(22, shield.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel));

        // 类型标签（与 tlidb Craft 页类型列一致）：初阶前缀 263 / 进阶前缀 224 / 至臻前缀 226；初阶后缀 257 / 进阶后缀 231 / 至臻后缀 196
        Assert.Equal(263, AffixCatalogBuilder.Filter(All, "初阶前缀").Count);
        Assert.Equal(224, AffixCatalogBuilder.Filter(All, "进阶前缀").Count);
        Assert.Equal(226, AffixCatalogBuilder.Filter(All, "至臻前缀").Count);
        Assert.Equal(257, AffixCatalogBuilder.Filter(All, "初阶后缀").Count);
        Assert.Equal(231, AffixCatalogBuilder.Filter(All, "进阶后缀").Count);
        Assert.Equal(196, AffixCatalogBuilder.Filter(All, "至臻后缀").Count);
        Assert.Equal(713, AffixCatalogBuilder.Filter(All, "前缀").Count);
        // 「后缀」除装备词缀库的 684 条外，还命中传奇装备 力量手套「原初灾烬」的「将 2 条前/后缀提升 1 阶」
        IReadOnlyList<AffixCatalogEntry> suffixes = AffixCatalogBuilder.Filter(All, "后缀");
        Assert.Equal(684 + 1, suffixes.Count);
        Assert.Equal(684, suffixes.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel));
        AffixCatalogEntry suffixLegendary = Assert.Single(suffixes, e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel);
        Assert.Equal("legendary.first-aember.51435851", suffixLegendary.Id);

        // 词缀库（标签）：初阶词缀 520 / 进阶词缀 455 / 至臻词缀 422
        Assert.Equal(520, AffixCatalogBuilder.Filter(All, "初阶词缀").Count);
        Assert.Equal(455, AffixCatalogBuilder.Filter(All, "进阶词缀").Count);
        Assert.Equal(422, AffixCatalogBuilder.Filter(All, "至臻词缀").Count);

        // 基础词缀 785 / 侵蚀基底 352（另：传奇装备 力量手套「原初灾烬」固定词缀 1 条 + 前人未抵之境「随机一条项链灾烬基础词缀」7 条候选标签 + 神格棱镜基础词缀 33 条）
        IReadOnlyList<AffixCatalogEntry> baseAffixes = AffixCatalogBuilder.Filter(All, "基础词缀");
        Assert.Equal(785 + 1 + 7 + 33, baseAffixes.Count);
        Assert.Equal(785, baseAffixes.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel));
        Assert.Equal(33, baseAffixes.Count(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel));
        Assert.All(baseAffixes.Where(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel), e => Assert.Equal(AffixCatalogBuilder.PrismBaseCategory, e.Category));
        Assert.All(baseAffixes.Where(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel), e => Assert.EndsWith("基础词缀", e.Category));
        Assert.Equal(8, baseAffixes.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel));
        AffixCatalogEntry baseLegendary = Assert.Single(baseAffixes, e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && !e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag));
        Assert.Equal("legendary.first-aember.51435821", baseLegendary.Id);
        Assert.All(baseAffixes.Where(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel
            && e.Tags.Contains(AffixCatalogBuilder.LegendaryChoicePoolTag)), e =>
        {
            Assert.Equal("项链 · 前人未抵之境", e.Category);
            Assert.Contains("<随机一条项链灾烬基础词缀>", e.Tags);
        });
        Assert.Equal(352, AffixCatalogBuilder.Filter(All, "侵蚀基底").Count);

        // 多关键词组合：装备类型 + 类别 + 效果词（初阶前缀「最大生命」与进阶前缀「#% 最大生命」各 1 条）
        IReadOnlyList<AffixCatalogEntry> shieldPrefixLife = AffixCatalogBuilder.Filter(All, "力量盾牌 前缀 最大生命");
        Assert.Equal(2, shieldPrefixLife.Count);
        Assert.Equal(
            new[] { "equipment.str-shield.prefix.104800080", "equipment.str-shield.prefix.104820380" },
            shieldPrefixLife.Select(e => e.Id));
        Assert.All(shieldPrefixLife, e =>
        {
            Assert.Equal(AffixCatalogBuilder.EquipmentLibraryLabel, e.Library);
            Assert.StartsWith("力量盾牌 · ", e.Category);
            Assert.Contains("前缀", e.Category);
            Assert.Contains("最大生命", e.SearchText);
        });

        // 「装备」命中装备词缀库，但不会命中追忆词缀
        IReadOnlyList<AffixCatalogEntry> equipKeyword = AffixCatalogBuilder.Filter(All, "装备");
        Assert.Contains(equipKeyword, e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel);
        Assert.DoesNotContain(equipKeyword, e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel);
    }

    [Fact]
    public void Filter_ByTowerSequenceKeywords_MatchesLibrarySequenceAndWeaponType()
    {
        // 词缀库名「高塔序列」：全部 111 条武器高塔序列词缀
        IReadOnlyList<AffixCatalogEntry> tower = AffixCatalogBuilder.Filter(All, "高塔序列");
        Assert.Equal(TowerSequences.AffixCount, tower.Count);
        Assert.Equal(111, tower.Count);
        Assert.All(tower, e => Assert.Equal(AffixCatalogBuilder.TowerSequenceLibraryLabel, e.Library));

        // 等阶：中阶序列 51 条 / 高阶序列 60 条
        Assert.Equal(51, AffixCatalogBuilder.Filter(All, "中阶序列").Count);
        Assert.Equal(60, AffixCatalogBuilder.Filter(All, "高阶序列").Count);
        Assert.All(AffixCatalogBuilder.Filter(All, "高阶序列"),
            e => Assert.Equal(AffixCatalogBuilder.TowerSequenceLibraryLabel, e.Library));

        // 序列（芯片颜色组合）：1|2|6 共 7 条（中阶序列 1|2|6 在各武器类型上的词缀）
        IReadOnlyList<AffixCatalogEntry> seq126 = AffixCatalogBuilder.Filter(All, "1|2|6");
        Assert.Equal(7, seq126.Count);
        Assert.All(seq126, e =>
        {
            Assert.Equal(AffixCatalogBuilder.TowerSequenceLibraryLabel, e.Library);
            Assert.Equal("中阶序列 1|2|6", e.TierText);
        });

        // 适用武器类型（来源列 / 标签）：法杖 18 条（其中 10 条中阶 + 8 条高阶）；「高塔序列 法杖」多关键词组合 18 条
        IReadOnlyList<AffixCatalogEntry> staff = AffixCatalogBuilder.Filter(All, "法杖");
        Assert.Equal(18, staff.Count(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel));
        Assert.Equal(18, AffixCatalogBuilder.Filter(All, "高塔序列 法杖").Count);
        Assert.All(AffixCatalogBuilder.Filter(All, "高塔序列 法杖"), e => Assert.Contains("法杖", e.Category));

        // 效果文本命中：主手武器伤害（高塔序列里 3 条：中阶 1|2|6 单手 +8% / 双手 +16%、高阶 1|3|5|7 双手 +60%）
        IReadOnlyList<AffixCatalogEntry> mainHand = AffixCatalogBuilder.Filter(All, "主手武器伤害")
            .Where(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel).ToList();
        Assert.Equal(3, mainHand.Count);
        Assert.Equal(
            new[]
            {
                "tower-sequence.mid-1-2-6.160401001",
                "tower-sequence.mid-1-2-6.160411009",
                "tower-sequence.high-1-3-5-7.160517010",
            },
            mainHand.Select(e => e.Id));
    }

    [Fact]
    public void Filter_ByTalentKeywords_MatchesLibraryBoardKindAndCoreName()
    {
        // 词缀库名「天赋词缀」：全部 1014 条天赋词缀
        IReadOnlyList<AffixCatalogEntry> talent = AffixCatalogBuilder.Filter(All, "天赋词缀");
        Assert.Equal(Talent.Count, talent.Count);
        Assert.All(talent, e => Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library));

        // 「天赋」命中全部 1014 条天赋词缀 + 神格棱镜词缀里含「天赋」字样的 191 条（范围词缀与诡幻 +75% 基础词缀不含）
        IReadOnlyList<AffixCatalogEntry> talentKeyword = AffixCatalogBuilder.Filter(All, "天赋");
        Assert.Equal(Talent.Count, talentKeyword.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(Talent.Count + All.Count(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel
            && e.SearchText.Contains("天赋", StringComparison.Ordinal)), talentKeyword.Count);

        // 天赋板名：巨力之神 26 节点 + 6 核心 = 32 条；另命中传奇候选词缀「巨力之神的悼言」1 条（腰带 · 悼神）
        // + 神格棱镜基础词缀 32 条（替换核心 / 附加效果的适用规则说明含「巨力之神」）
        IReadOnlyList<AffixCatalogEntry> might = AffixCatalogBuilder.Filter(All, "巨力之神");
        Assert.Equal(33 + 32, might.Count);
        Assert.Equal(32, might.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(32, might.Count(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel));
        Assert.All(might.Where(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel), e => Assert.StartsWith("巨力之神 · ", e.Category));
        AffixCatalogEntry mightElegy = Assert.Single(might, e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel);
        Assert.Equal("legendary.pantheons-elegy.52534311", mightElegy.Id);
        Assert.Equal("巨力之神的悼言\n额外 +(15-20)% 技能范围", mightElegy.EffectText);
        Assert.Equal("腰带 · 悼神", mightElegy.Category);
        Assert.Contains("<随机六神的悼言>", mightElegy.Tags);
        Assert.Contains("<随机六神及次级神明的悼言>", mightElegy.Tags);

        // 节点类型：核心天赋 132 条；小型天赋 395 条（「中型天赋」还会命中「传奇中型天赋」，共 487 条）
        // 另：神格棱镜词缀文本 / 说明含「核心天赋」「小型 / 中型天赋」字样，按库动态计入
        Assert.Equal(132, AffixCatalogBuilder.Filter(All, "核心天赋").Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(132 + All.Count(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel && e.SearchText.Contains("核心天赋", StringComparison.Ordinal)),
            AffixCatalogBuilder.Filter(All, "核心天赋").Count);
        Assert.Equal(395, AffixCatalogBuilder.Filter(All, "小型天赋").Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(285 + 202, AffixCatalogBuilder.Filter(All, "中型天赋").Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));

        // 核心天赋名：淘汰（巨力之神 c-12-0 与游侠 n-3-3 两条天赋词缀；另有 8 条装备词缀文本含「淘汰」）
        IReadOnlyList<AffixCatalogEntry> eliminate = AffixCatalogBuilder.Filter(All, "淘汰");
        Assert.Equal(2, eliminate.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.Equal(8, eliminate.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel));
        Assert.Contains(eliminate, e => e.Id == "talent.God_of_Might.c-12-0" && e.Name == "淘汰");
        Assert.All(eliminate.Where(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel),
            e => Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library));

        // 多关键词组合：天赋板 + 效果词（巨力之神的悼言不带暴击，不命中）
        IReadOnlyList<AffixCatalogEntry> mightCrit = AffixCatalogBuilder.Filter(All, "巨力之神 暴击");
        Assert.NotEmpty(mightCrit);
        Assert.True(mightCrit.Count < might.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel));
        Assert.All(mightCrit, e =>
        {
            Assert.Equal(AffixCatalogBuilder.TalentLibraryLabel, e.Library);
            Assert.Contains("巨力之神", e.Category);
            Assert.Contains("暴击", e.SearchText);
        });

        // 搜索不受其它词缀库干扰：「本源」只命中追忆词缀，不命中天赋词缀
        Assert.DoesNotContain(AffixCatalogBuilder.Filter(All, "本源"), e => e.Library == AffixCatalogBuilder.TalentLibraryLabel);
    }

    [Fact]
    public void Filter_MultipleTokens_RequiresAllTokens()
    {
        IReadOnlyList<AffixCatalogEntry> result = AffixCatalogBuilder.Filter(All, "本源 暴击");
        Assert.NotEmpty(result);
        Assert.All(result, e =>
        {
            Assert.StartsWith("本源的追忆 · ", e.Category);
            Assert.Contains("暴击", e.SearchText);
        });
        Assert.True(result.Count < All.Count(e => e.Category.StartsWith("本源的追忆 · ", StringComparison.Ordinal)));

        // 去掉多余空格 / 换行符等价
        Assert.Equal(result.Count, AffixCatalogBuilder.Filter(All, "  本源    暴击  ").Count);
    }

    [Fact]
    public void Filter_IsCaseInsensitive_AndReturnsEmptyWhenNothingMatches()
    {
        // id 为小写，查询用大写仍能命中 本源的追忆 基础词条 5 条
        IReadOnlyList<AffixCatalogEntry> ids = AffixCatalogBuilder.Filter(All, "MEMORY.ORIGIN.BASE");
        Assert.Equal(5, ids.Count);
        Assert.All(ids, e => Assert.StartsWith("memory.origin.base.", e.Id));

        Assert.Empty(AffixCatalogBuilder.Filter(All, "不存在的词缀xyz"));
    }

    [Fact]
    public void Build_IncludesEveryTierForEachAffix()
    {
        // 追忆：基础 3 档（至臻 / 卓越 / 稀有）、固有 3 档（T1~T3，单档为 T1）、随机 4 档（T0~T3）
        Assert.All(All, entry =>
        {
            Assert.NotEmpty(entry.Tiers);
            Assert.All(entry.Tiers, tier =>
            {
                Assert.False(string.IsNullOrWhiteSpace(tier.Label));
                Assert.False(string.IsNullOrWhiteSpace(tier.Text));
            });
        });

        AffixCatalogEntry strength = ById("memory.origin.base.strength");
        Assert.Equal(3, strength.Tiers.Count);
        Assert.Equal(new[] { "至臻", "卓越", "稀有" }, strength.Tiers.Select(t => t.Label));
        Assert.Equal(new[] { "+110 力量", "+90 力量", "+70 力量" }, strength.Tiers.Select(t => t.Text));

        MemoryAffixDefinition multiInherent = Db.Affixes.All.First(a => a.Slot == MemoryAffixSlot.Inherent && a.TierCount == 3);
        AffixCatalogEntry inherent = ById(multiInherent.Id);
        Assert.Equal(3, inherent.Tiers.Count);
        Assert.Equal(new[] { "T1", "T2", "T3" }, inherent.Tiers.Select(t => t.Label));
        Assert.Equal(multiInherent.Tiers.Select(t => t.Text), inherent.Tiers.Select(t => t.Text));

        MemoryAffixDefinition singleInherent = Db.Affixes.All.First(a => a.Slot == MemoryAffixSlot.Inherent && a.TierCount == 1);
        Assert.Equal("T1", ById(singleInherent.Id).Tiers.Single().Label);

        AffixCatalogEntry random = ById("memory.origin.random.skill-area");
        Assert.Equal(4, random.Tiers.Count);
        Assert.Equal(new[] { "T0", "T1", "T2", "T3" }, random.Tiers.Select(t => t.Label));
        Assert.Equal("+(39-45)% 技能范围", random.Tiers[0].Text);
    }

    [Fact]
    public void Filter_DoesNotModifySourceList()
    {
        var entries = All.ToList();
        IReadOnlyList<AffixCatalogEntry> filtered = AffixCatalogBuilder.Filter(entries, "装备");
        Assert.NotEmpty(filtered);
        Assert.True(filtered.Count < entries.Count);
        Assert.Equal(All.Count, entries.Count);
    }

    [Fact]
    public void MemoryRevival_ListsAll83AffixesAtEndWithScopeAndLimit()
    {
        const int start = 234 + 1014 + 2534 + 111 + 1437 + 233;
        Assert.Equal(3893 + 1437 + 233, start);
        Assert.Equal(Revival.All.Select(a => $"memory_revival.{a.Id}"), All.Skip(start).Take(Revival.Count).Select(e => e.Id));
        Assert.All(Revival.All.Select((definition, index) => (definition, entry: All[start + index])), pair =>
        {
            Assert.Equal($"memory_revival.{pair.definition.Id}", pair.entry.Id);
            Assert.Equal(AffixCatalogBuilder.MemoryRevivalLibraryLabel, pair.entry.Library);
            Assert.Equal(AffixCatalogBuilder.TalentTierPanelTitle, pair.entry.TierPanelTitle);
            Assert.Contains(MemoryRevivalRules.TargetScope, pair.entry.Tags);
            Assert.Contains(MemoryRevivalRules.ScopeAndLimitNote, pair.entry.Tags);
            Assert.Equal(MemoryRevivalRules.RuleNoteFor(pair.definition), pair.entry.Tiers[^1].Text);
            if (pair.definition.IsHeroSpecific)
            {
                Assert.Contains(MemoryRevivalRules.HeroLimitedNote, pair.entry.Tags);
                Assert.Contains(pair.definition.HeroLimitation, pair.entry.Tags);
                Assert.Contains("生效并使用", pair.entry.Tiers[^1].Text);
            }
            else
            {
                Assert.DoesNotContain(MemoryRevivalRules.HeroLimitedNote, pair.entry.Tags);
            }
        });

        // 追忆复苏之后是技能库（与技能库同顺序），最后一条为触媒技能；再往后是神格棱镜词缀库（199 条，末条为异化核心）
        Assert.Equal(Skills.AllSkills.Select(s => $"skill.{s.Id}"), All.Skip(start + Revival.Count).Take(Skills.AllSkills.Count).Select(e => e.Id));
        Assert.Equal(AffixCatalogBuilder.SkillLibraryLabel, All[start + Revival.Count].Library);
        Assert.Equal(AffixCatalogBuilder.SkillActivationMediumCategory, All[start + Revival.Count + Skills.AllSkills.Count - 1].Category);
        IReadOnlyList<AffixCatalogEntry> prismTail = All.Skip(start + Revival.Count + Skills.AllSkills.Count).ToList();
        Assert.Equal(200, prismTail.Count);
        Assert.All(prismTail, e => Assert.Equal(AffixCatalogBuilder.PrismLibraryLabel, e.Library));
        Assert.Equal(AffixCatalogBuilder.PrismAlteredCategory, prismTail[^1].Category);
        Assert.Equal(1, MemoryRevivalRules.MaxActiveAffixes);
        Assert.Equal(1, MemoryRevivalRules.MaxInstalledRevivedMemories);
        Assert.Equal(36, Revival.RevivalAffixes.Count);
        Assert.Equal(47, Revival.SpecialRandomAffixes.Count);
        Assert.Equal(37, Revival.All.Count(a => a.IsHeroSpecific));
    }

    [Fact]
    public void MemoryRevival_HeroSpecificAndSageAffixesAreSearchable()
    {
        MemoryRevivalAffixDefinition sideEffect = Assert.Single(
            Revival.All, a => a.Name == "万灵药的副作用");
        Assert.Equal("药香师·赛琪|甘草前调", sideEffect.HeroLimitation);
        Assert.Contains("-50% 灵药技能效果", sideEffect.EffectText);

        MemoryRevivalAffixDefinition copybook = Assert.Single(
            Revival.All, a => a.Name == "基础药理学抄本");
        Assert.Equal("药香师·赛琪|甘草前调", copybook.HeroLimitation);
        Assert.Contains("额外 +80% 基础药香瓶附加的药材效果", copybook.EffectText);

        Assert.Equal(2, AffixCatalogBuilder.Filter(All, "药香师·赛琪").Count);
        Assert.Equal(83, AffixCatalogBuilder.Filter(All, "最多只生效一条").Count);
        Assert.Equal(83, AffixCatalogBuilder.Filter(All, MemoryRevivalRules.TargetScope)
            .Count(e => e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel));
    }

    [Fact]
    public void MemoryRevival_HeroLimitedAffixesOnlyUsableByMatchingHeroAndTrait()
    {
        MemoryRevivalAffixDefinition sideEffect = Assert.Single(
            Revival.All, a => a.Name == "万灵药的副作用");
        Assert.True(MemoryRevivalRules.IsUsableBy(sideEffect, "药香师·赛琪", "甘草前调"));
        Assert.False(MemoryRevivalRules.IsUsableBy(sideEffect, "药香师·赛琪", "辛味通窍盐"));
        Assert.False(MemoryRevivalRules.IsUsableBy(sideEffect, "狂人·雷恩", "怒火"));
        Assert.Contains("仅限药香师·赛琪|甘草前调生效并使用", MemoryRevivalRules.RuleNoteFor(sideEffect));

        MemoryRevivalAffixDefinition unrestricted = Assert.Single(
            Revival.All, a => a.Name == "人造月亮：本源");
        Assert.True(MemoryRevivalRules.IsUsableBy(unrestricted, "药香师·赛琪", "甘草前调"));
        Assert.Equal(MemoryRevivalRules.ScopeAndLimitNote, MemoryRevivalRules.RuleNoteFor(unrestricted));

        Assert.Equal(37, AffixCatalogBuilder.Filter(All, MemoryRevivalRules.HeroLimitedNote).Count);
        Assert.Equal(35, Revival.All.Count(a =>
            !MemoryRevivalRules.IsUsableBy(a, "药香师·赛琪", "甘草前调")));
    }

    [Fact]
    public void Build_MapsSkillEntries()
    {
        // 主动技能（有成长表）：专注斩，效果 = 21 级满级文本，档位 = 满级 21 级，展开面板逐行列效果词条
        Skill focusedSlash = Skills.Find("Focused_Slash")!;
        AffixCatalogEntry active = ById("skill.Focused_Slash");
        Assert.Equal("专注斩", active.Name);
        Assert.Equal(AffixCatalogBuilder.SkillLibraryLabel, active.Library);
        Assert.Equal(AffixCatalogBuilder.SkillActiveCategory, active.Category);
        Assert.False(active.IsExtra);
        Assert.Equal(focusedSlash.TextAt(focusedSlash.MaxLevel), active.EffectText);
        Assert.Equal("满级 21 级", active.TierText);
        Assert.Equal(new[] { "技能库", "主动技能" }, active.Tags.Take(2));
        Assert.Contains("主动", active.Tags);
        List<string> activeLines = active.EffectText.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        Assert.Equal(activeLines.Count, active.Tiers.Count);
        Assert.Equal(activeLines, active.Tiers.Select(t => t.Text));
        Assert.All(active.Tiers.Select(t => t.Label), label => Assert.Matches(@"^(效果|词条 \d+)$", label));
        Assert.Equal(AffixCatalogBuilder.SkillTierPanelTitle, active.TierPanelTitle);

        // 主动技能（固定描述）：复仇，档位 = 固定描述，展开面板逐行列效果词条
        Skill vendetta = Skills.Find("Vendetta")!;
        AffixCatalogEntry fixedText = ById("skill.Vendetta");
        Assert.Equal(vendetta.Name, fixedText.Name);
        Assert.Equal(vendetta.SimpleText, fixedText.EffectText);
        Assert.Equal("固定描述", fixedText.TierText);
        Assert.NotEmpty(fixedText.Tiers);
        Assert.All(fixedText.Tiers, t => Assert.False(string.IsNullOrWhiteSpace(t.Text)));

        // 被动技能：狂猛，满级 40 级
        Skill fearless = Skills.Find("Fearless")!;
        AffixCatalogEntry passive = ById("skill.Fearless");
        Assert.Equal("狂猛", passive.Name);
        Assert.Equal(AffixCatalogBuilder.SkillPassiveCategory, passive.Category);
        Assert.Equal(fearless.TextAt(40), passive.EffectText);
        Assert.Equal("满级 40 级", passive.TierText);
        Assert.Contains("被动", passive.Tags);

        // 普通辅助：提高暴击伤害，满级 40 级
        AffixCatalogEntry normalSupport = ById("skill.Critical_Strike_Damage_Increase");
        Assert.Equal(AffixCatalogBuilder.SkillNormalSupportCategory, normalSupport.Category);
        Assert.Equal("满级 40 级", normalSupport.TierText);

        // 华贵辅助：展开面板 = 基础（满级文本）+ Tier 0 → 2，档位 = 3 档（Tier 0 最好）
        Skill magnificent = Skills.AllSkills.First(s => s.IsMagnificentSupport && s.TierTexts.Count == 3);
        AffixCatalogEntry mag = ById($"skill.{magnificent.Id}");
        Assert.Equal(AffixCatalogBuilder.SkillMagnificentSupportCategory, mag.Category);
        Assert.Equal(magnificent.TextAt(magnificent.MaxLevel), mag.EffectText);
        Assert.Equal("3 档（Tier 0 最好）", mag.TierText);
        Assert.Equal(new[] { "基础", "Tier 0", "Tier 1", "Tier 2" }, mag.Tiers.Select(t => t.Label));
        Assert.Equal(mag.EffectText, mag.Tiers[0].Text);
        Assert.Equal(magnificent.TierTextAt(0), mag.Tiers[1].Text);
        Assert.Equal(magnificent.TierTextAt(2), mag.Tiers[^1].Text);

        // 崇高辅助：同样基础 + 三档
        Skill noble = Skills.AllSkills.First(s => s.IsNobleSupport && s.TierTexts.Count == 3);
        AffixCatalogEntry nob = ById($"skill.{noble.Id}");
        Assert.Equal(AffixCatalogBuilder.SkillNobleSupportCategory, nob.Category);
        Assert.Equal("3 档（Tier 0 最好）", nob.TierText);
        Assert.Equal(new[] { "基础", "Tier 0", "Tier 1", "Tier 2" }, nob.Tiers.Select(t => t.Label));
        Assert.Equal(noble.TierTextAt(1), nob.Tiers[2].Text);

        // 触媒：四档（Tier 0 ~ 3）
        Skill medium = Skills.ActivationMediumSkills.First(s => s.HasTierTexts && s.TierTexts.Count == 4);
        AffixCatalogEntry mediumEntry = ById($"skill.{medium.Id}");
        Assert.Equal(AffixCatalogBuilder.SkillActivationMediumCategory, mediumEntry.Category);
        Assert.Equal("4 档（Tier 0 最好）", mediumEntry.TierText);
        Assert.Equal(new[] { "基础", "Tier 0", "Tier 1", "Tier 2", "Tier 3" }, mediumEntry.Tiers.Select(t => t.Label));

        // 触媒（固定描述，无档位）：按固定描述技能处理
        Assert.Equal(2, All.Count(e => e.Category == AffixCatalogBuilder.SkillActivationMediumCategory && e.TierText == "固定描述"));

        // 全部技能条目：ID 与技能库一一对应（skill. 前缀）、效果文本非空、标签以 技能库 + 类别 开头
        Assert.Equal(Skills.AllSkills.Select(s => $"skill.{s.Id}"),
            All.Where(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel).Select(e => e.Id));
        Assert.All(All.Where(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel), e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.EffectText));
            Assert.Equal(AffixCatalogBuilder.SkillLibraryLabel, e.Tags[0]);
            Assert.Equal(e.Category, e.Tags[1]);
            Assert.NotEmpty(e.Tiers);
        });
    }

    [Fact]
    public void Filter_BySkillKeywords_MatchesLibraryCategoryNameAndEffect()
    {
        // 词缀库名「技能库」：全部 766 条
        IReadOnlyList<AffixCatalogEntry> skills = AffixCatalogBuilder.Filter(All, "技能库");
        Assert.Equal(Skills.Count, skills.Count);
        Assert.Equal(766, skills.Count);
        Assert.All(skills, e => Assert.Equal(AffixCatalogBuilder.SkillLibraryLabel, e.Library));

        // 类别计数不走文本过滤（「主动技能」等词大量出现在技能正文中），直接按 Category 统计
        Assert.Equal(214, All.Count(e => e.Category == AffixCatalogBuilder.SkillActiveCategory));
        Assert.Equal(55, All.Count(e => e.Category == AffixCatalogBuilder.SkillPassiveCategory));
        Assert.Equal(155, All.Count(e => e.Category == AffixCatalogBuilder.SkillNormalSupportCategory));
        Assert.Equal(148, All.Count(e => e.Category == AffixCatalogBuilder.SkillMagnificentSupportCategory));
        Assert.Equal(165, All.Count(e => e.Category == AffixCatalogBuilder.SkillNobleSupportCategory));
        Assert.Equal(29, All.Count(e => e.Category == AffixCatalogBuilder.SkillActivationMediumCategory));

        // 技能名：狂猛（被动）、专注斩（主动）、蹈火（崇高燃烧射击）
        Assert.Contains(AffixCatalogBuilder.Filter(All, "狂猛"), e => e.Id == "skill.Fearless");
        Assert.Contains(AffixCatalogBuilder.Filter(All, "专注斩"), e => e.Id == "skill.Focused_Slash");
        Assert.Contains(AffixCatalogBuilder.Filter(All, "蹈火"), e => e.Id == "skill.Burning_Shot_Through_Fire_Noble");

        // 库名 + 技能名组合：命中专注斩本体与引用它的相关变体，至少包含本体
        IReadOnlyList<AffixCatalogEntry> combos = AffixCatalogBuilder.Filter(All, "技能库 专注斩");
        Assert.Contains(combos, e => e.Id == "skill.Focused_Slash" && e.Category == AffixCatalogBuilder.SkillActiveCategory);

        // Tier 档位文本命中：技能库 Tier 0 = 全部带档位技能（华贵 148 + 崇高 165 + 触媒 27）
        Assert.Equal(148 + 165 + 27, AffixCatalogBuilder.Filter(All, "技能库 Tier 0").Count);
        Assert.Equal(340, AffixCatalogBuilder.Filter(All, "技能库 档（Tier 0 最好）").Count);

        // 成长表技能的档位文本（直接按 TierText 字段计数；「满级 N 级」字样也会出现在个别技能正文里，不适合文本过滤）：
        // 满级 21 级（主动 203）/ 满级 40 级（被动 55 + 普通辅助 152）/ 固定描述（主动 11 + 普通辅助 3 + 触媒 2）
        Assert.Equal(203, All.Count(e => e.TierText == "满级 21 级"));
        Assert.Equal(55 + 152, All.Count(e => e.TierText == "满级 40 级"));
        Assert.Equal(410, All.Count(e => e.TierText.StartsWith("满级", StringComparison.Ordinal)));
        Assert.Equal(11 + 3 + 2, All.Count(e => e.TierText == "固定描述"));
        Assert.Equal(340, All.Count(e => e.TierText.EndsWith("档（Tier 0 最好）", StringComparison.Ordinal)));
    }

    [Fact]
    public void Prism_PairsNormalAndPhantasmValues_IntoTwoTiers()
    {
        // 随机词缀2「还获得」66 条全部为两档：异度/朦胧（普通值）+ 诡幻专用（×1.75 高值）
        IReadOnlyList<AffixCatalogEntry> rare = All.Where(e => e.Category.StartsWith(AffixCatalogBuilder.PrismRareCategory, StringComparison.Ordinal)).ToList();
        Assert.Equal(66, rare.Count);
        Assert.All(rare, e =>
        {
            Assert.Equal("2 档（诡幻专用数值更高：普通值 ×1.75）", e.TierText);
            Assert.Contains(e.Tiers, t => t.Label == AffixCatalogBuilder.PrismNormalTierLabel || t.Label.StartsWith("普通", StringComparison.Ordinal));
            Assert.Contains(e.Tiers, t => t.Label == AffixCatalogBuilder.PrismPhantasmTierLabel || t.Label.StartsWith(AffixCatalogBuilder.PrismPhantasmTierLabel, StringComparison.Ordinal));
        });

        // 经典样例：+6% 攻击伤害 ↔ 10.5% 攻击伤害（小型 / 中型）
        AffixCatalogEntry smallAttack = ById("1214300011");
        Assert.Equal("+6% 攻击伤害", smallAttack.Name);
        Assert.Equal("10.5% 攻击伤害", smallAttack.Tiers[1].Text);
        AffixCatalogEntry mediumAttack = rare.Single(e => e.Name == "+6% 攻击伤害" && e.Category.EndsWith("中型天赋", StringComparison.Ordinal));
        Assert.Equal("10.5% 攻击伤害", mediumAttack.Tiers[1].Text);

        // 传奇机制 28 条：14 条两档（激活2传奇中型有诡幻高值版）+ 12 条三家族同值（额外加点 / 无视前置 / 部分激活2传奇）+ 2 条诡幻专属
        IReadOnlyList<AffixCatalogEntry> legendary = All.Where(e => e.Category == AffixCatalogBuilder.PrismLegendaryCategory).ToList();
        Assert.Equal(28, legendary.Count);
        Assert.Equal(14, legendary.Count(e => e.TierText == "2 档（诡幻专用数值更高：普通值 ×1.75）"));
        Assert.Equal(12, legendary.Count(e => e.TierText == "同值（普通异度 / 朦胧 / 诡幻通用）"));
        Assert.Equal(2, legendary.Count(e => e.TierText == "诡幻专用（无普通版对应）"));

        // 诡幻专属条目（无普通版对应，诡幻版无负词缀行）：单档展示并打「诡幻专用」标签
        AffixCatalogEntry phantomControl = ById("1224310161");
        Assert.Equal("诡幻专用（无普通版对应）", phantomControl.TierText);
        Assert.Contains("诡幻专用", phantomControl.Tags);
        Assert.Contains("免疫控制类状态", phantomControl.Tiers[0].Text);

        // 三家族同值条目（额外加点 / 无视前置）合并为单档：诡幻版无数值差异，modifierIds 由库内合并保留
        AffixCatalogEntry extraPoint = ById("1214305011");
        Assert.Equal("同值（普通异度 / 朦胧 / 诡幻通用）", extraPoint.TierText);
        Assert.Equal("异度 / 朦胧 / 诡幻", extraPoint.Tiers[0].Label);
        Assert.Equal("范围内的所有小型天赋可额外加点 1 次", extraPoint.EffectText);

        // 异化核心 66 条：名称 = 核心名，展开面板含负词缀与异化附加
        IReadOnlyList<AffixCatalogEntry> altered = All.Where(e => e.Category == AffixCatalogBuilder.PrismAlteredCategory).ToList();
        Assert.Equal(66, altered.Count);
        Assert.All(altered, e => Assert.Equal(3, e.Tiers.Count));
        AffixCatalogEntry alteredSample = ById("1234333002");
        Assert.Equal("一荣俱荣", alteredSample.Name);
        Assert.Equal("-5% 元素抗性", alteredSample.Tiers[0].Text);
        Assert.Contains("异化核心天赋不再将原天赋替换", alteredSample.EffectText);
    }
}
