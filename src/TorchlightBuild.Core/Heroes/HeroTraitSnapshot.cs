using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Heroes;

/// <summary>当前生效的一条英雄特性及其特性等级（不可变快照）。</summary>
public sealed record ActiveHeroTrait(HeroTrait Trait, int Rank);

/// <summary>
/// 英雄特性计算的不可变输入快照：在 UI 线程采集当前生效特性（基础 + 已点亮）与各自特性等级、
/// 已分配的传奇中型天赋数量（真知预言）、神赐配置，以及狂人·怒火的怒气 / 暴气状态。
/// 不访问可变 <see cref="BuildState"/> / Loadout 集合，可安全跨线程传给后台计算。
/// </summary>
public sealed record HeroTraitSnapshot(
    string HeroTitle,
    IReadOnlyList<ActiveHeroTrait> ActiveTraits,
    int LegendaryTalentCount,
    bool IsDivineGiftEnabled,
    int DivineGiftConsumedFocusStacks)
{
    /// <summary>当前英雄页面 slug（如 <c>Anger</c>）；供怒火等英雄专属计算使用。</summary>
    public string HeroId { get; init; } = string.Empty;

    public string HeroName { get; init; } = string.Empty;

    public string TraitName { get; init; } = string.Empty;

    public int CharacterLevel { get; init; }

    /// <summary>基础特性当前等级（1 ~ 5，受追忆复苏基础特性追忆影响）。</summary>
    public int BaseTraitRank { get; init; } = 1;

    /// <summary>当前怒气（0 ~ 100，狂人·怒火）。</summary>
    public double Rage { get; init; } = BuildState.BaseMaxRage;

    /// <summary>是否处于暴气状态。</summary>
    public bool IsBerserk { get; init; } = true;

    /// <summary>狂人2·怒影：当前已损生命百分比（0 ~ 99）。</summary>
    public double MissingLifePercent { get; init; }

    /// <summary>狂人2·怒影：本次暴气已持续秒数。</summary>
    public double BerserkElapsedSeconds { get; init; }

    /// <summary>狂人2·怒影：最近 4 秒内获得的怒气。</summary>
    public double RecentRageGained { get; init; }

    /// <summary>当前已选中的追忆复苏词缀 id（三个英雄追忆中最多一条）；供怒影专属复苏词缀判定。</summary>
    public string SelectedRevivalAffixId { get; init; } = string.Empty;

    public bool IsAnger => string.Equals(HeroId, "Anger", StringComparison.Ordinal);

    public bool IsSeethingSilhouette => string.Equals(HeroId, "Seething_Silhouette", StringComparison.Ordinal);

    public bool IsRangerOfGlory => string.Equals(HeroId, "Ranger_of_Glory", StringComparison.Ordinal);

    public bool IsLethalFlash => string.Equals(HeroId, "Lethal_Flash", StringComparison.Ordinal);

    public bool IsZealotOfWar => string.Equals(HeroId, "Zealot_of_War", StringComparison.Ordinal);

    public bool IsWindStalker => string.Equals(HeroId, "Wind_Stalker", StringComparison.Ordinal);

    /// <summary>时空见证者 尤加 · 时空流逝（基础特性 1310001）：持续伤害特性增伤、时空乱流持续时间等。</summary>
    public bool IsSpacetimeElapse => string.Equals(HeroId, SpacetimeElapseTraitCalculator.HeroId, StringComparison.Ordinal);

    /// <summary>时空见证者 尤加 · 时空幻象（基础特性 1300001）：幻象协同施法 / 冷却回复 / 施法频率。</summary>
    public bool IsSpacetimeIllusion => SpacetimeIllusionTraitCalculator.IsSpacetimeIllusion(this);

    /// <summary>配置项：当前偏斜层数（通用防御状态）。</summary>
    public int DeflectionStacks { get; init; }

    /// <summary>配置项：当前强硬层数（通用防御状态）。</summary>
    public int FortitudeStacks { get; init; }

    /// <summary>配置项：是否停止移动（供自缚枷锁等条件使用）。</summary>
    public bool IsStationary { get; init; }

    /// <summary>配置项·英雄独立变量（枪3）：是否手动覆盖有效升温层数。</summary>
    public bool UseManualHeat { get; init; }

    /// <summary>配置项·英雄独立变量（枪3）：手动有效升温层数。</summary>
    public double ManualHeatStacks { get; init; }

    /// <summary>枪1：当前全部技能栏已装配的华贵辅助数量（包含主动 / 被动栏全部辅助槽）。</summary>
    public int MagnificentSupportCount { get; init; }

    /// <summary>枪1：当前全部技能栏已装配的崇高辅助数量（包含主动 / 被动栏全部辅助槽）。</summary>
    public int NobleSupportCount { get; init; }

    public bool IsSage => string.Equals(HeroId, SageTraitCalculator.HeroId, StringComparison.Ordinal);

    /// <summary>冰焰·吉玛 · 欢愉之焰（炼狱）。</summary>
    public bool IsFlameOfPleasure => string.Equals(HeroId, GemmaTraitCalculator.FlameOfPleasureId, StringComparison.Ordinal);

    /// <summary>冰焰·吉玛 · 冰结之心（冰霜脉冲 / 凝冰）。</summary>
    public bool IsFrostbittenHeart => string.Equals(HeroId, GemmaTraitCalculator.FrostbittenHeartId, StringComparison.Ordinal);

    /// <summary>冰焰·吉玛 · 冰火融合（冰火暴走）。</summary>
    public bool IsIceFireFusion => string.Equals(HeroId, GemmaTraitCalculator.IceFireFusionId, StringComparison.Ordinal);

    /// <summary>神谕者 希雅 · 众神之化身（神域 / 祝福转化）。</summary>
    public bool IsIncarnationOfTheGods => string.Equals(HeroId, OracleTraitCalculator.IncarnationHeroId, StringComparison.Ordinal);

    /// <summary>神谕者 希雅 · 渎神（亵渎 / 弃子 / 如山罪愆）。</summary>
    public bool IsBlasphemer => string.Equals(HeroId, OracleTraitCalculator.BlasphemerHeroId, StringComparison.Ordinal);

    /// <summary>时空见证者 尤加 · 最终之人（发条核心 / 追迹冰矢 / 诸我之我 / 静滞天穹）。</summary>
    public bool IsTheUltimateOne => string.Equals(HeroId, UltimateOneTraitCalculator.HeroId, StringComparison.Ordinal);

    /// <summary>猫眼 艾瑞卡 · 电光猫影（电光 / 猫猫灵影 / 麻痹效果）。</summary>
    public bool IsLightningShadow => EricaTraitCalculator.IsLightningShadow(this);

    /// <summary>猫眼 艾瑞卡 · 寻仇之刺（寻仇 / 凌厉 / 双持）。</summary>
    public bool IsVendettasSting => EricaTraitCalculator.IsVendettasSting(this);

    /// <summary>配置项：是否双持两把武器（寻仇之刺 · 双刃齐下 / 猫不可忍）。</summary>
    public bool IsDualWielding { get; init; }

    /// <summary>配置项：双持的两把武器是否为同一类型（寻仇之刺 · 猫不可忍）。</summary>
    public bool IsDualWieldSameType { get; init; }

    /// <summary>配置项：角色是否拥有「迅捷」（寻仇之刺 · 袖手悠游）。</summary>
    public bool HasSwift { get; init; }

    /// <summary>配置项：是否在神域范围内（众神之化身；默认 true）。</summary>
    public bool IsInsideDivineRealm { get; init; } = true;

    /// <summary>配置项：是否处于高歌状态（与海潮同歌；默认 true 高歌，false 吟游）。</summary>
    public bool IsHighSongStance { get; init; } = true;

    /// <summary>汐语 赛琳娜 · 与海潮同歌（吟游 / 高歌 / 海潮效果）。</summary>
    public bool IsTideSong => SelenaTraitCalculator.IsTideSong(this);

    /// <summary>汐语 赛琳娜 · 与深海共舞（地面技能跟随 / 赤潮 / 舞步）。</summary>
    public bool IsDeepDance => SelenaTraitCalculator.IsDeepDance(this);

    /// <summary>配置项：目标（怪物）已损生命百分比（渎神·亵渎已极；默认 0）。</summary>
    public double EnemyMissingLifePercent { get; init; }

    /// <summary>配置项：生命未满（众神之化身「生命濒危」条件口径）。</summary>
    public bool IsLifeNotFull { get; init; }

    /// <summary>配置项：周围敌人数量（渎神·弃子判定：≤ 1 视为亵渎目标 6 米内无其他敌人）。</summary>
    public int NearbyEnemyCount { get; init; } = 1;

    /// <summary>冰焰·吉玛 · 冰结之心追忆复苏「第一片畸雪飘落时」：敌人身上控制类状态 / 异常状态 / 诅咒种类数（由配置项勾选与已装配诅咒技能折算）。</summary>
    public int EnemyControlAilmentCurseCount { get; init; }

    /// <summary>药香师专属配置与技能栏位快照（非药香师为 <c>null</c>）。</summary>
    public SageTraitSnapshot? Sage { get; init; }

    /// <summary>统计敌人身上的控制类状态 / 异常状态 / 诅咒种类数（用于冰结之心追忆复苏「第一片畸雪飘落时」）。</summary>
    private static int CountEnemyControlAilmentCurse(BuildState state)
    {
        int count = 0;
        if (state.IsMonsterFrostbitten) count++;
        if (state.IsMonsterFrozen) count++;
        if (state.IsMonsterParalyzed) count++;
        if (state.IsMonsterParalysisControl) count++;
        if (state.IsMonsterFrail) count++;
        if (state.IsMonsterIgnited) count++;
        if (state.IsMonsterTrauma) count++;
        if (state.IsMonsterWithered) count++;
        for (int row = 0; row < SkillLoadout.ActiveRowCount; row++)
        {
            string? id = state.Skills.GetSkill(false, row);
            if (id is not null && SkillDatabase.Default.Find(id) is { } skill && skill.HasTag("诅咒"))
            {
                count++;
            }
        }
        return count;
    }

    public int RankOf(string traitId)
    {
        foreach (ActiveHeroTrait entry in ActiveTraits)
        {
            if (string.Equals(entry.Trait.Id, traitId, StringComparison.Ordinal))
            {
                return entry.Rank;
            }
        }

        return 0;
    }

    public bool HasActiveTrait(string traitId) => RankOf(traitId) > 0;

    /// <summary>从当前共享状态采集快照；尚未选择英雄（<see cref="BuildState.HeroTraits"/> 为空）时返回 <c>null</c>。</summary>
    public static HeroTraitSnapshot? Capture(BuildState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        HeroTraitSelection? selection = state.HeroTraits;
        if (selection is null)
        {
            return null;
        }

        var active = new List<ActiveHeroTrait>();
        foreach (HeroTrait trait in selection.ActiveTraits)
        {
            active.Add(new ActiveHeroTrait(trait, state.TraitRankFor(trait)));
        }

        int legendaryCount = 0;
        for (int slot = 1; slot <= TalentRules.SlotCount; slot++)
        {
            TalentBoardAllocation? allocation = state.Talents.GetSlot(slot);
            if (allocation is null)
            {
                continue;
            }

            foreach (TalentTreeNode node in allocation.Tree.Nodes)
            {
                if (node.Kind == TalentNodeKind.Legendary && allocation.PointsOf(node.Id) > 0)
                {
                    legendaryCount++;
                }
            }
        }

        Hero hero = selection.Hero;
        int baseRank = hero.BaseTrait is { } baseTrait ? state.TraitRankFor(baseTrait) : 1;
        // 追忆复苏词缀若带「英雄特性限定」，只对限定英雄及基础特性生效（其余情况不进入计算）
        MemoryRevivalAffixDefinition? revival = state.Memories.RevivedMemory?.RevivalAffix;
        bool revivalUsable = revival is not null && MemoryRevivalRules.IsUsableBy(revival, hero.Name, hero.TraitName);

        int nobleSupportCount = 0;
        int magnificentSupportCount = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            bool isPassive = pass == 1;
            int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
            for (int row = 0; row < rowCount; row++)
            {
                for (int slot = 0; slot < SkillLoadout.SupportSlotCount; slot++)
                {
                    string? supportId = state.Skills.GetSupport(isPassive, row, slot);
                    if (string.IsNullOrEmpty(supportId) || SkillDatabase.Default.Find(supportId) is not { Kind: SkillKind.Support } support)
                    {
                        continue;
                    }

                    if (support.IsNobleSupport)
                    {
                        nobleSupportCount++;
                    }
                    else if (support.IsMagnificentSupport)
                    {
                        magnificentSupportCount++;
                    }
                }
            }
        }

        return new HeroTraitSnapshot(
            $"英雄特性 · {hero.DisplayName}",
            active,
            legendaryCount,
            state.IsDivineGiftEnabled,
            Math.Max(0, state.DivineGiftConsumedFocusStacks))
        {
            HeroId = hero.Id,
            HeroName = hero.Name,
            TraitName = hero.TraitName,
            CharacterLevel = selection.CharacterLevel,
            BaseTraitRank = baseRank,
            Rage = state.Rage,
            IsBerserk = state.IsBerserk,
            MissingLifePercent = state.MissingLifePercent,
            BerserkElapsedSeconds = state.BerserkElapsedSeconds,
            RecentRageGained = state.RecentRageGained,
            SelectedRevivalAffixId = revivalUsable ? revival!.Id : string.Empty,
            DeflectionStacks = state.DeflectionStacks,
            FortitudeStacks = state.FortitudeStacks,
            IsStationary = state.IsStationary,
            UseManualHeat = state.UseManualHeat,
            ManualHeatStacks = state.ManualHeatStacks,
            MagnificentSupportCount = magnificentSupportCount,
            NobleSupportCount = nobleSupportCount,
            Sage = string.Equals(hero.Id, SageTraitCalculator.HeroId, StringComparison.Ordinal)
                ? SageTraitSnapshot.Capture(state)
                : null,
            EnemyControlAilmentCurseCount = CountEnemyControlAilmentCurse(state),
            IsInsideDivineRealm = state.IsInsideDivineRealm,
            EnemyMissingLifePercent = state.EnemyMissingLifePercent,
            IsHighSongStance = state.IsHighSongStance,
            IsLifeNotFull = state.IsLifeNotFull,
            NearbyEnemyCount = state.NearbyEnemyCount,
            IsDualWielding = CaptureDualWield(state, out bool sameType),
            IsDualWieldSameType = sameType,
            HasSwift = state.IsCharacterSwift,
        };
    }

    private static bool CaptureDualWield(BuildState state, out bool sameType)
    {
        sameType = false;
        EquipmentInstance? w1 = state.Equipment.GetEquipped(EquipmentLoadout.Weapon1Slot);
        EquipmentInstance? w2 = state.Equipment.GetEquipped(EquipmentLoadout.Weapon2Slot);
        if (w1 is null || w2 is null
            || !EquipmentLoadout.IsWeaponCategory(w1.Definition.Category)
            || !EquipmentLoadout.IsWeaponCategory(w2.Definition.Category))
        {
            return false;
        }

        sameType = string.Equals(w1.Definition.Id, w2.Definition.Id, StringComparison.Ordinal);
        return true;
    }
}
