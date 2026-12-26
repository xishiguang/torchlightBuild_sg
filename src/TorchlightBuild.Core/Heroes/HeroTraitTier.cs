namespace TorchlightBuild.Core.Heroes;

/// <summary>英雄特性的一个等级档位（通常等级 1~5；个别特性数据带等级 6）及其效果文本。</summary>
public sealed class HeroTraitTier
{
    public HeroTraitTier(int level, IReadOnlyList<string> lines)
    {
        if (level < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "特性等级必须 ≥ 1。");
        }

        Level = level;
        Lines = lines ?? throw new ArgumentNullException(nameof(lines));
    }

    /// <summary>特性等级（1 起）。</summary>
    public int Level { get; }

    /// <summary>该等级下的效果文本行（每条 line 对应游戏内一条词条描述）。</summary>
    public IReadOnlyList<string> Lines { get; }
}
