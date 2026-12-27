using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Heroes;

/// <summary>当前生效的一条英雄特性及其特性等级（不可变快照）。</summary>
public sealed record ActiveHeroTrait(HeroTrait Trait, int Rank);

/// <summary>
/// 英雄特性计算的不可变输入快照：在 UI 线程采集当前生效特性（基础 + 已点亮）与各自特性等级、
/// 已分配的传奇中型天赋数量（真知预言）以及神赐配置（是否生效 / 本次消耗聚能祝福层数）。
/// 不访问可变 <see cref="BuildState"/> / Loadout 集合，可安全跨线程传给后台计算。
/// </summary>
public sealed record HeroTraitSnapshot(
    string HeroTitle,
    IReadOnlyList<ActiveHeroTrait> ActiveTraits,
    int LegendaryTalentCount,
    bool IsDivineGiftEnabled,
    int DivineGiftConsumedFocusStacks)
{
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

        return new HeroTraitSnapshot(
            $"英雄特性 · {selection.Hero.DisplayName}",
            active,
            legendaryCount,
            state.IsDivineGiftEnabled,
            Math.Max(0, state.DivineGiftConsumedFocusStacks));
    }
}
