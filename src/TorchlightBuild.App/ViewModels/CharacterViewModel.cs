using TorchlightBuild.Core;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「角色」页：直接暴露共享的 <see cref="BuildState"/> 供视图绑定。
/// 骨架阶段不做额外校验/派生；后续的装备、天赋、神格等加成汇总可在这里接入。
/// </summary>
public sealed class CharacterViewModel
{
    public CharacterViewModel(BuildState state)
    {
        State = state;
    }

    public BuildState State { get; }
}
