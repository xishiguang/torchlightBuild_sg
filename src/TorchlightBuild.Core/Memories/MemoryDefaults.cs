namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 界面启动时的默认装配：三个槽位各放一个「稀有（紫）· 30 级」追忆，并装配该追忆的第一条基础属性；
/// 固有 / 随机词条留空，由用户在角色页自行选择。
/// <para>
/// 说明：<see cref="BuildState"/> 自身的 <see cref="BuildState.Memories"/> 默认为空装配（基础数值不引入任何追忆加成），
/// 默认装配只在界面创建角色页时应用，避免影响纯计算测试。
/// </para>
/// </summary>
public static class MemoryDefaults
{
    /// <summary>默认稀有度：稀有（紫），最大 30 级。</summary>
    public const MemoryRarity DefaultRarity = MemoryRarity.Rare;

    /// <summary>默认强化等级：30 级（恰好触发第一次特性等级 +1）。</summary>
    public const int DefaultLevel = 30;

    /// <summary>给三个槽位应用默认追忆（已装配词条的槽位保持不动）。</summary>
    public static void Apply(MemoryLoadout loadout, MemoryDatabase database)
    {
        ArgumentNullException.ThrowIfNull(loadout);
        ArgumentNullException.ThrowIfNull(database);

        foreach (MemoryState state in loadout.All)
        {
            MemoryDefinition? definition = database.Find(state.Kind);
            if (definition is null)
            {
                continue;
            }

            state.SetRarity(DefaultRarity);
            state.SetLevel(DefaultLevel);
            if (state.BaseAffix is null && definition.BaseAffixes.Count > 0)
            {
                state.SetBaseAffix(definition.BaseAffixes[0]);
            }
        }
    }
}
