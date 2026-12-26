using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>角色选择弹窗里的一项（头像 + 角色名 + 特性流派 + 机制角标）。</summary>
public sealed class HeroOptionViewModel : ObservableObject
{
    private bool _isCurrent;

    public HeroOptionViewModel(Hero hero, Action<HeroOptionViewModel> onSelect)
    {
        Hero = hero;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public Hero Hero { get; }

    public ICommand SelectCommand { get; }

    public string DisplayName => Hero.DisplayName;

    public string MechanicLabel => Hero.IsTree ? "树状特性" : "3 点特性";

    public bool IsTree => Hero.IsTree;

    /// <summary>是否为当前已选角色（弹窗里高亮并显示「当前」角标）。</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }

    public ImageBrush? PortraitBrush => AssetImages.HeroPortraitBrush(Hero.Portrait);

    /// <summary>按角色名称搜索：单个关键词是否命中（不区分大小写）。</summary>
    public bool Matches(string keyword) => DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}

/// <summary>特性等级（1~N）的一个可选档位。</summary>
public sealed class RankChoiceViewModel : ObservableObject
{
    private bool _isSelected;

    public RankChoiceViewModel(int value, Action<RankChoiceViewModel> onSelect)
    {
        Value = value;
        Label = value.ToString();
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public int Value { get; }

    public string Label { get; }

    public ICommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>普通英雄的基础特性（需求等级 1，常驻生效，不占特性点）。</summary>
public sealed class BaseTraitViewModel : ObservableObject
{
    private string _name = string.Empty;
    private ImageBrush? _iconBrush;
    private IReadOnlyList<string> _lines = Array.Empty<string>();

    public string Name
    {
        get => _name;
        private set => SetProperty(ref _name, value);
    }

    public ImageBrush? IconBrush
    {
        get => _iconBrush;
        private set => SetProperty(ref _iconBrush, value);
    }

    public IReadOnlyList<string> Lines
    {
        get => _lines;
        private set => SetProperty(ref _lines, value);
    }

    public void Update(HeroTrait? trait, int rank)
    {
        if (trait is null)
        {
            Name = string.Empty;
            IconBrush = null;
            Lines = Array.Empty<string>();
            return;
        }

        Name = trait.Name;
        IconBrush = AssetImages.TraitIconBrush(trait.Icon);
        Lines = trait.LinesAt(rank);
    }
}

/// <summary>普通英雄某个需求等级组里的一个特性选项（可点选 / 替换 / 取消）。</summary>
public sealed class TraitOptionViewModel : ObservableObject
{
    private bool _isSelected;
    private bool _isLocked;
    private string _stateHint = string.Empty;
    private string _toolTipText = string.Empty;

    public TraitOptionViewModel(HeroTrait trait, Action<TraitOptionViewModel> onClick)
    {
        Trait = trait;
        ClickCommand = new RelayCommand(() => onClick(this));
    }

    public HeroTrait Trait { get; }

    public ICommand ClickCommand { get; }

    public string Name => Trait.Name;

    public ImageBrush? IconBrush => AssetImages.TraitIconBrush(Trait.Icon);

    /// <summary>是否已点亮（界面高亮 + 勾选态）。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        private set => SetProperty(ref _isSelected, value);
    }

    /// <summary>是否不可点选（等级不足或特性点已用完且本组未选）。</summary>
    public bool IsLocked
    {
        get => _isLocked;
        private set
        {
            if (SetProperty(ref _isLocked, value))
            {
                OnPropertyChanged(nameof(CanClick));
            }
        }
    }

    public bool CanClick => !_isLocked;

    /// <summary>选项右侧的小字状态：「已点亮 / 可选 / 需 45 级 / 特性点已用完」。</summary>
    public string StateHint
    {
        get => _stateHint;
        private set => SetProperty(ref _stateHint, value);
    }

    public string ToolTipText
    {
        get => _toolTipText;
        private set => SetProperty(ref _toolTipText, value);
    }

    public void Refresh(HeroTraitSelection selection, int rank)
    {
        HeroTraitState state = selection.GetState(Trait);
        IsSelected = state == HeroTraitState.Selected;
        IsLocked = state is HeroTraitState.LevelLocked or HeroTraitState.PointsExhausted;
        StateHint = state switch
        {
            HeroTraitState.Selected => "已点亮",
            HeroTraitState.LevelLocked => $"需 {Trait.RequiredLevel} 级",
            HeroTraitState.PointsExhausted => "特性点已用完",
            HeroTraitState.PrerequisiteLocked => "需先点亮前置",
            _ => "可选",
        };
        ToolTipText = $"{Trait.Name}（需求等级 {Trait.RequiredLevel}）· {StateHint}\n" + string.Join("\n", Trait.LinesAt(rank));
    }
}

/// <summary>普通英雄的一个「同需求等级」互斥组（45 / 60 / 75）。</summary>
public sealed class TraitGroupViewModel : ObservableObject
{
    private bool _isLocked;
    private string _hint = string.Empty;
    private bool _hasSelection;
    private string _selectedName = string.Empty;
    private string _emptyHint = string.Empty;
    private IReadOnlyList<string> _selectedLines = Array.Empty<string>();

    public TraitGroupViewModel(int requiredLevel, IReadOnlyList<TraitOptionViewModel> options)
    {
        RequiredLevel = requiredLevel;
        Options = options;
    }

    public int RequiredLevel { get; }

    public string Title => $"需求等级 {RequiredLevel}";

    public IReadOnlyList<TraitOptionViewModel> Options { get; }

    /// <summary>组说明：「2 选 1」「唯一候选 · 自动生效」「角色达到 45 级解锁」。</summary>
    public string Hint
    {
        get => _hint;
        private set => SetProperty(ref _hint, value);
    }

    /// <summary>角色等级未达到该组需求等级。</summary>
    public bool IsLocked
    {
        get => _isLocked;
        private set => SetProperty(ref _isLocked, value);
    }

    public bool HasSelection
    {
        get => _hasSelection;
        private set => SetProperty(ref _hasSelection, value);
    }

    public string SelectedName
    {
        get => _selectedName;
        private set => SetProperty(ref _selectedName, value);
    }

    /// <summary>当前选中特性在「特性等级」下的效果行。</summary>
    public IReadOnlyList<string> SelectedLines
    {
        get => _selectedLines;
        private set => SetProperty(ref _selectedLines, value);
    }

    /// <summary>该组未选中任何特性时，效果区显示的提示文案。</summary>
    public string EmptyHint
    {
        get => _emptyHint;
        private set => SetProperty(ref _emptyHint, value);
    }

    public void Refresh(HeroTraitSelection selection, int rank)
    {
        IsLocked = selection.CharacterLevel < RequiredLevel;
        Hint = IsLocked
            ? $"角色达到 {RequiredLevel} 级解锁"
            : Options.Count == 1 ? "唯一候选 · 自动生效" : $"{Options.Count} 选 1";
        EmptyHint = IsLocked
            ? $"角色达到 {RequiredLevel} 级后可选择该组特性"
            : "未选择：点击上方特性查看效果";

        foreach (TraitOptionViewModel option in Options)
        {
            option.Refresh(selection, rank);
        }

        TraitOptionViewModel? selected = Options.FirstOrDefault(o => o.IsSelected);
        HasSelection = selected is not null;
        SelectedName = selected?.Name ?? string.Empty;
        SelectedLines = selected is null ? Array.Empty<string>() : selected.Trait.LinesAt(rank);
    }
}

/// <summary>树状特性的一条连线（父 → 子）。</summary>
public sealed class TraitEdgeViewModel : ObservableObject
{
    private bool _isActive;

    public TraitEdgeViewModel(string parentId, string childId, double x1, double y1, double x2, double y2)
    {
        ParentId = parentId;
        ChildId = childId;
        X1 = x1;
        Y1 = y1;
        X2 = x2;
        Y2 = y2;
        var geometry = new LineGeometry(new Point(x1, y1), new Point(x2, y2));
        geometry.Freeze();
        Geometry = geometry;
    }

    public string ParentId { get; }

    public string ChildId { get; }

    public double X1 { get; }

    public double Y1 { get; }

    public double X2 { get; }

    public double Y2 { get; }

    /// <summary>画线用的几何（绝对坐标，冻结后可跨线程共享）。</summary>
    public Geometry Geometry { get; }

    /// <summary>子节点已点亮时高亮（表示这条前置路径生效）。</summary>
    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
    }
}

/// <summary>树状特性上的一个节点。</summary>
public sealed class TraitNodeViewModel : ObservableObject
{
    private HeroTraitState _state;

    public TraitNodeViewModel(HeroTrait trait, double left, double top, double size, Action<TraitNodeViewModel> onClick)
    {
        Trait = trait;
        Left = left;
        Top = top;
        Size = size;
        ClickCommand = new RelayCommand(() => onClick(this));
    }

    public HeroTrait Trait { get; }

    public ICommand ClickCommand { get; }

    public string Name => Trait.Name;

    public double Left { get; }

    public double Top { get; }

    /// <summary>节点直径（像素，已按画布缩放）。</summary>
    public double Size { get; }

    /// <summary>节点半径 = 圆角半径，用来把方图裁成圆形。</summary>
    public double Radius => Size / 2.0;

    /// <summary>圆形裁剪用的圆角（= 半径）。</summary>
    public CornerRadius RadiusCorner => new(Radius);

    public double CenterX => Left + Radius;

    public double CenterY => Top + Radius;

    public ImageBrush? IconBrush => AssetImages.TraitIconBrush(Trait.Icon);

    public HeroTraitState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsBase));
                OnPropertyChanged(nameof(IsSelected));
                OnPropertyChanged(nameof(IsAvailable));
                OnPropertyChanged(nameof(IsLocked));
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    public bool IsBase => _state == HeroTraitState.Base;

    public bool IsSelected => _state == HeroTraitState.Selected;

    public bool IsAvailable => _state == HeroTraitState.Available;

    public bool IsLocked => _state is HeroTraitState.LevelLocked or HeroTraitState.PrerequisiteLocked or HeroTraitState.PointsExhausted;

    public string StateText => DescribeState(_state, Trait);

    public string ToolTipText
    {
        get
        {
            string lines = string.Join("\n", Trait.LinesAt(_rank));
            return string.IsNullOrEmpty(lines)
                ? $"{Trait.Name} · {StateText}"
                : $"{Trait.Name} · {StateText}\n{lines}";
        }
    }

    private int _rank = 1;

    public void Refresh(HeroTraitSelection selection, int rank)
    {
        _rank = rank;
        State = selection.GetState(Trait);
        OnPropertyChanged(nameof(ToolTipText));
    }

    internal static string DescribeState(HeroTraitState state, HeroTrait trait) => state switch
    {
        HeroTraitState.Base => "基础特性 · 常驻生效",
        HeroTraitState.Selected => "已点亮（再次点击取消并级联取消后续）",
        HeroTraitState.Available => "可点亮：点击消耗 1 点特性点",
        HeroTraitState.LevelLocked => $"角色等级不足：需 {trait.RequiredLevel} 级",
        HeroTraitState.PrerequisiteLocked => "需先点亮前置特性",
        HeroTraitState.PointsExhausted => $"特性点已用完（{HeroTraitSelection.MaxPoints} / {HeroTraitSelection.MaxPoints}）",
        _ => string.Empty,
    };
}

/// <summary>树状英雄下方「当前查看节点」的详情面板。</summary>
public sealed class TraitDetailViewModel : ObservableObject
{
    private string _name = string.Empty;
    private ImageBrush? _iconBrush;
    private string _requiredText = string.Empty;
    private string _stateText = string.Empty;
    private IReadOnlyList<string> _lines = Array.Empty<string>();

    public string Name
    {
        get => _name;
        private set => SetProperty(ref _name, value);
    }

    public ImageBrush? IconBrush
    {
        get => _iconBrush;
        private set => SetProperty(ref _iconBrush, value);
    }

    public string RequiredText
    {
        get => _requiredText;
        private set => SetProperty(ref _requiredText, value);
    }

    public string StateText
    {
        get => _stateText;
        private set => SetProperty(ref _stateText, value);
    }

    public IReadOnlyList<string> Lines
    {
        get => _lines;
        private set => SetProperty(ref _lines, value);
    }

    public void Update(HeroTrait trait, string stateText, int rank)
    {
        Name = trait.Name;
        IconBrush = AssetImages.TraitIconBrush(trait.Icon);
        RequiredText = $"需求等级 {trait.RequiredLevel}";
        StateText = stateText;
        Lines = trait.LinesAt(rank);
    }
}
