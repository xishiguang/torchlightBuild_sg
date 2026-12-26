namespace TorchlightBuild.Core.Heroes;

/// <summary>英雄特性节点在界面上的状态（决定可点击性与配色）。</summary>
public enum HeroTraitState
{
    /// <summary>基础特性（需求等级 1）：常驻生效，不占特性点。</summary>
    Base,

    /// <summary>已点亮（消耗了特性点）。</summary>
    Selected,

    /// <summary>可选：满足等级 / 前置 / 特性点条件。</summary>
    Available,

    /// <summary>角色等级不足。</summary>
    LevelLocked,

    /// <summary>树状特性：前置节点尚未点亮。</summary>
    PrerequisiteLocked,

    /// <summary>特性点已用完（普通英雄为三组均已选择；树状英雄为 3 点用尽）。</summary>
    PointsExhausted,
}

/// <summary>
/// 英雄特性选择器：承载「选了什么、还能选什么」的全部规则，不依赖界面。
/// <para>
/// 规则（与 AGENTS.md 第 9 节一致）：
/// </para>
/// <list type="bullet">
/// <item>特性点共 <see cref="MaxPoints"/> = 3 个；基础特性（需求等级 1）常驻生效，不占点。</item>
/// <item>普通英雄：非基础特性按需求等级（45 / 60 / 75）分组，<b>同组互斥</b>（选一个即替换同组已选项）；
/// 角色等级需达到该特性需求等级；组内只有 1 个候选时为必选项（自动选中、不可取消）。</item>
/// <item>树状英雄（赛琳娜·与深海共舞、最终之人、众神之伟智）：每个非根节点消耗 1 点，
/// 必须点亮其<b>全部前置</b>（父节点）后才能点亮；取消节点会级联取消其所有已点亮的后代。</item>
/// <item>角色等级低于某特性的需求等级时，该特性不可选；降低等级会自动清理已失效的选择。</item>
/// </list>
/// </summary>
public sealed class HeroTraitSelection
{
    /// <summary>特性点总数：正常机制下为 3 个。</summary>
    public const int MaxPoints = 3;

    private readonly Hero _hero;
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);

    public HeroTraitSelection(Hero hero, int characterLevel)
    {
        _hero = hero ?? throw new ArgumentNullException(nameof(hero));
        CharacterLevel = Math.Max(1, characterLevel);
        AutoSelectForcedGroups();
    }

    public Hero Hero => _hero;

    /// <summary>当前角色等级（决定哪些特性已解锁）。</summary>
    public int CharacterLevel { get; private set; }

    public int PointsTotal => MaxPoints;

    /// <summary>已消耗的特性点 = 已点亮（不含基础特性）的特性数。</summary>
    public int PointsUsed => _selected.Count;

    public int PointsRemaining => MaxPoints - _selected.Count;

    /// <summary>已点亮（不含基础特性）的特性 id 集合。</summary>
    public IReadOnlyCollection<string> SelectedTraitIds => _selected;

    /// <summary>是否已点亮（不含基础特性）。</summary>
    public bool IsSelected(string traitId) => _selected.Contains(traitId);

    /// <summary>是否生效：基础特性恒为 true，其余看是否已点亮。</summary>
    public bool IsActive(HeroTrait trait) => trait.IsBase || _selected.Contains(trait.Id);

    /// <summary>当前生效的全部特性（基础特性 + 已点亮），保持英雄定义顺序。</summary>
    public IReadOnlyList<HeroTrait> ActiveTraits => _hero.Traits.Where(IsActive).ToList();

    /// <summary>已点亮（消耗特性点）的特性，保持英雄定义顺序。</summary>
    public IReadOnlyList<HeroTrait> SelectedTraits => _hero.Traits.Where(t => _selected.Contains(t.Id)).ToList();

    /// <summary>判断某特性当前处于什么状态（供界面显示与点击判定）。</summary>
    public HeroTraitState GetState(HeroTrait trait)
    {
        ArgumentNullException.ThrowIfNull(trait);

        if (trait.IsBase)
        {
            return HeroTraitState.Base;
        }

        if (_selected.Contains(trait.Id))
        {
            return HeroTraitState.Selected;
        }

        if (CharacterLevel < trait.RequiredLevel)
        {
            return HeroTraitState.LevelLocked;
        }

        if (_hero.IsTree)
        {
            if (_hero.ParentsOf(trait.Id).Any(p => !IsActive(p)))
            {
                return HeroTraitState.PrerequisiteLocked;
            }

            return PointsRemaining <= 0 ? HeroTraitState.PointsExhausted : HeroTraitState.Available;
        }

        // 普通英雄：同组内是替换关系，只要加入后不超过特性点上限即可选
        HeroTraitGroup? group = FindGroup(trait.RequiredLevel);
        bool groupHasSelection = group is not null && group.Traits.Any(t => _selected.Contains(t.Id));
        int usedAfterSelecting = _selected.Count - (groupHasSelection ? 1 : 0) + 1;
        return usedAfterSelecting > MaxPoints ? HeroTraitState.PointsExhausted : HeroTraitState.Available;
    }

    /// <summary>
    /// 点亮指定特性。普通英雄会替换同组已选项；树状英雄要求全部前置已点亮且有剩余特性点。
    /// 返回是否操作成功（对已点亮的特性再次 Select 视为成功且不变化）。
    /// </summary>
    public bool Select(string traitId)
    {
        HeroTrait? trait = _hero.FindTrait(traitId);
        if (trait is null || trait.IsBase)
        {
            return false;
        }

        if (_selected.Contains(traitId))
        {
            return true;
        }

        if (CharacterLevel < trait.RequiredLevel)
        {
            return false;
        }

        if (_hero.IsTree)
        {
            if (_hero.ParentsOf(traitId).Any(p => !IsActive(p)))
            {
                return false;
            }

            if (_selected.Count >= MaxPoints)
            {
                return false;
            }

            _selected.Add(traitId);
            return true;
        }

        HeroTraitGroup? group = FindGroup(trait.RequiredLevel);
        if (group is not null)
        {
            HeroTrait? existing = group.Traits.FirstOrDefault(t => _selected.Contains(t.Id));
            if (existing is not null)
            {
                // 同需求等级互斥：直接替换
                _selected.Remove(existing.Id);
                _selected.Add(traitId);
                return true;
            }
        }

        if (_selected.Count >= MaxPoints)
        {
            return false;
        }

        _selected.Add(traitId);
        return true;
    }

    /// <summary>
    /// 取消点亮。普通英雄的唯一候选组不可取消；树状英雄会级联取消其所有已点亮后代。
    /// </summary>
    public bool Deselect(string traitId)
    {
        if (!_selected.Contains(traitId))
        {
            return false;
        }

        HeroTrait? trait = _hero.FindTrait(traitId);
        if (trait is null)
        {
            return false;
        }

        if (_hero.IsTree)
        {
            RemoveWithDescendants(traitId);
            return true;
        }

        HeroTraitGroup? group = FindGroup(trait.RequiredLevel);
        if (group is { IsForced: true })
        {
            return false;
        }

        return _selected.Remove(traitId);
    }

    /// <summary>
    /// 点选切换：已点亮则取消（树状会级联取消后代），未点亮则尝试点亮。
    /// 返回操作后该特性是否处于点亮状态。
    /// </summary>
    public bool Toggle(string traitId)
    {
        if (_selected.Contains(traitId))
        {
            Deselect(traitId);
        }
        else
        {
            Select(traitId);
        }

        return _selected.Contains(traitId);
    }

    /// <summary>
    /// 修改角色等级：自动清理等级不足而失效的选择（树状连带后代），并补选唯一候选组。
    /// </summary>
    public void SetCharacterLevel(int level)
    {
        int clamped = Math.Max(1, level);
        if (clamped == CharacterLevel)
        {
            return;
        }

        CharacterLevel = clamped;
        PruneInvalidSelections();
        AutoSelectForcedGroups();
    }

    /// <summary>清空全部选择（保留基础特性），并重新应用唯一候选组自动选择。</summary>
    public void Reset()
    {
        _selected.Clear();
        AutoSelectForcedGroups();
    }

    private HeroTraitGroup? FindGroup(int requiredLevel)
        => _hero.ChoiceGroups.FirstOrDefault(g => g.RequiredLevel == requiredLevel);

    private void RemoveWithDescendants(string traitId)
    {
        var queue = new Queue<string>();
        queue.Enqueue(traitId);
        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            _selected.Remove(current);
            foreach (HeroTrait child in _hero.ChildrenOf(current))
            {
                queue.Enqueue(child.Id);
            }
        }
    }

    private void PruneInvalidSelections()
    {
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (string id in _selected.ToList())
            {
                HeroTrait? trait = _hero.FindTrait(id);
                bool invalid = trait is null || CharacterLevel < trait.RequiredLevel;
                if (!invalid && _hero.IsTree)
                {
                    invalid = _hero.ParentsOf(id).Any(p => !IsActive(p));
                }

                if (invalid)
                {
                    _selected.Remove(id);
                    changed = true;
                }
            }
        }

        if (_hero.IsTree)
        {
            return;
        }

        // 同组只保留定义顺序靠前的一个（正常情况下不会出现多个）
        foreach (HeroTraitGroup group in _hero.ChoiceGroups)
        {
            foreach (HeroTrait extra in group.Traits.Where(t => _selected.Contains(t.Id)).Skip(1))
            {
                _selected.Remove(extra.Id);
            }
        }
    }

    private void AutoSelectForcedGroups()
    {
        if (_hero.IsTree)
        {
            return;
        }

        foreach (HeroTraitGroup group in _hero.ChoiceGroups)
        {
            if (!group.IsForced)
            {
                continue;
            }

            HeroTrait only = group.Traits[0];
            if (_selected.Contains(only.Id) || CharacterLevel < only.RequiredLevel || _selected.Count >= MaxPoints)
            {
                continue;
            }

            _selected.Add(only.Id);
        }
    }
}
