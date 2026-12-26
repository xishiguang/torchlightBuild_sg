using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Affix;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「角色」页：左侧 1/3 为角色选择 + 角色大图（28 个英雄，含特殊树状特性英雄）；
/// 右侧 2/3 上下分割：上 1/3 为「追忆选择」（0 ~ 3 四个槽位），下 2/3 为英雄特性选择。
/// <para>
/// 选人、点特性、改特性等级、改角色等级后，都会把最新的 <see cref="HeroTraitSelection"/>
/// 或变更通知写入 <see cref="BuildState"/>，供「计算」页实时重算。
/// </para>
/// </summary>
public sealed class CharacterViewModel : ObservableObject, IDisposable
{
    // 树状画布的设计坐标系宽度：实际显示由界面 Viewbox 等比缩放到可用区域
    private const double TreeCanvasDefaultWidth = 760;
    private const int MemorySlotCount = 4;

    private readonly BuildState _state;
    private readonly HeroDatabase _database;
    private readonly AffixLibrary _affixLibrary = AffixLibrary.CreateWithSeedData();

    private Hero _currentHero = null!;
    private HeroTraitSelection _selection = null!;
    private HeroTrait? _focusedTreeTrait;
    private bool _isHeroPickerOpen;
    private double _treeCanvasHeight = 320;
    private int _focusedRank = 1;
    private int _selectedMemorySlot;

    public CharacterViewModel(BuildState state, HeroDatabase database)
    {
        _state = state;
        _database = database;

        Heroes = _database.Heroes.Select(h => new HeroOptionViewModel(h, OnHeroOptionSelected)).ToList();
        TraitGroups = new ObservableCollection<TraitGroupViewModel>();
        TreeNodes = new ObservableCollection<TraitNodeViewModel>();
        TreeEdges = new ObservableCollection<TraitEdgeViewModel>();
        RankChoices = new ObservableCollection<RankChoiceViewModel>();
        TreeDetail = new TraitDetailViewModel();
        BaseTrait = new BaseTraitViewModel();
        MemorySlots = Enumerable.Range(0, MemorySlotCount)
            .Select(i => new MemorySlotViewModel(i, OnMemorySlotSelected))
            .ToList();
        RefreshMemorySlots();

        PreviousHeroCommand = new RelayCommand(() => StepHero(-1));
        NextHeroCommand = new RelayCommand(() => StepHero(+1));

        Hero initial = _database.Find(state.SelectedHeroId) ?? _database.Heroes[0];
        _state.HeroTraitRank = Math.Clamp(5, 1, Math.Max(1, initial.MaxTier));
        LoadHero(initial);

        _state.PropertyChanged += OnStatePropertyChanged;
    }

    // ---------- 角色选择 ----------

    /// <summary>共享的构建状态（角色等级输入直接绑定 <see cref="BuildState.Level"/>）。</summary>
    public BuildState State => _state;

    /// <summary>全部可选英雄（tlidb 列表顺序）。</summary>
    public IReadOnlyList<HeroOptionViewModel> Heroes { get; }

    public Hero CurrentHero => _currentHero;

    public ImageSource? Portrait => AssetImages.HeroPortrait(_currentHero.Portrait);

    public string HeroName => _currentHero.Name;

    public string TraitName => _currentHero.TraitName;

    public string HeroDescription => _currentHero.Description;

    public string RecommendedSkillText => string.IsNullOrWhiteSpace(_currentHero.RecommendedSkill) ? "—" : _currentHero.RecommendedSkill;

    public bool IsTreeHero => _currentHero.IsTree;

    public bool IsNormalHero => !_currentHero.IsTree;

    public string MechanicBadge => IsTreeHero ? "特殊 · 树状特性" : "普通 · 3 点特性";

    public string MechanicHint => IsTreeHero
        ? "树状特性：先点亮前置节点，才能点亮后续节点；3 个特性点，根节点常驻。"
        : "3 个特性点：需求等级 1 的基础特性常驻；需求等级 45 / 60 / 75 每组只能选一个。";

    /// <summary>角色选择弹层是否展开（ToggleButton 双向绑定）。</summary>
    public bool IsHeroPickerOpen
    {
        get => _isHeroPickerOpen;
        set => SetProperty(ref _isHeroPickerOpen, value);
    }

    public ICommand PreviousHeroCommand { get; }

    public ICommand NextHeroCommand { get; }

    // ---------- 特性点与特性等级 ----------

    public string PointsText => $"特性点 {_selection.PointsUsed} / {_selection.PointsTotal}";

    public int PointsUsed => _selection.PointsUsed;

    public int PointsTotal => _selection.PointsTotal;

    /// <summary>当前特性等级（1 起；通常最高 5，创想鬼才的分支特性到 6）。</summary>
    public int SelectedRank => _focusedRank;

    public ObservableCollection<RankChoiceViewModel> RankChoices { get; }

    // ---------- 普通英雄：基础特性 + 三组互斥选择 ----------

    public BaseTraitViewModel BaseTrait { get; }

    public ObservableCollection<TraitGroupViewModel> TraitGroups { get; }

    // ---------- 树状英雄：节点画布 + 当前节点详情 ----------

    public double TreeCanvasWidth => TreeCanvasDefaultWidth;

    public double TreeCanvasHeight
    {
        get => _treeCanvasHeight;
        private set => SetProperty(ref _treeCanvasHeight, value);
    }

    public ObservableCollection<TraitNodeViewModel> TreeNodes { get; }

    public ObservableCollection<TraitEdgeViewModel> TreeEdges { get; }

    public TraitDetailViewModel TreeDetail { get; }

    // ---------- 右上：追忆选择（0 ~ 3 四个槽位） ----------

    /// <summary>追忆槽位 0 / 1 / 2 / 3。</summary>
    public IReadOnlyList<MemorySlotViewModel> MemorySlots { get; }

    /// <summary>当前查看的槽位编号（0 ~ 3）。</summary>
    public int SelectedMemorySlotIndex => _selectedMemorySlot;

    /// <summary>当前槽位说明（追忆数据尚未接入，仅占位文案）。</summary>
    public string MemoryHint
        => $"当前槽位 {_selectedMemorySlot}：空槽位 · 未挂入追忆。接入后按「{AffixTags.Reminiscence}」标签从词条库过滤选择，普通词条相加、额外词条相乘。";

    public string MemoryAffixCountText
        => $"词条库「{AffixTags.Reminiscence}」标签：{_affixLibrary.FindByTag(AffixTags.Reminiscence).Count()} 条（示例）";

    public void Dispose() => _state.PropertyChanged -= OnStatePropertyChanged;

    // ---------- 内部逻辑 ----------

    private void OnMemorySlotSelected(MemorySlotViewModel slot)
    {
        if (_selectedMemorySlot == slot.Index)
        {
            return;
        }

        _selectedMemorySlot = slot.Index;
        RefreshMemorySlots();
        OnPropertyChanged(nameof(SelectedMemorySlotIndex));
        OnPropertyChanged(nameof(MemoryHint));
    }

    private void RefreshMemorySlots()
    {
        foreach (MemorySlotViewModel slot in MemorySlots)
        {
            slot.IsSelected = slot.Index == _selectedMemorySlot;
        }
    }

    private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BuildState.Level))
        {
            return;
        }

        // 角色等级变化：特性解锁状态随之变化
        _selection.SetCharacterLevel(_state.Level);
        _state.NotifyHeroTraitsChanged();
        RefreshTraitViews();
    }

    private void LoadHero(Hero hero)
    {
        _currentHero = hero;
        _state.SelectedHeroId = hero.Id;

        _focusedRank = Math.Clamp(_state.HeroTraitRank, 1, Math.Max(1, hero.MaxTier));
        _state.HeroTraitRank = _focusedRank;

        _selection = new HeroTraitSelection(hero, _state.Level);
        _focusedTreeTrait = hero.BaseTrait;

        BuildRankChoices();
        if (hero.IsTree)
        {
            BuildTree();
        }
        else
        {
            BuildGroups();
        }

        _state.HeroTraits = _selection;
        RefreshTraitViews();

        OnPropertyChanged(nameof(CurrentHero));
        OnPropertyChanged(nameof(Portrait));
        OnPropertyChanged(nameof(HeroName));
        OnPropertyChanged(nameof(TraitName));
        OnPropertyChanged(nameof(HeroDescription));
        OnPropertyChanged(nameof(RecommendedSkillText));
        OnPropertyChanged(nameof(IsTreeHero));
        OnPropertyChanged(nameof(IsNormalHero));
        OnPropertyChanged(nameof(MechanicBadge));
        OnPropertyChanged(nameof(MechanicHint));
        OnPropertyChanged(nameof(SelectedRank));
    }

    private void BuildRankChoices()
    {
        RankChoices.Clear();
        int max = Math.Max(1, _currentHero.MaxTier);
        for (int rank = 1; rank <= max; rank++)
        {
            RankChoices.Add(new RankChoiceViewModel(rank, OnRankSelected));
        }
    }

    private void BuildGroups()
    {
        TraitGroups.Clear();
        TreeNodes.Clear();
        TreeEdges.Clear();

        foreach (HeroTraitGroup group in _currentHero.ChoiceGroups)
        {
            List<TraitOptionViewModel> options = group.Traits
                .Select(t => new TraitOptionViewModel(t, OnTraitOptionClicked))
                .ToList();
            TraitGroups.Add(new TraitGroupViewModel(group.RequiredLevel, options));
        }
    }

    private void BuildTree()
    {
        TraitGroups.Clear();
        TreeNodes.Clear();
        TreeEdges.Clear();

        IReadOnlyList<double>? viewBox = _currentHero.TreeViewBox;
        HeroTrait[] positioned = _currentHero.Traits
            .Where(t => t.X.HasValue && t.Y.HasValue && t.Radius.HasValue)
            .ToArray();

        if (viewBox is null || viewBox.Count < 4 || positioned.Length == 0)
        {
            TreeCanvasHeight = 300;
            return;
        }

        double vbX = viewBox[0];
        double vbY = viewBox[1];
        double vbW = Math.Max(1, viewBox[2]);
        double vbH = Math.Max(1, viewBox[3]);
        double scale = TreeCanvasDefaultWidth / vbW;
        TreeCanvasHeight = Math.Max(140, Math.Round(vbH * scale));

        var byId = new Dictionary<string, TraitNodeViewModel>(StringComparer.Ordinal);
        foreach (HeroTrait trait in positioned)
        {
            double radius = trait.Radius!.Value * scale;
            double size = radius * 2.0;
            double left = (trait.X!.Value - vbX) * scale - radius;
            double top = (trait.Y!.Value - vbY) * scale - radius;
            var node = new TraitNodeViewModel(trait, left, top, size, OnTreeNodeClicked);
            byId[trait.Id] = node;
            TreeNodes.Add(node);
        }

        foreach (HeroTreeEdge edge in _currentHero.TreeEdges)
        {
            if (!byId.TryGetValue(edge.ParentId, out TraitNodeViewModel? parent) ||
                !byId.TryGetValue(edge.ChildId, out TraitNodeViewModel? child))
            {
                continue;
            }

            TreeEdges.Add(new TraitEdgeViewModel(
                edge.ParentId,
                edge.ChildId,
                parent.CenterX,
                parent.CenterY,
                child.CenterX,
                child.CenterY));
        }
    }

    private void OnHeroOptionSelected(HeroOptionViewModel option)
    {
        IsHeroPickerOpen = false;
        if (!ReferenceEquals(option.Hero, _currentHero))
        {
            LoadHero(option.Hero);
        }
    }

    private void StepHero(int delta)
    {
        IReadOnlyList<Hero> all = _database.Heroes;
        int index = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (ReferenceEquals(all[i], _currentHero))
            {
                index = i;
                break;
            }
        }

        int next = (index + delta + all.Count) % all.Count;
        LoadHero(all[next]);
    }

    private void OnRankSelected(RankChoiceViewModel choice)
    {
        if (_focusedRank == choice.Value)
        {
            return;
        }

        _focusedRank = choice.Value;
        _state.HeroTraitRank = choice.Value;
        RefreshTraitViews();
    }

    private void OnTraitOptionClicked(TraitOptionViewModel option)
    {
        if (option.IsSelected)
        {
            _selection.Deselect(option.Trait.Id); // 唯一候选组返回 false，保持选中
        }
        else
        {
            _selection.Select(option.Trait.Id);
        }

        _state.NotifyHeroTraitsChanged();
        RefreshTraitViews();
    }

    private void OnTreeNodeClicked(TraitNodeViewModel node)
    {
        _focusedTreeTrait = node.Trait;

        if (node.State == HeroTraitState.Selected)
        {
            _selection.Deselect(node.Trait.Id); // 级联取消后代
            _state.NotifyHeroTraitsChanged();
        }
        else if (node.State == HeroTraitState.Available)
        {
            _selection.Select(node.Trait.Id);
            _state.NotifyHeroTraitsChanged();
        }

        RefreshTraitViews();
    }

    private void RefreshTraitViews()
    {
        int rank = _focusedRank;
        OnPropertyChanged(nameof(PointsText));
        OnPropertyChanged(nameof(PointsUsed));
        OnPropertyChanged(nameof(SelectedRank));

        foreach (RankChoiceViewModel choice in RankChoices)
        {
            choice.IsSelected = choice.Value == rank;
        }

        if (_currentHero.IsTree)
        {
            foreach (TraitNodeViewModel node in TreeNodes)
            {
                node.Refresh(_selection, rank);
            }

            foreach (TraitEdgeViewModel edge in TreeEdges)
            {
                edge.IsActive = _selection.IsSelected(edge.ChildId);
            }

            UpdateTreeDetail(rank);
        }
        else
        {
            BaseTrait.Update(_currentHero.BaseTrait, rank);
            foreach (TraitGroupViewModel group in TraitGroups)
            {
                group.Refresh(_selection, rank);
            }
        }
    }

    private void UpdateTreeDetail(int rank)
    {
        HeroTrait? trait = _focusedTreeTrait ?? _currentHero.BaseTrait;
        if (trait is null)
        {
            return;
        }

        HeroTraitState state = _selection.GetState(trait);
        string stateText = state switch
        {
            HeroTraitState.Base => "基础特性 · 常驻生效",
            HeroTraitState.Selected => "已点亮：再次点击可取消（会级联取消其后续节点）",
            HeroTraitState.Available => "可点亮：点击节点消耗 1 点特性点",
            HeroTraitState.LevelLocked => $"角色等级不足：需 {trait.RequiredLevel} 级",
            HeroTraitState.PrerequisiteLocked
                => "需先点亮前置：" + string.Join("、", _currentHero.ParentsOf(trait.Id).Select(p => p.Name)),
            HeroTraitState.PointsExhausted => "特性点已用完（3 / 3）",
            _ => string.Empty,
        };

        TreeDetail.Update(trait, stateText, rank);
    }
}
