using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 角色页左侧「已选择的特性」面板里的一项：当前生效的特性（基础特性 + 已点亮 / 已选中的特性），
/// 显示特性名、需求等级标签与特性等级（Lv.N），悬停显示该等级下的完整效果行。
/// </summary>
public sealed class SelectedTraitViewModel
{
    public SelectedTraitViewModel(HeroTrait trait, int rank)
    {
        ArgumentNullException.ThrowIfNull(trait);

        Name = trait.Name;
        Rank = rank;
        RankText = $"Lv.{rank}";
        TierLabel = trait.IsBase ? "基础" : $"{trait.RequiredLevel} 级";
        IReadOnlyList<string> lines = trait.LinesAt(rank);
        ToolTipText = lines.Count == 0
            ? $"{trait.Name} {RankText}"
            : $"{trait.Name} {RankText}\n" + string.Join("\n", lines);
    }

    /// <summary>特性名称。</summary>
    public string Name { get; }

    /// <summary>特性等级（= 基础 1 级 + 对应追忆提供的加成）。</summary>
    public int Rank { get; }

    /// <summary>特性等级文本，如「Lv.2」。</summary>
    public string RankText { get; }

    /// <summary>需求等级标签：「基础」或「45 级」「60 级」「75 级」。</summary>
    public string TierLabel { get; }

    /// <summary>悬停提示：特性名 + 等级 + 该等级全部效果行。</summary>
    public string ToolTipText { get; }
}
