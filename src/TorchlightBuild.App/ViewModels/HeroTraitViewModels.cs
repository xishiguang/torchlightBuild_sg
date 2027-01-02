using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.App.ViewModels;

/// <summary>选择英雄特性弹窗里的一张特性卡片（头像 + 简称序号如「枪 II」+ 特性流派名 + 实现状态徽标「已完成 / 未实现」）。</summary>
public sealed class HeroOptionViewModel : ObservableObject
{
    private bool _isCurrent;
    private string _cardTitle = string.Empty;

    public HeroOptionViewModel(Hero hero, Action<HeroOptionViewModel> onSelect)
    {
        Hero = hero;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public Hero Hero { get; }

    public ICommand SelectCommand { get; }

    public string DisplayName => Hero.DisplayName;

    /// <summary>卡片主标题，如「枪 II」「药 I」（由选择弹窗按角色简称与官方顺序生成）。</summary>
    public string CardTitle
    {
        get => _cardTitle;
        set => SetProperty(ref _cardTitle, value);
    }

    /// <summary>卡片副标题：特性流派名，如「至暗掠影」。</summary>
    public string TraitName => Hero.TraitName;

    public string MechanicLabel => Hero.IsTree ? "树状特性" : Hero.HasTraitCategories ? "大/小特性" : "四选一特性";

    public bool IsTree => Hero.IsTree;

    /// <summary>该英雄特性的计算是否已实现（已实现 = 「已完成」绿色徽标，否则 = 「未实现」灰色徽标）。</summary>
    public bool IsImplemented => HeroImplementation.IsImplemented(Hero);

    /// <summary>实现状态文案：已完成 / 未实现。</summary>
    public string ImplementationLabel => HeroImplementation.LabelFor(Hero);

    public string ToolTipText => $"{Hero.DisplayName}\n{MechanicLabel} · {ImplementationLabel} · 点击选择";

    /// <summary>是否为当前已选英雄特性（绿色边框 + 右上角 ✔ 角标）。</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }

    public ImageBrush? PortraitBrush => AssetImages.HeroPortraitBrush(Hero.Portrait);

    /// <summary>按角色名称 / 特性流派名搜索：单个关键词是否命中（不区分大小写）。</summary>
    public bool Matches(string keyword) => DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}

/// <summary>普通英雄的基础特性（需求等级 1：四个互斥选择之一，默认激活；界面上默认点亮）。</summary>
public sealed class BaseTraitViewModel : ObservableObject
{
    private string _name = string.Empty;
    private ImageBrush? _iconBrush;
    private IReadOnlyList<string> _lines = Array.Empty<string>();
    private string _toolTipText = string.Empty;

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

    /// <summary>悬停基础特性光球时显示的完整效果说明。</summary>
    public string ToolTipText
    {
        get => _toolTipText;
        private set => SetProperty(ref _toolTipText, value);
    }

    public void Update(HeroTrait? trait, int rank)
    {
        if (trait is null)
        {
            Name = string.Empty;
            IconBrush = null;
            Lines = Array.Empty<string>();
            ToolTipText = string.Empty;
            return;
        }

        Name = trait.Name;
        IconBrush = AssetImages.TraitIconBrush(trait.Icon);
        Lines = trait.LinesAt(rank);
        string lines = string.Join("\n", Lines);
        ToolTipText = string.IsNullOrEmpty(lines)
            ? $"{trait.Name} · 基础特性（需求等级 1 · 默认激活）"
            : $"{trait.Name} · 基础特性（需求等级 1 · 默认激活）\n{lines}";
    }
}

/// <summary>
/// 普通英雄星座面板上的一个候选特性节点（六边形）：可点选 / 同组替换 / 再次点击取消。
/// 节点坐标是设计画布（<see cref="CharacterViewModel.TraitCanvasWidth"/> × <see cref="CharacterViewModel.TraitCanvasHeight"/>）上的绝对坐标。
/// </summary>
public sealed class TraitOptionViewModel : ObservableObject
{
    /// <summary>六边形节点设计宽度。</summary>
    public const double NodeWidth = 70;

    /// <summary>六边形节点设计高度。</summary>
    public const double NodeHeight = 62;

    private bool _isSelected;
    private bool _isLocked;
    private string _stateHint = string.Empty;
    private string _toolTipText = string.Empty;

    public TraitOptionViewModel(HeroTrait trait, double left, double top, Action<TraitOptionViewModel> onClick)
    {
        Trait = trait;
        Left = left;
        Top = top;
        ClickCommand = new RelayCommand(() => onClick(this));
    }

    public HeroTrait Trait { get; }

    public ICommand ClickCommand { get; }

    public string Name => Trait.Name;

    public ImageBrush? IconBrush => AssetImages.TraitIconBrush(Trait.Icon);

    /// <summary>节点左上角在设计画布上的 X 坐标。</summary>
    public double Left { get; }

    /// <summary>节点左上角在设计画布上的 Y 坐标。</summary>
    public double Top { get; }

    public double CenterX => Left + NodeWidth / 2.0;

    public double CenterY => Top + NodeHeight / 2.0;

    /// <summary>是否已点亮（界面高亮 + 取消锁标）。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        private set => SetProperty(ref _isSelected, value);
    }

    /// <summary>是否不可点选（等级不足、对应追忆未携带或特性点已用完且本组未选）。</summary>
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

    /// <summary>节点状态小字：「已点亮 / 可选 / 需 45 级 / 需携带「本源的追忆」/ 特性点已用完」。</summary>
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

    public void Refresh(HeroTraitSelection selection, int rank, string levelNote = "")
    {
        HeroTraitState state = selection.GetState(Trait);
        IsSelected = state == HeroTraitState.Selected;
        IsLocked = state is HeroTraitState.LevelLocked or HeroTraitState.PointsExhausted or HeroTraitState.MemoryLocked;
        string memoryName = selection.Hero.MemoryKindForTrait(Trait)?.DisplayName() ?? "对应追忆";
        StateHint = state switch
        {
            HeroTraitState.Selected => "已点亮",
            HeroTraitState.LevelLocked => $"需 {Trait.RequiredLevel} 级",
            HeroTraitState.MemoryLocked => $"需携带「{memoryName}」",
            HeroTraitState.PointsExhausted => "特性点已用完",
            HeroTraitState.PrerequisiteLocked => "需先点亮前置",
            _ => "可选",
        };
        string lines = string.Join("\n", Trait.LinesAt(rank));
        string head = $"{Trait.Name}（需求等级 {Trait.RequiredLevel}）· {StateHint}";
        if (!string.IsNullOrEmpty(levelNote))
        {
            head += "\n" + levelNote;
        }

        ToolTipText = string.IsNullOrEmpty(lines) ? head : head + "\n" + lines;
    }
}

/// <summary>
/// 普通英雄某一组（需求等级 45 / 60 / 75）对应的星座列：中央图标徽章 + 该组候选节点。
/// 每组由其对应追忆激活（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进），特性等级也由同一追忆决定。
/// </summary>
public sealed class TraitColumnViewModel : ObservableObject
{
    /// <summary>中央圆形徽章直径。</summary>
    public const double MedallionSize = 62;

    /// <summary>底部激活说明胶囊宽度（画布坐标，居中于本列）。</summary>
    public const double CaptionWidth = 156;

    /// <summary>底部激活说明胶囊在设计画布上的顶部 Y 坐标。</summary>
    public const double CaptionTopY = 356;

    private readonly Action<TraitColumnViewModel> _onCenterClick;
    private ImageBrush? _centerIconBrush;
    private string _centerName = string.Empty;
    private string _centerStateHint = string.Empty;
    private string _centerToolTipText = string.Empty;
    private bool _hasSelection;
    private bool _centerIsLocked;
    private int _rank = 1;
    private string _levelNote = string.Empty;
    private string _activationText = MissingTraitText;

    /// <summary>该组未选择特性时列底部显示的红字提示。</summary>
    public const string MissingTraitText = "未选择特性";

    public TraitColumnViewModel(
        int index,
        HeroTraitGroup group,
        MemoryKind? memoryKind,
        double centerX,
        double centerY,
        IReadOnlyList<TraitOptionViewModel> options,
        Action<TraitColumnViewModel> onCenterClick)
    {
        Index = index;
        RequiredLevel = group.RequiredLevel;
        Category = group.Category;
        MemoryKind = memoryKind;
        IsForced = group.IsForced;
        Hint = group.IsForced
            ? (group.IsCategorized ? $"{CategoryLabel} · 唯一候选" : "唯一候选")
            : (group.IsCategorized ? $"{CategoryLabel} {group.Traits.Count} 选 1" : $"{group.Traits.Count} 选 1");
        CenterX = centerX;
        CenterY = centerY;
        Options = options;
        _onCenterClick = onCenterClick;
        CenterClickCommand = new RelayCommand(() => _onCenterClick(this));
    }

    /// <summary>第几组特性（普通英雄 1 / 2 / 3；创想鬼才 45 大 / 45 小 / 60 大 / 60 小 / 75 大 / 75 小 共 6 组）。</summary>
    public int Index { get; }

    public int RequiredLevel { get; }

    /// <summary>该组特性分类：普通英雄为未分类；创想鬼才为大特性 / 小特性。</summary>
    public HeroTraitCategory Category { get; }

    public bool IsCategorized => Category != HeroTraitCategory.None;

    /// <summary>分类名：大特性 / 小特性；未分类为空字符串。</summary>
    public string CategoryLabel => Category.DisplayName();

    /// <summary>激活该组的追忆（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进）；异常数据下可能为 null。</summary>
    public MemoryKind? MemoryKind { get; }

    /// <summary>激活该组的追忆全名，例如「本源的追忆」。</summary>
    public string MemoryName => MemoryKind?.DisplayName() ?? string.Empty;

    /// <summary>组标签上的追忆简称：本源 / 守己 / 奋进。</summary>
    public string MemoryShortName => MemoryKind?.ShortName() ?? string.Empty;

    /// <summary>组标签上的需求等级文字：普通英雄「45级」；创想鬼才带分类「45级 · 大特性 / 小特性」。</summary>
    public string RequiredLevelText => IsCategorized ? $"{RequiredLevel}级 · {CategoryLabel}" : $"{RequiredLevel}级";

    /// <summary>统一特性图里组标签（分支节点）的尺寸与左上角坐标。</summary>
    public const double GroupLabelWidth = 90;

    public const double GroupLabelHeight = 44;

    public double GroupLabelLeft => CenterX - GroupLabelWidth / 2.0;

    public double GroupLabelTop => CenterY - GroupLabelHeight / 2.0;

    /// <summary>列底部说明：当前选择的特性名称；未选择时显示「未选择特性」（红字提醒）。</summary>
    public string ActivationText
    {
        get => _activationText;
        private set => SetProperty(ref _activationText, value);
    }

    /// <summary>激活说明 / 悬停提示：该组由对应追忆激活，等级也由该追忆决定。</summary>
    public string ActivationNote => MemoryKind is null
        ? string.Empty
        : $"需求等级 {RequiredLevel} 的{(IsCategorized ? $"{CategoryLabel}组" : "互斥特性组")}由「{MemoryName}」激活；该追忆只影响需求等级 {RequiredLevel} 的特性，其特性等级 = 基础 1 级 + 追忆强化等级加成（30 / 50 级各 +1）+ 该追忆词条「英雄特性等级」固定值。"
          + (IsCategorized ? "同等级大特性与小特性各选 1 个、互不排斥。" : string.Empty);

    public bool IsForced { get; }

    /// <summary>组选择规则：「2 选 1」「唯一候选」。</summary>
    public string Hint { get; }

    public string Title => $"特性 {Index} · 需求等级 {RequiredLevel}";

    public IReadOnlyList<TraitOptionViewModel> Options { get; }

    public double CenterX { get; }

    public double CenterY { get; }

    public double CenterLeft => CenterX - MedallionSize / 2.0;

    public double CenterTop => CenterY - MedallionSize / 2.0;

    /// <summary>底部激活说明胶囊在设计画布上的左上角坐标（水平居中于本列徽章）。</summary>
    public double CaptionLeft => CenterX - CaptionWidth / 2.0;

    public double CaptionTop => CaptionTopY;

    /// <summary>该列（对应追忆）的特性等级：基础 1 级 + 对应追忆提供的加成（不超过英雄最高档）。</summary>
    public int Rank
    {
        get => _rank;
        private set
        {
            if (SetProperty(ref _rank, value))
            {
                OnPropertyChanged(nameof(LevelText));
            }
        }
    }

    /// <summary>徽章右下角显示的等级角标，例如「Lv.2」。</summary>
    public string LevelText => $"Lv.{_rank}";

    /// <summary>特性等级构成说明（悬停徽章 / 等级角标时显示），例如「特性等级 2（基础 1 + 守己的追忆 30 级 +1）」。</summary>
    public string LevelNote
    {
        get => _levelNote;
        private set => SetProperty(ref _levelNote, value);
    }

    /// <summary>等级角标在设计画布上的左上角坐标（贴在徽章右下角）。</summary>
    public double LevelLeft => CenterX + 8;

    public double LevelTop => CenterY + 12;

    /// <summary>点击中央徽章：未选择时点亮预览特性，已点亮时切换取消（唯一候选不可取消）。</summary>
    public ICommand CenterClickCommand { get; }

    /// <summary>中央徽章显示的图标：已选特性图标；未选时显示该组第一个特性图标作为预览（不再显示 + 号）。</summary>
    public ImageBrush? CenterIconBrush
    {
        get => _centerIconBrush;
        private set => SetProperty(ref _centerIconBrush, value);
    }

    public string CenterName
    {
        get => _centerName;
        private set => SetProperty(ref _centerName, value);
    }

    /// <summary>中央徽章的简短状态：「已点亮 / 未选择 / 需 45 级」。</summary>
    public string CenterStateHint
    {
        get => _centerStateHint;
        private set => SetProperty(ref _centerStateHint, value);
    }

    /// <summary>该组是否已有选中的特性（决定中央徽章是否点亮）。</summary>
    public bool HasSelection
    {
        get => _hasSelection;
        private set => SetProperty(ref _hasSelection, value);
    }

    /// <summary>该组是否因角色等级不足而锁定。</summary>
    public bool CenterIsLocked
    {
        get => _centerIsLocked;
        private set
        {
            if (SetProperty(ref _centerIsLocked, value))
            {
                OnPropertyChanged(nameof(CenterCanClick));
            }
        }
    }

    public bool CenterCanClick => !_centerIsLocked;

    public string CenterToolTipText
    {
        get => _centerToolTipText;
        private set => SetProperty(ref _centerToolTipText, value);
    }

    public void Refresh(HeroTraitSelection selection, int rank, string levelNote = "")
    {
        Rank = rank;
        LevelNote = levelNote;
        foreach (TraitOptionViewModel option in Options)
        {
            option.Refresh(selection, rank, levelNote);
        }

        TraitOptionViewModel? selected = Options.FirstOrDefault(o => o.IsSelected);
        TraitOptionViewModel? preview = selected ?? Options.FirstOrDefault();

        HasSelection = selected is not null;
        ActivationText = selected?.Name ?? MissingTraitText;
        CenterIconBrush = preview?.IconBrush;
        CenterName = preview?.Name ?? string.Empty;
        HeroTraitState previewState = preview is null ? HeroTraitState.Available : selection.GetState(preview.Trait);
        CenterIsLocked = preview is null || previewState is HeroTraitState.LevelLocked or HeroTraitState.MemoryLocked;
        CenterStateHint = selected is not null
            ? "已点亮"
            : previewState switch
            {
                HeroTraitState.MemoryLocked => $"需携带{MemoryName}",
                HeroTraitState.LevelLocked => $"需 {RequiredLevel} 级",
                _ => "未选择",
            };

        if (preview is null)
        {
            CenterToolTipText = string.Empty;
            return;
        }

        HeroTraitState state = selection.GetState(preview.Trait);
        string stateText = state switch
        {
            HeroTraitState.Selected => IsForced
                ? "已点亮（唯一候选，自动生效）"
                : "已点亮：再次点击可取消",
            HeroTraitState.MemoryLocked => $"未激活：需携带「{MemoryName}」（{MemoryKind?.ShortName()}追忆只影响 {RequiredLevel} 级特性）",
            HeroTraitState.LevelLocked => $"角色等级不足：需 {preview.Trait.RequiredLevel} 级",
            HeroTraitState.PointsExhausted => "特性点已用完",
            _ => $"未选择：点击点亮「{preview.Trait.Name}」",
        };
        string lines = string.Join("\n", preview.Trait.LinesAt(rank));
        string head = $"{preview.Trait.Name}（需求等级 {preview.Trait.RequiredLevel}）· {stateText}";
        if (!string.IsNullOrEmpty(levelNote))
        {
            head += "\n" + levelNote;
        }

        CenterToolTipText = string.IsNullOrEmpty(lines) ? head : head + "\n" + lines;
    }
}

/// <summary>
/// 普通英雄星座面板上的连线（候选节点 → 中央徽章），呈轻微弧线；选中该特性时高亮，并在线段中部显示光点。
/// </summary>
public sealed class TraitLinkViewModel : ObservableObject
{
    private bool _isActive;

    public TraitLinkViewModel(string traitId, double x1, double y1, double x2, double y2, double bend)
    {
        TraitId = traitId;

        double dx = x2 - x1;
        double dy = y2 - y1;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.001)
        {
            length = 1;
        }

        // 沿弦的法线方向偏移得到控制点，形成柔和的弧线
        double controlX = (x1 + x2) / 2.0 + (-dy / length) * bend;
        double controlY = (y1 + y2) / 2.0 + (dx / length) * bend;

        var figure = new PathFigure { StartPoint = new Point(x1, y1), IsClosed = false, IsFilled = false };
        figure.Segments.Add(new QuadraticBezierSegment(new Point(controlX, controlY), new Point(x2, y2), true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        Geometry = geometry;

        // 二次贝塞尔曲线 t = 0.5 处的点（线上光点位置）
        double dotX = 0.25 * x1 + 0.5 * controlX + 0.25 * x2;
        double dotY = 0.25 * y1 + 0.5 * controlY + 0.25 * y2;
        DotLeft = dotX - 4;
        DotTop = dotY - 4;
    }

    /// <summary>连线对应的特性 id（该特性被点亮时连线高亮）。</summary>
    public string TraitId { get; }

    public Geometry Geometry { get; }

    public double DotLeft { get; }

    public double DotTop { get; }

    public bool IsActive
    {
        get => _isActive;
        set => SetProperty(ref _isActive, value);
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

    public TraitNodeViewModel(HeroTrait trait, double left, double top, double size, Action<TraitNodeViewModel> onClick, bool isTree = true)
    {
        Trait = trait;
        Left = left;
        Top = top;
        Size = size;
        IsTreeHero = isTree;
        ClickCommand = new RelayCommand(() => onClick(this));
    }

    /// <summary>所属英雄是否为树状特性（仅影响节点提示中的点亮 / 消耗说明，不影响选择规则）。</summary>
    public bool IsTreeHero { get; }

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

    /// <summary>节点上名称标签的字号：基础特性节点更大（112px）；小节点按名称长度自适应，长名缩小字号保证两行内放下。</summary>
    public double NameFontSize
    {
        get
        {
            if (Size >= 100)
            {
                return 13;
            }

            return Trait.Name.Length >= 7 ? 9 : 10.5;
        }
    }

    /// <summary>节点底部名称铭牌（椭圆）宽度：按节点直径取比例，保证椭圆整体落在圆形节点内。</summary>
    public double NamePlateWidth => Size >= 100 ? 84 : 64;

    /// <summary>节点底部名称铭牌（椭圆）高度。</summary>
    public double NamePlateHeight => Size >= 100 ? 46 : 40;

    /// <summary>节点底部名称铭牌的外边距（贴住圆底再略上收）。</summary>
    public Thickness NamePlateMargin => new(0, 0, 0, Size >= 100 ? 4 : 2);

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

    public bool IsLocked => _state is HeroTraitState.LevelLocked or HeroTraitState.PrerequisiteLocked or HeroTraitState.PointsExhausted or HeroTraitState.MemoryLocked;

    public string StateText => DescribeState(_state, Trait, _pointsTotal, IsTreeHero);

    public string ToolTipText
    {
        get
        {
            string lines = string.Join("\n", Trait.LinesAt(_rank));
            string head = $"{Trait.Name} · {StateText}";
            if (!string.IsNullOrEmpty(_levelNote))
            {
                head += "\n" + _levelNote;
            }

            return string.IsNullOrEmpty(lines) ? head : head + "\n" + lines;
        }
    }

    private int _rank = 1;
    private string _levelNote = string.Empty;
    private int _pointsTotal = HeroTraitSelection.MaxPoints;

    public void Refresh(HeroTraitSelection selection, int rank, string levelNote = "")
    {
        _rank = rank;
        _levelNote = levelNote;
        _pointsTotal = selection.PointsTotal;
        State = selection.GetState(Trait);
        OnPropertyChanged(nameof(ToolTipText));
    }

    internal static string DescribeState(
        HeroTraitState state,
        HeroTrait trait,
        int pointsTotal = HeroTraitSelection.MaxPoints,
        bool isTree = true) => !isTree
        ? state switch
        {
            HeroTraitState.Base => "基础特性 · 默认激活",
            HeroTraitState.Selected => "已激活（同组互斥）",
            HeroTraitState.Available => "可激活：点击选择（不消耗特性点）",
            HeroTraitState.LevelLocked => $"角色等级不足：需 {trait.RequiredLevel} 级",
            HeroTraitState.MemoryLocked => "未携带对应追忆，特性组未激活",
            _ => string.Empty,
        }
        : state switch
        {
            HeroTraitState.Base => "基础特性 · 默认激活",
            HeroTraitState.Selected => "已点亮（再次点击取消并级联取消后续）",
            HeroTraitState.Available => "可点亮：点击消耗 1 点特性点",
            HeroTraitState.LevelLocked => $"角色等级不足：需 {trait.RequiredLevel} 级",
            HeroTraitState.PrerequisiteLocked => "需先点亮前置特性",
            HeroTraitState.PointsExhausted => $"特性点已用完（{pointsTotal} / {pointsTotal}）",
            HeroTraitState.MemoryLocked => "未携带对应追忆，特性组未激活",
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
    private string _levelText = string.Empty;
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

    /// <summary>当前查看节点的特性等级构成说明（如「特性等级 2（基础 1 + 守己的追忆 30 级 +1）」）。</summary>
    public string LevelText
    {
        get => _levelText;
        private set => SetProperty(ref _levelText, value);
    }

    public IReadOnlyList<string> Lines
    {
        get => _lines;
        private set => SetProperty(ref _lines, value);
    }

    public void Update(HeroTrait trait, string stateText, int rank, string levelNote = "", string requiredText = "")
    {
        Name = trait.Name;
        IconBrush = AssetImages.TraitIconBrush(trait.Icon);
        RequiredText = string.IsNullOrEmpty(requiredText) ? $"需求等级 {trait.RequiredLevel}" : requiredText;
        StateText = stateText;
        LevelText = levelNote;
        Lines = trait.LinesAt(rank);
    }
}
