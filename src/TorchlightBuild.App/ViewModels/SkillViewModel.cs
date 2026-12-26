using TorchlightBuild.Core;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「技能」页：骨架阶段只有单个「主技能」占位配置，直接读写共享的 <see cref="BuildState"/>。
/// 后续扩展为技能库 + 辅助技能 + 独立乘区列表。
/// </summary>
public sealed class SkillViewModel
{
    public SkillViewModel(BuildState state)
    {
        State = state;
    }

    public BuildState State { get; }
}
