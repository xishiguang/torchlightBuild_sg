using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.Core.Heroes;

/// <summary>英雄特性节点在界面上的状态（决定可点击性与配色）。</summary>
public enum HeroTraitState
{
    /// <summary>基础特性（需求等级 1）：默认激活，不占特性点。</summary>
    Base,

    /// <summary>已点亮（树状特性消耗了 1 点特性点；非树状为已激活的互斥选择）。</summary>
    Selected,

    /// <summary>可选：满足等级 / 前置 / 特性点 / 追忆激活条件。</summary>
    Available,

    /// <summary>角色等级不足。</summary>
    LevelLocked,

    /// <summary>树状特性：前置节点尚未点亮。</summary>
    PrerequisiteLocked,

    /// <summary>树状特性点已用完（携带的追忆提供的点数已全部使用）。</summary>
    PointsExhausted,

    /// <summary>非树状特性：未携带对应追忆，该需求等级组尚未激活（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进）。</summary>
    MemoryLocked,
}

/// <summary>
/// 英雄特性选择器：承载「选了什么、还能选什么」的全部规则，不依赖界面。特性分两种：
/// <para>
/// <b>树状特性（<see cref="Hero.IsTree"/> = true）</b>：
/// </para>
/// <list type="bullet">
/// <item>每携带一个追忆（1 本源的追忆 / 2 守己的追忆 / 3 奋进的追忆），特性天赋点 +1（<see cref="PointsTotal"/> = 携带追忆数，最多 3 点）；</item>
/// <item>根节点（需求等级 1）默认激活，不占点；其余每个节点消耗 1 点，点亮前要求全部前置（父节点）已点亮；</item>
/// <item>取消节点会级联取消其所有已点亮后代；节点对应追忆只影响该节点特性等级（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进），不影响能否点亮；</item>
/// <item>特性等级 = 基础 1 级 + 对应追忆提供的加成（见 <see cref="MemoryState.TraitLevelBonus"/>），由界面按该节点需求等级对应追忆计算。</item>
/// </list>
/// <para>
/// <b>非树状特性（<see cref="Hero.IsTree"/> = false）</b>：
/// </para>
/// <list type="bullet">
/// <item>每个「需求等级 + 特性分类」分组内互斥，只能选一个（同组内选新的即替换旧的）；普通英雄每个需求等级 1 组（需求等级 1 基础特性 + 45 / 60 / 75 三组），创想鬼才每个需求等级分为大特性组与小特性组，各选 1 个（45 / 60 / 75 共 6 组）；</item>
/// <item>需求等级 1 的基础特性默认激活；其余分组分别由对应追忆激活 —— 45 级组 ↔ 本源的追忆、60 级组 ↔ 守己的追忆、75 级组 ↔ 奋进的追忆（未携带对应追忆时为 <see cref="HeroTraitState.MemoryLocked"/>，同等级大 / 小特性组共用同一追忆）；</item>
/// <item>组内只有 1 个候选且已激活（追忆已携带、等级足够）时自动选中且不可取消（<see cref="HeroTraitGroup.IsForced"/>）；</item>
/// <item>角色等级低于特性需求等级时不可选（<see cref="HeroTraitState.LevelLocked"/>）；</item>
/// <item>45 / 60 / 75 特性等级由对应追忆的等级与词条决定（只影响显示档位，不影响选点）。</item>
/// </list>
/// </summary>
public sealed class HeroTraitSelection
{
    /// <summary>特性天赋点上限 = 携带追忆数量上限（槽位 1 / 2 / 3 各 1 点，共 3 点），仅树状特性消耗点数。</summary>
    public const int MaxPoints = 3;

    private readonly Hero _hero;
    private readonly Func<MemoryKind, bool> _isMemoryCarried;
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private readonly List<string> _selectedOrder = new();
    private bool _extraTraitSlot;

    /// <param name="hero">当前英雄。</param>
    /// <param name="characterLevel">当前角色等级（决定需求等级是否满足）。</param>
    /// <param name="isMemoryCarried">
    /// 指定追忆是否被携带（1 本源的追忆 / 2 守己的追忆 / 3 奋进的追忆）。
    /// 传入 <c>null</c> 表示三个追忆都携带（默认 3 点特性点、45 / 60 / 75 各分组均已激活）。
    /// </param>
    /// <param name="extraTraitSlot">最终之人追忆复苏「+1 全宇宙尤加存在上限」：树状特性额外 +1 特性点（可支配第四个特性）。</param>
    public HeroTraitSelection(Hero hero, int characterLevel, Func<MemoryKind, bool>? isMemoryCarried = null, bool extraTraitSlot = false)
    {
        _hero = hero ?? throw new ArgumentNullException(nameof(hero));
        _isMemoryCarried = isMemoryCarried ?? (_ => true);
        _extraTraitSlot = extraTraitSlot;
        CharacterLevel = Math.Max(1, characterLevel);
        AutoSelectForcedGroups();
    }

    /// <summary>
    /// 追忆复苏「+1 全宇宙尤加存在上限」（500204800，最终之人专属）：额外特性点 +1（可支配第四个英雄特性），
    /// 且第四个选中的特性直接视为满级（见 <see cref="IsExtraSlotTrait"/>）。
    /// </summary>
    public bool ExtraTraitSlotEnabled => _extraTraitSlot;

    /// <summary>追忆携带 / 复苏词缀变化后更新额外特性点开关，并裁剪超出点数的选择。</summary>
    public void SetExtraTraitSlot(bool enabled)
    {
        if (_extraTraitSlot == enabled) return;
        _extraTraitSlot = enabled;
        PruneInvalidSelections();
    }

    /// <summary>该特性是否为「额外支配的第四个英雄特性」（按选择顺序第 4 个，直接荣升满级）。</summary>
    public bool IsExtraSlotTrait(string traitId)
        => _extraTraitSlot && _selectedOrder.Count >= 4 && string.Equals(_selectedOrder[3], traitId, StringComparison.Ordinal);

    /// <summary>当前已选特性的选择顺序（用于确定额外特性点对应的第四个特性）。</summary>
    public IReadOnlyList<string> SelectionOrder => _selectedOrder;

    public Hero Hero => _hero;

    /// <summary>当前角色等级（决定哪些特性已解锁）。</summary>
    public int CharacterLevel { get; private set; }

    /// <summary>指定追忆当前是否被携带。</summary>
    public bool IsMemoryCarried(MemoryKind kind) => _isMemoryCarried(kind);

    /// <summary>当前携带的追忆数量（每个携带的追忆使树状特性天赋点 +1，并激活非树状对应的需求等级组）。</summary>
    public int CarriedMemoryCount => MemoryKinds.All.Count(IsMemoryCarried);

    /// <summary>
    /// 可选容量：树状特性 = 携带的追忆数量（每携带一个追忆 +1，最多 3 点）；
    /// 非树状特性 = 已由对应追忆激活的分组数（普通英雄 45 / 60 / 75 各 1 组 → 最多 3；
    /// 创想鬼才同等级分大特性 / 小特性两组 → 最多 6），每个分组最多选 1 个。
    /// </summary>
    public int PointsTotal => _hero.IsTree
        ? Math.Min(CarriedMemoryCount, MaxPoints) + (_extraTraitSlot ? 1 : 0)
        : _hero.ChoiceGroups.Count(IsGroupActivated);

    /// <summary>已使用的特性点 = 已点亮 / 已激活的非基础特性数（创想鬼才最多 6 个：3 个大特性 + 3 个小特性）。</summary>
    public int PointsUsed => _selected.Count;

    public int PointsRemaining => Math.Max(0, PointsTotal - _selected.Count);

    /// <summary>非树状英雄的选择总数：基础特性 1 + 可选分组数（普通英雄 45 / 60 / 75 三组 = 4；创想鬼才大 / 小特性共 6 组 = 7）。</summary>
    public int ChoiceCount => 1 + _hero.ChoiceGroups.Count;

    /// <summary>非树状英雄已激活的选择数（基础特性 + 已选中的分组数），对应界面「已激活 X / 选择总数」。</summary>
    public int ActivatedCount => 1 + _selected.Count;

    /// <summary>已点亮（不含基础特性）的特性 id 集合。</summary>
    public IReadOnlyCollection<string> SelectedTraitIds => _selectedOrder;

    /// <summary>是否已点亮（不含基础特性）。</summary>
    public bool IsSelected(string traitId) => _selected.Contains(traitId);

    /// <summary>是否生效：基础特性恒为 true，其余看是否已点亮。</summary>
    public bool IsActive(HeroTrait trait) => trait.IsBase || _selected.Contains(trait.Id);

    /// <summary>当前生效的全部特性（基础特性 + 已点亮），保持英雄定义顺序。</summary>
    public IReadOnlyList<HeroTrait> ActiveTraits => _hero.Traits.Where(IsActive).ToList();

    /// <summary>已点亮（非基础特性）的特性，保持英雄定义顺序。</summary>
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

        if (_hero.IsTree)
        {
            if (CharacterLevel < trait.RequiredLevel)
            {
                return HeroTraitState.LevelLocked;
            }

            if (_hero.ParentsOf(trait.Id).Any(p => !IsActive(p)))
            {
                return HeroTraitState.PrerequisiteLocked;
            }

            return PointsRemaining <= 0 ? HeroTraitState.PointsExhausted : HeroTraitState.Available;
        }

        // 非树状：分组由对应需求等级的追忆激活（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进；大 / 小特性共用）
        if (!IsGroupActivated(trait))
        {
            return HeroTraitState.MemoryLocked;
        }

        if (CharacterLevel < trait.RequiredLevel)
        {
            return HeroTraitState.LevelLocked;
        }

        // 同组内是替换关系，不额外消耗点数
        return HeroTraitState.Available;
    }

    /// <summary>
    /// 点亮 / 激活指定特性。
    /// 非树状会替换同组（同需求等级同分类）已选项，同等级另一分类（大 / 小特性）不受影响（要求对应追忆已携带且等级足够）；树状要求全部前置已点亮且有剩余特性点。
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

        if (_hero.IsTree)
        {
            if (CharacterLevel < trait.RequiredLevel)
            {
                return false;
            }

            if (_hero.ParentsOf(traitId).Any(p => !IsActive(p)))
            {
                return false;
            }

            if (_selected.Count >= PointsTotal)
            {
                return false;
            }

            _selected.Add(traitId);
            _selectedOrder.Add(traitId);
            return true;
        }

        if (!IsGroupActivated(trait) || CharacterLevel < trait.RequiredLevel)
        {
            return false;
        }

        HeroTraitGroup? group = FindGroup(trait);
        if (group is null)
        {
            return false;
        }

        // 同组互斥（同等级同分类）：直接替换，不额外消耗容量；同等级的另一分类（大 / 小）属于另一组，可同时选中
        HeroTrait? existing = group.Traits.FirstOrDefault(t => _selected.Contains(t.Id));
        if (existing is not null)
        {
            _selected.Remove(existing.Id);
            _selectedOrder.Remove(existing.Id);
            _selected.Add(traitId);
            _selectedOrder.Add(traitId);
            return true;
        }

        if (_selected.Count >= PointsTotal)
        {
            return false;
        }

        _selected.Add(traitId);
        _selectedOrder.Add(traitId);
        return true;
    }

    /// <summary>
    /// 取消点亮。非树状英雄的唯一候选组不可取消；树状英雄会级联取消其所有已点亮后代。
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

        HeroTraitGroup? group = FindGroup(trait);
        if (group is null || group.IsForced)
        {
            return false;
        }

        _selectedOrder.Remove(traitId);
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
    /// 修改角色等级：自动清理等级不足而失效的选择（树状连带后代），并补选可自动激活的唯一候选组。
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

    /// <summary>
    /// 追忆携带状态变化后刷新：非树状清理对应追忆未携带的已选特性，树状按最新特性点数裁剪超出的已选节点；
    /// 随后补选可自动激活的唯一候选组。
    /// </summary>
    public void RefreshMemories()
    {
        PruneInvalidSelections();
        AutoSelectForcedGroups();
    }

    /// <summary>清空全部选择（保留基础特性），并重新应用唯一候选组自动选择。</summary>
    public void Reset()
    {
        _selected.Clear();
        _selectedOrder.Clear();
        AutoSelectForcedGroups();
    }

    /// <summary>
    /// 默认选择（界面首次载入英雄时调用）：<br/>
    /// - 非树状英雄：每个尚未选择的分组（普通英雄 45 / 60 / 75；创想鬼才另含各等级大 / 小特性组）自动选中该组第一个可激活的特性（「默认选择第一个」）；<br/>
    /// - 树状英雄：基础特性默认激活后，按特性定义顺序依次点亮第一个可点亮的节点，直到特性点用完。
    /// </summary>
    public void SelectDefaults()
    {
        if (_hero.IsTree)
        {
            bool changed = true;
            while (changed && _selected.Count < PointsTotal)
            {
                changed = false;
                foreach (HeroTrait trait in _hero.Traits)
                {
                    if (trait.IsBase || _selected.Contains(trait.Id))
                    {
                        continue;
                    }

                    if (GetState(trait) == HeroTraitState.Available && Select(trait.Id))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            return;
        }

        foreach (HeroTraitGroup group in _hero.ChoiceGroups)
        {
            if (group.Traits.Any(t => _selected.Contains(t.Id)))
            {
                continue;
            }

            HeroTrait? first = group.Traits.FirstOrDefault(t => GetState(t) == HeroTraitState.Available);
            if (first is not null)
            {
                Select(first.Id);
            }
        }
    }

    /// <summary>非树状：该特性所在需求等级是否已被对应追忆激活（基础特性或无对应追忆映射时为 true；同等级大 / 小特性共用）。</summary>
    private bool IsGroupActivated(HeroTrait trait)
    {
        MemoryKind? kind = _hero.MemoryKindForTrait(trait);
        return kind is null || _isMemoryCarried(kind.Value);
    }

    /// <summary>查找特性所属分组：按「需求等级 + 特性分类」定位（普通英雄分类为 None，创想鬼才为大特性 / 小特性）。</summary>
    private HeroTraitGroup? FindGroup(HeroTrait trait)
        => _hero.ChoiceGroups.FirstOrDefault(g => g.RequiredLevel == trait.RequiredLevel && g.Category == trait.Category);

    private bool IsGroupActivated(HeroTraitGroup group)
    {
        MemoryKind? kind = Hero.MemoryKindForRequiredLevel(group.RequiredLevel);
        return kind is null || _isMemoryCarried(kind.Value);
    }

    private void RemoveWithDescendants(string traitId)
    {
        var queue = new Queue<string>();
        queue.Enqueue(traitId);
        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            _selected.Remove(current);
            _selectedOrder.Remove(current);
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
                if (!invalid)
                {
                    invalid = _hero.IsTree
                        ? _hero.ParentsOf(id).Any(p => !IsActive(p))
                        : !IsGroupActivated(trait!) || FindGroup(trait!) is null;
                }

                if (invalid)
                {
                    _selected.Remove(id);
                    _selectedOrder.Remove(id);
                    changed = true;
                }
            }
        }

        if (_hero.IsTree)
        {
            TrimTreeSelectionsToPoints();
            return;
        }

        // 每个（需求等级 + 特性分类）分组只保留定义顺序靠前的一个（正常情况下不会出现多个）
        foreach (HeroTraitGroup group in _hero.ChoiceGroups)
        {
            foreach (HeroTrait extra in group.Traits.Where(t => _selected.Contains(t.Id)).Skip(1))
            {
                _selected.Remove(extra.Id);
                _selectedOrder.Remove(extra.Id);
            }
        }
    }

    /// <summary>树状：携带的追忆减少导致特性点不足时，从最深的叶子节点开始移除，直到点数够用（前置链保持完整）。</summary>
    private void TrimTreeSelectionsToPoints()
    {
        while (_selected.Count > PointsTotal)
        {
            HeroTrait? leaf = _hero.Traits
                .Where(t => _selected.Contains(t.Id) && !_hero.ChildrenOf(t.Id).Any(c => _selected.Contains(c.Id)))
                .OrderByDescending(t => t.RequiredLevel)
                .FirstOrDefault();

            if (leaf is null)
            {
                break;
            }

            _selected.Remove(leaf.Id);
            _selectedOrder.Remove(leaf.Id);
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
            if (_selected.Contains(only.Id))
            {
                continue;
            }

            if (!IsGroupActivated(only) || CharacterLevel < only.RequiredLevel || _selected.Count >= PointsTotal)
            {
                continue;
            }

            _selected.Add(only.Id);
            _selectedOrder.Add(only.Id);
        }
    }
}
