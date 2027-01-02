using System.ComponentModel;
using System.Windows.Input;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「技能」页：主动技能 5 行 + 被动技能 4 行。
/// <para>
/// 左侧六边形槽（主动蓝 / 被动红）点击后打开主动 / 被动技能选择弹窗；右侧 5 × 9 个辅助技能槽（列头
/// 0 / 10 / 15 / 50 / 100）点击后打开辅助技能选择弹窗。技能数据来自 <see cref="SkillDatabase"/>（tlidb 抓取），
/// 装配写入 <see cref="SkillLoadout"/>（只做类型校验，暂不参与伤害 / 生存计算）。
/// </para>
/// <para>同时保留「计算基础构成」用的主技能点伤类型 / 关联属性配置（界面暂未展示）。</para>
/// </summary>
public sealed class SkillViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;

    private SkillDatabase? _database;

    // ---------- 选择弹窗状态 ----------
    private bool _isPickerOpen;
    private SkillSlotRowViewModel? _pickerRow;
    private SkillNodeViewModel? _pickerNode;
    private SkillNodeViewModel? _pickerTargetNode;
    private SkillKind _pickerKind;
    private string _pickerQuery = string.Empty;
    private IReadOnlyList<SkillPickerItemViewModel> _pickerItems = Array.Empty<SkillPickerItemViewModel>();
    private IReadOnlyList<SkillPickerItemViewModel> _filteredPickerItems = Array.Empty<SkillPickerItemViewModel>();
    private IReadOnlyList<SkillPickerTagViewModel> _pickerTags = Array.Empty<SkillPickerTagViewModel>();
    private bool _suppressTagCallback;
    private SkillNodeViewModel? _highlightedNode;

    // 上次同步时的「主动技能槽可装备贯注技能」解锁状态（博闻强识）；天赋变化导致解锁状态切换时重新同步技能行
    private bool _focusInActiveSlotUnlocked;

    // ---------- 专属辅助（华贵 / 崇高）配置弹窗状态 ----------
    private SpecialSupportDialogViewModel? _specialSupportDialog;
    private SkillSlotRowViewModel? _specialSupportRow;
    private SkillNodeViewModel? _specialSupportNode;
    private Skill? _specialSupportSkill;
    private bool _specialSupportIsEdit;

    public SkillViewModel(BuildState state)
    {
        _state = state;

        // 技能页槽位：主动 5 行 + 被动 4 行（节点底层状态与游戏技能页截图一致；选中辅助技能后覆盖为技能图标）
        ActiveColumnHeaders = new[] { "0", "10", "15", "50", "100" };
        PassiveColumnHeaders = new[] { "10", "10", "15", "50", "100" };

        ActiveSkillRows = new[]
        {
            Row(false, 0, SkillNodeState.Unlocked, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame),
            Row(false, 1, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(false, 2, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(false, 3, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame),
            Row(false, 4, SkillNodeState.Unlocked, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame),
        };
        PassiveSkillRows = new[]
        {
            Row(true, 0, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(true, 1, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(true, 2, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain),
            Row(true, 3, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
        };

        // 默认高亮：主动第 3 行、第 2 个辅助槽（0 / 10 / 15 / 50 / 100 中的 10 列，与游戏技能页截图一致）
        SetHighlight(ActiveSkillRows[2].Nodes[1]);

        ClosePickerCommand = new RelayCommand(ClosePicker);
        ClearPickerSelectionCommand = new RelayCommand(ClearPickerSelection);
        ClearPickerTagsCommand = new RelayCommand(ClearPickerTags);
        SetAllSkillsLevel20Command = new RelayCommand(() => SetAllSkillLevels(20));
        SetAllSkillsLevel21Command = new RelayCommand(() => SetAllSkillLevels(21));

        ApplyHeroDefaultFirstSkill(_state.SelectedHeroId);
        _focusInActiveSlotUnlocked = Loadout.FocusInActiveSlotsUnlocked;

        _state.PropertyChanged += OnStateChanged;
    }

    /// <summary>共享的构建状态（各输入框直接绑定它）。</summary>
    public BuildState State => _state;

    /// <summary>技能数据库（首次打开选择弹窗时才加载内嵌的 skills.json）。</summary>
    public SkillDatabase Database => _database ??= SkillDatabase.Default;

    /// <summary>当前技能装配（主动 5 行 / 被动 4 行，每行 1 主技能 + 5 辅助槽）。</summary>
    public SkillLoadout Loadout => _state.Skills;

    // ---------- 技能能量（右上角显示 已用 / 上限；上限 = 430 + 角色等级） ----------

    /// <summary>已装配的辅助技能提供的能量（主动行辅助槽 0/10/15/50/100，被动行 10/10/15/50/100）。</summary>
    public int EnergyUsed => Loadout.EnergyUsed;

    /// <summary>能量上限 = 430 + 角色等级。</summary>
    public int EnergyCapacity => GameConstants.SkillEnergyCapacityForLevel(_state.Level);

    /// <summary>右上角能量数值文案：<c>已用/上限</c>（如 0/520）。</summary>
    public string EnergyText => $"{EnergyUsed}/{EnergyCapacity}";

    /// <summary>能量上限公式提示（如「上限 = 430 + 等级 90」）。</summary>
    public string EnergyCapacityHint => $"上限 = 430 + 等级 {_state.Level}";

    /// <summary>能量徽章悬停说明。</summary>
    public string EnergyToolTip =>
        $"能量来自已装配的辅助技能：\n主动技能行辅助槽 0 / 10 / 15 / 50 / 100\n被动技能行辅助槽 10 / 10 / 15 / 50 / 100\n" +
        $"当前已用 {EnergyUsed}，上限 = 430 + 角色等级 {_state.Level} = {EnergyCapacity}";

    private void RefreshEnergy()
    {
        OnPropertyChanged(nameof(EnergyUsed));
        OnPropertyChanged(nameof(EnergyCapacity));
        OnPropertyChanged(nameof(EnergyText));
        OnPropertyChanged(nameof(EnergyCapacityHint));
        OnPropertyChanged(nameof(EnergyToolTip));
    }

    // ---------- 技能槽位（主动 5 行 / 被动 4 行，列头 0/10/15/50/100 等） ----------

    /// <summary>主动技能每行右侧 5 个节点的等级阈值列头。</summary>
    public IReadOnlyList<string> ActiveColumnHeaders { get; }

    /// <summary>被动技能每行右侧 5 个节点的等级阈值列头。</summary>
    public IReadOnlyList<string> PassiveColumnHeaders { get; }

    /// <summary>主动技能槽位行（5 行）。</summary>
    public IReadOnlyList<SkillSlotRowViewModel> ActiveSkillRows { get; }

    /// <summary>被动技能槽位行（4 行）。</summary>
    public IReadOnlyList<SkillSlotRowViewModel> PassiveSkillRows { get; }

    private SkillSlotRowViewModel Row(bool isPassive, int rowIndex, params SkillNodeState[] nodes)
        => new(isPassive, rowIndex, nodes, OnPickSkill, OnPickSupport, OnMainSkillLevelChanged, OnSupportLevelChanged, OnSupportTierChanged, OnEditSpecialSupport);

    private void OnMainSkillLevelChanged(SkillSlotRowViewModel row, int level)
    {
        if (row.Skill is not null)
        {
            Loadout.SetSkillLevel(row.IsPassive, row.RowIndex, level);
            _state.NotifySkillsChanged();
        }
    }

    private void OnSupportLevelChanged(SkillNodeViewModel node, int level)
    {
        if (node.SupportSkill is not null)
        {
            Loadout.SetSupportLevel(node.Row.IsPassive, node.Row.RowIndex, node.Column, level);
            _state.NotifySkillsChanged();
        }
    }

    private void OnSupportTierChanged(SkillNodeViewModel node, int tier)
    {
        if (node.SupportSkill is not null)
        {
            Loadout.SetSupportTier(node.Row.IsPassive, node.Row.RowIndex, node.Column, tier);
            _state.NotifySkillsChanged();
        }
    }

    // ---------- 专属辅助（华贵 / 崇高）配置弹窗 ----------

    /// <summary>专属辅助配置弹窗（未打开时为 null；DataContext 直接绑定它）。</summary>
    public SpecialSupportDialogViewModel? SpecialSupportDialog
    {
        get => _specialSupportDialog;
        private set
        {
            if (SetProperty(ref _specialSupportDialog, value))
            {
                OnPropertyChanged(nameof(IsSpecialSupportDialogOpen));
            }
        }
    }

    /// <summary>专属辅助配置弹窗是否展开。</summary>
    public bool IsSpecialSupportDialogOpen => _specialSupportDialog is not null;

    /// <summary>卡片上的「编辑」按钮：重新打开该专属辅助的等级 / T 阶 / roll 配置弹窗（以当前配置为初值）。</summary>
    private void OnEditSpecialSupport(SkillNodeViewModel node)
    {
        if (node.SupportSkill is not { IsSpecialSupport: true } skill)
        {
            return;
        }

        bool isPassive = node.Row.IsPassive;
        int rowIndex = node.Row.RowIndex;
        OpenSpecialSupportDialog(
            node,
            skill,
            Loadout.GetSupportLevel(isPassive, rowIndex, node.Column),
            Loadout.GetSupportTier(isPassive, rowIndex, node.Column),
            Loadout.GetSupportRolls(isPassive, rowIndex, node.Column),
            isEdit: true);
    }

    private void OpenSpecialSupportDialog(
        SkillNodeViewModel node,
        Skill skill,
        int level,
        int tier,
        IReadOnlyList<double>? rolls,
        bool isEdit)
    {
        _specialSupportRow = node.Row;
        _specialSupportNode = node;
        _specialSupportSkill = skill;
        _specialSupportIsEdit = isEdit;
        SpecialSupportDialog = new SpecialSupportDialogViewModel(
            skill,
            level,
            tier,
            rolls,
            isEdit ? "保存修改" : "装配",
            ConfirmSpecialSupportDialog,
            CloseSpecialSupportDialog);
    }

    private void ConfirmSpecialSupportDialog(SpecialSupportConfig config)
    {
        SkillSlotRowViewModel? row = _specialSupportRow;
        SkillNodeViewModel? node = _specialSupportNode;
        Skill? skill = _specialSupportSkill;
        if (row is null || node is null || skill is null)
        {
            CloseSpecialSupportDialog();
            return;
        }

        bool isPassive = row.IsPassive;
        int rowIndex = row.RowIndex;
        int column = node.Column;
        if (!_specialSupportIsEdit)
        {
            Loadout.SetSupport(isPassive, rowIndex, column, skill.Id);
        }

        Loadout.SetSupportLevel(isPassive, rowIndex, column, config.Level);
        Loadout.SetSupportTier(isPassive, rowIndex, column, config.Tier);
        Loadout.SetSupportRolls(isPassive, rowIndex, column, config.RollRatios);

        if (!_specialSupportIsEdit)
        {
            node.SetSupport(skill);
        }

        node.SetSkillLevelSilent(config.Level);
        node.SetSupportTierSilent(config.Tier);
        node.SetSupportRollsSilent(config.RollRatios);
        SetHighlight(node);
        CloseSpecialSupportDialog();
        RefreshEnergy();
        // 专属辅助的等级 / 档位 / roll 都会影响计算与封印，必须通知刷新
        _state.NotifySkillsChanged();
    }

    private void CloseSpecialSupportDialog()
    {
        _specialSupportRow = null;
        _specialSupportNode = null;
        _specialSupportSkill = null;
        _specialSupportIsEdit = false;
        SpecialSupportDialog = null;
    }

    // ---------- 技能选择弹窗（主动 / 被动 / 辅助共用） ----------

    /// <summary>技能选择弹窗是否展开。</summary>
    public bool IsPickerOpen
    {
        get => _isPickerOpen;
        private set => SetProperty(ref _isPickerOpen, value);
    }

    /// <summary>弹窗标题：按当前选择目标显示「选择主动技能 / 选择被动技能 / 选择辅助技能」。</summary>
    public string PickerTitle => _pickerKind switch
    {
        SkillKind.Active => "选择主动技能",
        SkillKind.Passive => "选择被动技能",
        _ => "选择辅助技能",
    };

    /// <summary>
    /// 弹窗提示文案：选择辅助技能时提示同组不可重复、专属辅助槽位限制与当前主技能的标签筛选；
    /// 已点出「博闻强识」时选择主动技能提示主动技能槽可装备贯注技能。
    /// </summary>
    public string PickerHintText
    {
        get
        {
            if (_pickerKind == SkillKind.Active && _pickerRow is not null && _pickerNode is null)
            {
                return Loadout.FocusInActiveSlotsUnlocked
                    ? $"已点出天赋「{TalentUnlockRules.BroadKnowledgeName}」：主动技能槽可装备贯注技能（追加在主动技能列表末尾）"
                    : string.Empty;
            }

            if (_pickerKind != SkillKind.Support)
            {
                return string.Empty;
            }

            string slotHint = _pickerTargetNode?.Column switch
            {
                SkillSupportRules.MagnificentSupportSlotIndex => "第 3 辅助槽：华贵专属辅助仅限此槽",
                SkillSupportRules.NobleSupportSlotIndex => "第 5 辅助槽：崇高专属辅助仅限此槽",
                _ => "华贵专属辅助仅限第 3 槽、崇高专属辅助仅限第 5 槽",
            };
            return _pickerRow?.Skill is { } skill
                ? $"已按当前{(_pickerRow.IsPassive ? "被动" : "主动")}技能「{skill.Name}」筛选可用辅助技能；{slotHint}"
                : $"选择主技能后仅显示可用辅助技能；{slotHint}";
        }
    }

    /// <summary>是否显示弹窗提示文案。</summary>
    public bool HasPickerHint => PickerHintText.Length > 0;

    /// <summary>弹窗搜索关键词（空格分隔多个关键词时需全部命中，不区分大小写；匹配技能名或标签；与已选标签叠加）。</summary>
    public string PickerQuery
    {
        get => _pickerQuery;
        set
        {
            string next = value ?? string.Empty;
            if (_pickerQuery == next)
            {
                return;
            }

            _pickerQuery = next;
            OnPropertyChanged();
            RefreshPickerFilter();
        }
    }

    /// <summary>按搜索词过滤后展示的技能卡片。</summary>
    public IReadOnlyList<SkillPickerItemViewModel> FilteredPickerItems
    {
        get => _filteredPickerItems;
        private set
        {
            if (SetProperty(ref _filteredPickerItems, value))
            {
                OnPropertyChanged(nameof(HasNoPickerMatch));
                OnPropertyChanged(nameof(PickerSummaryText));
            }
        }
    }

    /// <summary>搜索无结果时为 true（显示无匹配提示）。</summary>
    public bool HasNoPickerMatch => FilteredPickerItems.Count == 0;

    /// <summary>搜索栏下方的原生标签胶囊（按当前技能大类生成，按技能数降序）。</summary>
    public IReadOnlyList<SkillPickerTagViewModel> PickerTags
    {
        get => _pickerTags;
        private set
        {
            if (SetProperty(ref _pickerTags, value))
            {
                OnPropertyChanged(nameof(HasSelectedPickerTags));
            }
        }
    }

    /// <summary>是否有已点选的标签（控制「清除标签」按钮显示）。</summary>
    public bool HasSelectedPickerTags => _pickerTags.Any(tag => tag.IsSelected);

    /// <summary>清除全部已点选标签。</summary>
    public ICommand ClearPickerTagsCommand { get; }

    private bool HasActivePickerFilter => !string.IsNullOrWhiteSpace(_pickerQuery) || HasSelectedPickerTags;

    /// <summary>弹窗右上角统计文案。</summary>
    public string PickerSummaryText => HasActivePickerFilter
        ? $"匹配 {FilteredPickerItems.Count} / {_pickerItems.Count} 个技能"
        : $"共 {_pickerItems.Count} 个技能";

    /// <summary>当前选择目标是否已有技能（决定「清空该槽」按钮是否显示）。</summary>
    public bool HasPickerSelection => GetPickerCurrentSkillId() is not null;

    /// <summary>关闭技能选择弹窗。</summary>
    public ICommand ClosePickerCommand { get; }

    /// <summary>把全部已装配技能（主技能 + 辅助）统一设置为 20 级（能量徽章左侧快捷按钮）。</summary>
    public ICommand SetAllSkillsLevel20Command { get; }

    /// <summary>把全部已装配技能（主技能 + 辅助）统一设置为 21 级（主动 21、被动 / 辅助夹到各自 MaxLevel）。</summary>
    public ICommand SetAllSkillsLevel21Command { get; }

    /// <summary>统一设置全部已装配技能等级并同步界面（空槽位不动）。</summary>
    private void SetAllSkillLevels(int level)
    {
        Loadout.SetAllLevels(level);
        foreach (SkillSlotRowViewModel row in ActiveSkillRows.Concat(PassiveSkillRows))
        {
            if (row.Skill is not null)
            {
                row.SetSkillLevelSilent(Loadout.GetSkillLevel(row.IsPassive, row.RowIndex));
            }

            foreach (SkillNodeViewModel node in row.Nodes)
            {
                if (node.SupportSkill is not null)
                {
                    node.SetSkillLevelSilent(Loadout.GetSupportLevel(row.IsPassive, row.RowIndex, node.Column));
                }
            }
        }

        _state.NotifySkillsChanged();
    }

    /// <summary>清空当前选择的目标槽位（主技能槽清主技能；辅助槽只清该槽位的辅助技能）。</summary>
    public ICommand ClearPickerSelectionCommand { get; }

    // ---------- 点伤类型（三选一） ----------

    public bool IsAttack
    {
        get => _state.DamageKind == DamageKind.Attack;
        set
        {
            if (value)
            {
                SetKind(DamageKind.Attack);
            }
        }
    }

    public bool IsSpell
    {
        get => _state.DamageKind == DamageKind.Spell;
        set
        {
            if (value)
            {
                SetKind(DamageKind.Spell);
            }
        }
    }

    public bool IsDot
    {
        get => _state.DamageKind == DamageKind.DamageOverTime;
        set
        {
            if (value)
            {
                SetKind(DamageKind.DamageOverTime);
            }
        }
    }

    /// <summary>是否为击中类伤害（攻击 / 法术）；持续点伤不暴击、不乘速度。</summary>
    public bool IsHitDamage => _state.DamageKind != DamageKind.DamageOverTime;

    // ---------- 关联属性（多选） ----------

    public bool UsesStrength
    {
        get => _state.SkillAttributes.HasFlag(GameAttribute.Strength);
        set => SetAttribute(GameAttribute.Strength, value);
    }

    public bool UsesDexterity
    {
        get => _state.SkillAttributes.HasFlag(GameAttribute.Dexterity);
        set => SetAttribute(GameAttribute.Dexterity, value);
    }

    public bool UsesIntelligence
    {
        get => _state.SkillAttributes.HasFlag(GameAttribute.Intelligence);
        set => SetAttribute(GameAttribute.Intelligence, value);
    }

    // ---------- 随点伤类型变化的文案 ----------

    public string BaseDamageLabel => _state.DamageKind switch
    {
        DamageKind.Attack => "武器基础点伤（每击）",
        DamageKind.Spell => "技能基础点伤（每击）",
        _ => "每秒基础持续点伤",
    };

    public string SpeedLabel => _state.DamageKind switch
    {
        DamageKind.Attack => "武器基础攻击速度（次/秒）",
        DamageKind.Spell => "技能基础施法速度（次/秒）",
        _ => "基础速度（持续点伤不结算）",
    };

    public string KindHint => _state.DamageKind switch
    {
        DamageKind.Attack => "攻击：基础点伤、基础暴击值、基础速度都来自武器；吃「攻击速度提高」。",
        DamageKind.Spell => "法术：基础点伤、基础暴击值、基础速度都来自技能；吃「施法速度提高」。",
        _ => "持续点伤：基础值为每秒伤害；不暴击，也不按攻击 / 施法速度结算（每秒输出 = 暴击前每秒伤害）。",
    };

    public void Dispose()
    {
        _state.PropertyChanged -= OnStateChanged;
    }

    // ==================== 技能选择 ====================

    private void OnPickSkill(SkillSlotRowViewModel row)
    {
        _pickerRow = row;
        _pickerNode = null;
        _pickerTargetNode = null;
        _pickerKind = row.IsPassive ? SkillKind.Passive : SkillKind.Active;
        OpenPicker();
    }

    private void OnPickSupport(SkillNodeViewModel node)
    {
        SetHighlight(node);
        _pickerRow = node.Row;
        _pickerNode = node;
        _pickerKind = SkillKind.Support;
        OpenPicker();
    }

    private void OpenPicker()
    {
        // 每次打开都重建卡片（数量最多 214 张），并把当前已选中的技能标为 IsCurrent；
        // 选辅助技能时把本组（同一行）其他槽位已使用的辅助技能标为 IsUnavailable（不可重复选择）
        SkillSlotRowViewModel? row = _pickerRow;
        SkillNodeViewModel? node = _pickerNode;
        _pickerTargetNode = _pickerKind == SkillKind.Support && row is not null && node is not null
            ? ResolveSupportTargetNode(row, node)
            : null;
        SkillNodeViewModel? targetNode = _pickerTargetNode ?? node;
        if (targetNode is not null)
        {
            SetHighlight(targetNode);
        }

        string? currentId = GetPickerCurrentSkillId();
        bool supportMode = _pickerKind == SkillKind.Support && row is not null && targetNode is not null;
        IReadOnlyList<Skill> candidates = Database.ByKind(_pickerKind);
        if (_pickerKind == SkillKind.Active && row is not null && node is null
            && Loadout.FocusInActiveSlotsUnlocked)
        {
            // 2027-01-02 博闻强识：主动技能槽位（含核心技能位）可装备带「贯注」标签的被动技能，追加在主动技能末尾
            candidates = candidates.Concat(Database.PassiveSkills.Where(TalentUnlockRules.IsFocusSkill)).ToList();
        }

        if (supportMode && row!.Skill is { } mainSkill)
        {
            candidates = SkillSupportRules.OrderCandidatesForSlot(
                candidates.Where(skill => SkillSupportRules.CanSupport(mainSkill, skill)),
                targetNode!.Column);
        }

        _pickerItems = candidates
            .Select(skill =>
            {
                bool duplicate = supportMode && Loadout.IsSupportInRow(row!.IsPassive, row.RowIndex, skill.Id, targetNode!.Column);
                int? requiredSlot = SkillSupportRules.RequiredSlotNumber(skill);
                int slotNum = requiredSlot ?? 0;
                bool wrongSlot = supportMode && requiredSlot is not null && slotNum != targetNode!.Column + 1;
                bool unavailable = duplicate || wrongSlot;
                string? badge = wrongSlot ? $"仅限第 {slotNum} 槽" : null;
                string? reason = wrongSlot
                    ? $"专属辅助技能「{skill.Name}」仅限装备在第 {slotNum} 个辅助技能槽位，当前为第 {targetNode!.Column + 1} 个"
                    : null;
                return new SkillPickerItemViewModel(skill, skill.Id == currentId, OnPickerItemSelected, unavailable, badge, reason);
            })
            .ToList();
        PickerTags = SkillSearch.NativeTagCounts(candidates)
            .Select(tagCount => new SkillPickerTagViewModel(tagCount, OnPickerTagSelectionChanged))
            .ToList();
        _pickerQuery = string.Empty;
        OnPropertyChanged(nameof(PickerQuery));
        OnPropertyChanged(nameof(PickerTitle));
        OnPropertyChanged(nameof(PickerHintText));
        OnPropertyChanged(nameof(HasPickerHint));
        OnPropertyChanged(nameof(HasPickerSelection));
        RefreshPickerFilter();
        IsPickerOpen = true;
    }

    private void RefreshPickerFilter()
    {
        string[] terms = SkillSearch.SplitTerms(_pickerQuery);
        string[] selectedTags = _pickerTags.Where(tag => tag.IsSelected).Select(tag => tag.Tag).ToArray();
        FilteredPickerItems = terms.Length == 0 && selectedTags.Length == 0
            ? _pickerItems
            : _pickerItems.Where(item => SkillSearch.Matches(item.Skill, terms, selectedTags)).ToList();
        OnPropertyChanged(nameof(HasSelectedPickerTags));
        OnPropertyChanged(nameof(PickerSummaryText));
    }

    private void OnPickerTagSelectionChanged(SkillPickerTagViewModel tag)
    {
        if (!_suppressTagCallback)
        {
            RefreshPickerFilter();
        }
    }

    private void ClearPickerTags()
    {
        _suppressTagCallback = true;
        try
        {
            foreach (SkillPickerTagViewModel tag in _pickerTags)
            {
                tag.IsSelected = false;
            }
        }
        finally
        {
            _suppressTagCallback = false;
        }

        RefreshPickerFilter();
    }

    private string? GetPickerCurrentSkillId()
    {
        if (_pickerRow is null)
        {
            return null;
        }

        SkillNodeViewModel? effectiveNode = _pickerTargetNode ?? _pickerNode;
        return effectiveNode is not null
            ? effectiveNode.SupportSkill?.Id
            : _pickerRow.Skill?.Id;
    }

    /// <summary>
    /// 选择辅助技能时的实际落点：从被点击槽位向左看（能耗相同或更低），有空的辅助槽时取最左侧的空槽；
    /// 左侧（含自身）无空槽时才落到被点击的槽位本身。
    /// 例外：点击第 3 / 5 专属辅助槽（或该槽当前装有专属辅助）时直接落在该槽，便于装配华贵 / 崇高专属辅助。
    /// </summary>
    private static SkillNodeViewModel ResolveSupportTargetNode(SkillSlotRowViewModel row, SkillNodeViewModel clicked)
        => SkillSupportRules.IsExclusiveSupportSlot(clicked.Column)
            || (clicked.SupportSkill is { } current && SkillSupportRules.RequiredSlotIndex(current) is not null)
            ? clicked
            : row.Nodes.Take(clicked.Column + 1).FirstOrDefault(n => n.SupportSkill is null) ?? clicked;

    private void OnPickerItemSelected(SkillPickerItemViewModel item)
    {
        if (_pickerRow is null || item.IsUnavailable)
        {
            return;
        }

        if (_pickerNode is not null)
        {
            SkillNodeViewModel target = _pickerTargetNode ?? _pickerNode;
            if (item.Skill.IsSpecialSupport)
            {
                // 专属辅助（华贵 / 崇高）：先关闭选择弹窗并弹出配置弹窗选择等级 / T 阶 / roll 值，
                // 确认后才写入 Loadout（取消则不改动当前槽位）
                IsPickerOpen = false;
                OpenSpecialSupportDialog(
                    target,
                    item.Skill,
                    SkillRules.SpecialSupportDefaultLevel,
                    item.Skill.DefaultTier,
                    null,
                    isEdit: false);
                return;
            }

            Loadout.SetSupport(_pickerRow.IsPassive, _pickerRow.RowIndex, target.Column, item.Skill.Id);
            target.SetSupport(item.Skill);
            SetHighlight(target);
            RefreshEnergy();
            // 辅助技能变化会影响计算页（如封印转化改变魔力 / 生命封印、辅助增伤 / 效果数值），必须通知刷新
            _state.NotifySkillsChanged();
        }
        else
        {
            // 直接切换主技能：保留仍兼容的辅助技能；不兼容的辅助由 SkillLoadout 清理并同步回界面。
            Loadout.SetSkill(_pickerRow.IsPassive, _pickerRow.RowIndex, item.Skill.Id);
            _pickerRow.SetSkill(item.Skill);
            SyncRowSupportsFromLoadout(_pickerRow);
            RefreshEnergy();
            _state.NotifySkillsChanged();
        }

        IsPickerOpen = false;
    }

    /// <summary>把指定行辅助槽的界面状态同步为 Loadout 当前值（主技能切换后清理不兼容辅助）。</summary>
    private void SyncRowSupportsFromLoadout(SkillSlotRowViewModel row)
    {
        foreach (SkillNodeViewModel node in row.Nodes)
        {
            string? supportId = Loadout.GetSupport(row.IsPassive, row.RowIndex, node.Column);
            Skill? support = supportId is { Length: > 0 } ? Database.Find(supportId) : null;
            if (string.Equals(node.SupportSkill?.Id, support?.Id, StringComparison.Ordinal))
            {
                continue;
            }

            node.SetSupport(support);
            if (support is not null)
            {
                node.SetSkillLevelSilent(Loadout.GetSupportLevel(row.IsPassive, row.RowIndex, node.Column));
                node.SetSupportTierSilent(Loadout.GetSupportTier(row.IsPassive, row.RowIndex, node.Column));
                node.SetSupportRollsSilent(Loadout.GetSupportRolls(row.IsPassive, row.RowIndex, node.Column));
            }
        }
    }

    /// <summary>清空主技能槽，并连带清空该行全部辅助技能槽（右键快捷清空与弹窗「清空该槽」共用）。</summary>
    /// <remarks>
    /// 第 1 主动栏设有当前角色默认技能时不会留空：<see cref="SkillLoadout.SetSkill"/> 会回填默认技能并保留辅助技能，
    /// 这里按 Loadout 实际结果回写界面（未清掉的辅助槽保持原显示与等级）。
    /// </remarks>
    public void ClearMainSkillSlot(SkillSlotRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Loadout.SetSkill(row.IsPassive, row.RowIndex, null);
        Skill? currentSkill = Loadout.GetSkill(row.IsPassive, row.RowIndex) is { } currentId
            ? Database.Find(currentId)
            : null;
        row.SetSkill(currentSkill);
        foreach (SkillNodeViewModel node in row.Nodes)
        {
            if (Loadout.GetSupport(row.IsPassive, row.RowIndex, node.Column) is null)
            {
                node.SetSupport(null);
            }
        }

        _state.NotifySkillsChanged();
        OnPropertyChanged(nameof(HasPickerSelection));
        RefreshEnergy();
    }

    /// <summary>按英雄切换 / 初始化第 1 主动技能栏默认技能：更新回填目标并把默认技能写入第 1 主动栏。</summary>
    /// <summary>从共享 <see cref="BuildState.Skills"/> 重新同步全部主动/被动行的主技能、等级与辅助槽 UI（导入配置后调用，不改动底层装配）。</summary>
    public void ReloadFromState()
    {
        ClosePicker();
        CloseSpecialSupportDialog();
        foreach (SkillSlotRowViewModel row in ActiveSkillRows.Concat(PassiveSkillRows))
        {
            Skill? skill = Loadout.GetSkill(row.IsPassive, row.RowIndex) is { Length: > 0 } sid ? Database.Find(sid) : null;
            row.SetSkill(skill);
            if (skill is not null)
            {
                row.SetSkillLevelSilent(Loadout.GetSkillLevel(row.IsPassive, row.RowIndex));
            }

            foreach (SkillNodeViewModel node in row.Nodes)
            {
                Skill? support = Loadout.GetSupport(row.IsPassive, row.RowIndex, node.Column) is { Length: > 0 } supportId
                    ? Database.Find(supportId)
                    : null;
                node.SetSupport(support);
                if (support is not null)
                {
                    node.SetSkillLevelSilent(Loadout.GetSupportLevel(row.IsPassive, row.RowIndex, node.Column));
                    node.SetSupportTierSilent(Loadout.GetSupportTier(row.IsPassive, row.RowIndex, node.Column));
                    node.SetSupportRollsSilent(Loadout.GetSupportRolls(row.IsPassive, row.RowIndex, node.Column));
                }
            }
        }

        RefreshEnergy();
        OnPropertyChanged(nameof(HasPickerSelection));
    }

    private void ApplyHeroDefaultFirstSkill(string? heroId)
    {
        Skill? skill = HeroDefaultSkills.ResolveForHeroId(heroId, Database);
        if (skill is null)
        {
            return;
        }

        Loadout.SetFirstActiveDefaultSkill(skill.Id, applyNow: true);
        ActiveSkillRows[0].SetSkill(skill);
        _state.NotifySkillsChanged();
        OnPropertyChanged(nameof(HasPickerSelection));
        RefreshEnergy();
    }

    /// <summary>只清空指定辅助技能槽。</summary>
    public void ClearSupportSlot(SkillNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        Loadout.SetSupport(node.Row.IsPassive, node.Row.RowIndex, node.Column, null);
        node.SetSupport(null);
        RefreshEnergy();
        _state.NotifySkillsChanged();
    }

    private void ClearPickerSelection()
    {
        if (_pickerRow is null)
        {
            return;
        }

        if (_pickerNode is not null)
        {
            ClearSupportSlot(_pickerTargetNode ?? _pickerNode);
        }
        else
        {
            ClearMainSkillSlot(_pickerRow);
        }

        IsPickerOpen = false;
    }

    private void ClosePicker() => IsPickerOpen = false;

    private void SetHighlight(SkillNodeViewModel node)
    {
        if (ReferenceEquals(_highlightedNode, node))
        {
            return;
        }

        if (_highlightedNode is not null)
        {
            _highlightedNode.IsHighlighted = false;
        }

        _highlightedNode = node;
        node.IsHighlighted = true;
    }

    // ==================== 点伤类型 / 关联属性（保留原有逻辑） ====================

    private void SetKind(DamageKind kind)
    {
        if (_state.DamageKind == kind)
        {
            return;
        }

        _state.DamageKind = kind;
        RefreshKindDependent();
    }

    private void SetAttribute(GameAttribute attribute, bool selected)
    {
        GameAttribute next = selected
            ? _state.SkillAttributes | attribute
            : _state.SkillAttributes & ~attribute;
        if (next == _state.SkillAttributes)
        {
            return;
        }

        _state.SkillAttributes = next;
        OnPropertyChanged(nameof(UsesStrength));
        OnPropertyChanged(nameof(UsesDexterity));
        OnPropertyChanged(nameof(UsesIntelligence));
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuildState.Level))
        {
            RefreshEnergy();
        }
        else if (e.PropertyName == nameof(BuildState.DamageKind))
        {
            RefreshKindDependent();
        }
        else if (e.PropertyName == nameof(BuildState.SkillAttributes))
        {
            OnPropertyChanged(nameof(UsesStrength));
            OnPropertyChanged(nameof(UsesDexterity));
            OnPropertyChanged(nameof(UsesIntelligence));
        }
        else if (e.PropertyName == nameof(BuildState.SelectedHeroId))
        {
            ApplyHeroDefaultFirstSkill(_state.SelectedHeroId);
        }
        else if (e.PropertyName == nameof(BuildState.Talents))
        {
            // 2027-01-02 博闻强识：天赋核心选择变化可能切换「主动技能槽可装备贯注技能」；
            // BuildState 已先按新状态清空/保留主动槽贯注技能，此处仅在解锁状态变化时重新同步技能行 UI
            bool unlocked = Loadout.FocusInActiveSlotsUnlocked;
            if (unlocked != _focusInActiveSlotUnlocked)
            {
                _focusInActiveSlotUnlocked = unlocked;
                ReloadFromState();
            }
        }
    }

    private void RefreshKindDependent()
    {
        OnPropertyChanged(nameof(IsAttack));
        OnPropertyChanged(nameof(IsSpell));
        OnPropertyChanged(nameof(IsDot));
        OnPropertyChanged(nameof(IsHitDamage));
        OnPropertyChanged(nameof(BaseDamageLabel));
        OnPropertyChanged(nameof(SpeedLabel));
        OnPropertyChanged(nameof(KindHint));
    }
}
