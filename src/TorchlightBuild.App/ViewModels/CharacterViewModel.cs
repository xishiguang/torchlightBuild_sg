using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「角色」页：左侧 1/3 为角色选择 + 角色大图（28 个英雄，含特殊树状特性英雄）；
/// 右侧 2/3 上下分割：上 1/3 为「追忆选择」（0 ~ 3 四个槽位），下 2/3 为英雄特性选择。
/// <para>
/// 选人、点特性、改角色等级、调整追忆后，都会把最新的 <see cref="HeroTraitSelection"/>
/// 或变更通知写入 <see cref="BuildState"/>，供「计算」页刷新词缀列表。
/// </para>
/// <para>
/// 特性分两种（见 <see cref="HeroTraitSelection"/>）：
/// 树状特性 —— 每携带一个追忆（1 / 2 / 3）特性天赋点 +1，节点消耗点数；
/// 非树状特性 —— 每个「需求等级 + 特性分类」分组内互斥（需求等级 1 默认激活；45 / 60 / 75 分别由 本源 / 守己 / 奋进 追忆激活）；
/// 普通英雄每个需求等级 1 组；创想鬼才同等级分大特性组与小特性组，各选 1 个（共 6 组）。
/// </para>
/// <para>
/// 特性等级不再手动选择：特性的等级 = 基础 1 级 + 对应追忆提供的加成
/// （需求等级 45 ↔ 本源的追忆、60 ↔ 守己的追忆、75 ↔ 奋进的追忆；追忆等级 30 / 50 级各 +1，
/// 追忆词条「英雄特性等级」固定值直接相加，单个追忆只影响对应那一档特性）；基础特性不对应追忆，固定 1 级。
/// </para>
/// </summary>
public sealed class CharacterViewModel : ObservableObject, IDisposable
{
    // 树状画布的设计坐标系宽度：实际显示由界面 Viewbox 等比缩放到可用区域
    private const double TreeCanvasDefaultWidth = 760;
    private const int MemorySlotCount = 4;

    // 普通英雄「特性星座」设计画布：1 个基础特性光球（左）+ 3 列可选特性（中央徽章 + 候选六边形节点）
    private const double TraitCanvasW = 800;
    private const double TraitCanvasH = 400;
    private const double TraitCenterY = 196;
    private const double BaseOrbCenterX = 112;
    private const double BaseOrbDiameter = 112;
    private static readonly double[] TraitColumnXs = { 310, 470, 630 };

    // 候选节点相对本列中央徽章的偏移（六边形 70 × 62）
    private const double TraitHexSideOffsetX = 38;
    private const double TraitHexNearOffsetY = 84;
    private const double TraitHexSingleOffsetY = 112;
    private const double TraitHexFarOffsetY = 158;

    // 统一特性图（非树状英雄也使用树状节点/连线）：底部根节点 + 三组需求等级分支（45 / 60 / 75）
    private const double ChoiceCanvasWidth = 1020;
    private const double ChoiceCanvasHeight = 540;
    private const double ChoiceBaseCenterX = 510;
    private const double ChoiceBaseCenterY = 460;
    private const double ChoiceBaseSize = 112;
    private const double ChoiceGroupCenterY = 300;
    private const double ChoiceFanRadius = 135;
    private const double ChoiceTraitSize = 76;
    private static readonly double[] ChoiceGroupXs = { 180, 510, 840 };

    // 带大 / 小特性的英雄（创想鬼才）：左侧基础特性 + 3 列（45 / 60 / 75 级）× 上下两行（上 = 大特性，下 = 小特性）。
    // 每组独立成组：同等级大特性组选 1 个、小特性组选 1 个，共 6 组。
    private const double CategorizedCanvasWidth = 1040;
    private const double CategorizedCanvasHeight = 580;
    private const double CategorizedBaseCenterX = 104;
    private const double CategorizedBaseCenterY = 285;
    private const double CategorizedMajorHubY = 140;
    private const double CategorizedMinorHubY = 410;
    private const double CategorizedSingleOffsetY = 96;
    private const double CategorizedMajorFanRadius = 108;
    private const double CategorizedMinorFanRadius = 104;
    private static readonly double[] CategorizedGroupXs = { 320, 610, 900 };

    // 统一特性星系底图：以基础特性为恒星，沿用原普通英雄星图的三层椭圆星轨 + 两条大弧线 + 紫 / 蓝光晕。
    private static readonly Brush BackdropPurpleGlow = CreateRadialBrush(0xB8, 0x6D, 0x3F, 0xEA);
    private static readonly Brush BackdropBlueGlow = CreateRadialBrush(0x99, 0x46, 0x6F, 0xE8);
    private static readonly Brush BackdropGoldGlow = CreateRadialBrush(0x66, 0xF2, 0xB2, 0x4C);
    private static readonly Brush BackdropOrbitPale = CreateFrozenBrush(0xFF, 0xC4, 0xB8, 0xFF);
    private static readonly Brush BackdropOrbitBlue = CreateFrozenBrush(0xFF, 0x9D, 0xB8, 0xF0);
    private static readonly Brush BackdropOrbitDeep = CreateFrozenBrush(0xFF, 0x86, 0xA8, 0xEC);
    private static readonly Brush BackdropDotBrush = CreateFrozenBrush(0xFF, 0xD7, 0xE4, 0xFF);
    private static readonly Brush BackdropStarBrush = CreateFrozenBrush(0xFF, 0xE8, 0xB8, 0x4A);

    // 星点坐标使用画布归一化位置，保证不同英雄画布尺寸下都能铺满；低透明度、位于节点与连线之后。
    private static readonly (double X, double Y, double Size, double Opacity)[] BackdropDots =
    {
        (0.06, 0.20, 4.0, 0.55), (0.12, 0.78, 5.5, 0.55), (0.18, 0.44, 3.5, 0.48),
        (0.27, 0.12, 5.0, 0.60), (0.33, 0.86, 5.5, 0.50), (0.41, 0.30, 4.5, 0.56),
        (0.47, 0.68, 3.5, 0.50), (0.54, 0.16, 5.0, 0.66), (0.60, 0.52, 4.0, 0.48),
        (0.66, 0.88, 5.5, 0.50), (0.73, 0.20, 4.5, 0.58), (0.79, 0.62, 3.5, 0.46),
        (0.86, 0.36, 5.5, 0.56), (0.92, 0.82, 5.0, 0.58), (0.96, 0.14, 4.0, 0.60),
        (0.38, 0.58, 3.5, 0.46), (0.70, 0.40, 5.0, 0.54), (0.22, 0.92, 3.5, 0.45),
    };

    private static readonly (double X, double Y, double Size, double Angle, double Opacity)[] BackdropStars =
    {
        (0.24, 0.24, 10.0, 15, 0.72), (0.36, 0.10, 9.0, -20, 0.62), (0.44, 0.72, 11.0, 35, 0.68),
        (0.56, 0.40, 8.0, 50, 0.58), (0.62, 0.80, 10.0, -10, 0.64), (0.72, 0.16, 9.0, 25, 0.66),
        (0.80, 0.52, 11.0, -30, 0.66), (0.90, 0.66, 9.0, 10, 0.62), (0.14, 0.60, 10.0, -15, 0.62),
        (0.50, 0.92, 9.0, 20, 0.52), (0.32, 0.56, 8.0, -5, 0.48), (0.68, 0.30, 8.0, 40, 0.54),
    };

    private readonly BuildState _state;
    private readonly HeroDatabase _database;
    private readonly MemoryDatabase _memoryDb = MemoryDatabase.Default;

    private Hero _currentHero = null!;
    private HeroTraitSelection _selection = null!;
    private HeroTrait? _focusedTrait;
    private bool _isHeroPickerOpen;
    private string _heroQuery = string.Empty;
    private IReadOnlyList<HeroPickRowViewModel> _filteredHeroRows = Array.Empty<HeroPickRowViewModel>();
    private double _treeCanvasWidth = TreeCanvasDefaultWidth;
    private double _treeCanvasHeight = 320;
    private int _selectedMemorySlot;
    private IReadOnlyList<RevivalAffixRollFieldViewModel> _baseTraitSlotRollFields = Array.Empty<RevivalAffixRollFieldViewModel>();
    private string? _baseTraitSlotRollKey;
    private bool _suppressBaseTraitSlotRollCallback;

    public CharacterViewModel(BuildState state, HeroDatabase database)
    {
        _state = state;
        _database = database;

        Heroes = _database.Heroes.Select(h => new HeroOptionViewModel(h, OnHeroOptionSelected)).ToList();
        HeroRows = HeroPickCatalog.Group(Heroes);
        FilteredHeroRows = HeroRows;
        TraitColumns = new ObservableCollection<TraitColumnViewModel>();
        TraitOptions = new ObservableCollection<TraitOptionViewModel>();
        TraitLinks = new ObservableCollection<TraitLinkViewModel>();
        TreeNodes = new ObservableCollection<TraitNodeViewModel>();
        TreeEdges = new ObservableCollection<TraitEdgeViewModel>();
        TraitBackdropEllipses = new ObservableCollection<TraitBackdropEllipseViewModel>();
        TraitBackdropDots = new ObservableCollection<TraitBackdropDotViewModel>();
        TraitBackdropStars = new ObservableCollection<TraitBackdropStarViewModel>();
        TreeDetail = new TraitDetailViewModel();
        BaseTrait = new BaseTraitViewModel();

        // 追忆：启动时给 1 / 2 / 3 号槽位套用默认装配（至臻 50 级 + 第一条基础属性）
        MemoryDefaults.Apply(_state.Memories, _memoryDb);
        MemorySlots = BuildMemorySlots();
        MemoryEditor = new MemoryEditorViewModel(OnMemoryEdited);
        _selectedMemorySlot = (int)MemoryKind.Origin;
        RefreshMemorySlots();
        MemoryEditor.Load(_state.Memories.Origin, _memoryDb[MemoryKind.Origin], _state.Memories, MemoryKind.Origin);

        OpenHeroPickerCommand = new RelayCommand(OpenHeroPicker);
        CloseHeroPickerCommand = new RelayCommand(CloseHeroPicker);
        ToggleMemoryRevivalCommand = new RelayCommand(ToggleMemoryRevival);

        Hero initial = _database.Find(state.SelectedHeroId) ?? _database.Find(BuildState.DefaultHeroId) ?? _database.Heroes[0];
        LoadHero(initial);

        // 药香师药材三选一配置：与「计算」页共用同一 BuildState.SageTraits，任一侧修改均实时联动
        SagePanel = new SageTraitPanelViewModel(_state);
        _state.SageTraits.PropertyChanged += OnSageTraitsChanged;
        _state.PropertyChanged += OnStatePropertyChanged;
    }

    // ---------- 角色选择 ----------

    /// <summary>共享的构建状态（角色等级经 <see cref="LevelText"/> 校验后写入 <see cref="BuildState.Level"/>）。</summary>
    public BuildState State => _state;

    /// <summary>药香师｜赛琪 甘草前调：药材三选一配置与特性面板（位于特性图标上方，与计算页联动）。</summary>
    public SageTraitPanelViewModel SagePanel { get; }

    /// <summary>当前英雄是否为狂人·雷恩「怒火」。</summary>
    public bool IsAngerHero => string.Equals(_currentHero.Id, "Anger", StringComparison.Ordinal);

    /// <summary>当前英雄是否为狂人·雷恩「怒影」。</summary>
    public bool IsSeethingSilhouetteHero => string.Equals(_currentHero.Id, "Seething_Silhouette", StringComparison.Ordinal);

    /// <summary>狂人两系特性共享怒气 / 暴气控件。</summary>
    public bool IsRageHero => IsAngerHero || IsSeethingSilhouetteHero;

    /// <summary>当前怒气值（0 ~ 100）。</summary>
    public double Rage
    {
        get => _state.Rage;
        set
        {
            if (Math.Abs(_state.Rage - value) < 1e-9)
            {
                return;
            }

            _state.Rage = value;
            OnPropertyChanged();
        }
    }

    /// <summary>是否处于暴气状态。</summary>
    public bool IsBerserk
    {
        get => _state.IsBerserk;
        set
        {
            if (_state.IsBerserk == value)
            {
                return;
            }

            _state.IsBerserk = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BerserkStateText));
        }
    }

    public string BerserkStateText => _state.IsBerserk ? "暴气中" : "未暴气";

    /// <summary>狂人2·怒影：当前已损生命百分比（0 ~ 99）。</summary>
    public double MissingLifePercent
    {
        get => _state.MissingLifePercent;
        set
        {
            if (Math.Abs(_state.MissingLifePercent - value) < 1e-9)
            {
                return;
            }

            _state.MissingLifePercent = value;
            OnPropertyChanged();
        }
    }

    /// <summary>狂人2·怒影：本次暴气已持续秒数。</summary>
    public double BerserkElapsedSeconds
    {
        get => _state.BerserkElapsedSeconds;
        set
        {
            if (Math.Abs(_state.BerserkElapsedSeconds - value) < 1e-9)
            {
                return;
            }

            _state.BerserkElapsedSeconds = value;
            OnPropertyChanged();
        }
    }

    /// <summary>狂人2·怒影：最近 4 秒内获得的怒气。</summary>
    public double RecentRageGained
    {
        get => _state.RecentRageGained;
        set
        {
            if (Math.Abs(_state.RecentRageGained - value) < 1e-9)
            {
                return;
            }

            _state.RecentRageGained = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 角色等级输入文本：仅接受 1 ~ 100 的整数；超出范围或非数字时重置为默认等级 100（<see cref="BuildState.DefaultCharacterLevel"/>），
    /// 并把输入框文本同步刷新为重置后的值。
    /// </summary>
    public string LevelText
    {
        get => _state.Level.ToString();
        set
        {
            int level = int.TryParse(value?.Trim(), out int parsed) ? parsed : BuildState.DefaultCharacterLevel;
            _state.Level = level;
            OnPropertyChanged(nameof(LevelText));
        }
    }

    /// <summary>全部可选英雄（tlidb 列表顺序）。</summary>
    public IReadOnlyList<HeroOptionViewModel> Heroes { get; }

    /// <summary>选择英雄特性弹窗的全部行：按角色分组（左侧角色名、右侧该角色的特性卡片 I / II / III）。</summary>
    public IReadOnlyList<HeroPickRowViewModel> HeroRows { get; }

    public Hero CurrentHero => _currentHero;

    public ImageSource? Portrait => AssetImages.HeroPortrait(_currentHero.Portrait);

    public string HeroName => _currentHero.Name;

    public string TraitName => _currentHero.TraitName;

    public string HeroDescription => _currentHero.Description;

    public bool IsTreeHero => _currentHero.IsTree;

    public bool IsNormalHero => !_currentHero.IsTree;

    public string MechanicBadge => IsTreeHero
        ? "特殊 · 树状特性"
        : _currentHero.HasTraitCategories ? "普通 · 大/小特性" : "普通 · 四选一特性";

    public string MechanicHint => IsTreeHero
        ? $"树状特性：每携带一个追忆（1 / 2 / 3）特性天赋点 +1，当前 {_selection.PointsTotal} 点；根节点默认激活，其余节点各消耗 1 点并需先点亮前置。本源 / 守己 / 奋进追忆只影响对应 45 / 60 / 75 级节点的特性等级（基础 1 级 + 追忆加成）。"
        : _currentHero.HasTraitCategories
            ? $"大 / 小特性：45 / 60 / 75 级各有一组大特性与一组小特性，同等级大特性选 1 个、小特性选 1 个（共 {_selection.ChoiceCount - 1} 个可选组 + 基础特性）；基础特性默认激活，45 / 60 / 75 分别由 本源 / 守己 / 奋进追忆激活，同等级大特性与小特性互不排斥、同时生效。"
            : "非树状特性：四个互斥选择（需求等级 1 / 45 / 60 / 75，每组只能选一个）；需求等级 1 的基础特性默认激活，45 / 60 / 75 分别由 本源 / 守己 / 奋进追忆激活。45 / 60 / 75 特性等级由对应追忆的等级与词条决定（本源只影响 45 级特性）。";

    /// <summary>角色选择弹窗是否展开（点击角色大图打开）。</summary>
    public bool IsHeroPickerOpen
    {
        get => _isHeroPickerOpen;
        set => SetProperty(ref _isHeroPickerOpen, value);
    }

    /// <summary>弹窗内的角色名称搜索关键词（空格分隔多个关键词时需全部命中，不区分大小写）。</summary>
    public string HeroQuery
    {
        get => _heroQuery;
        set
        {
            if (SetProperty(ref _heroQuery, value ?? string.Empty))
            {
                RefreshHeroFilter();
            }
        }
    }

    /// <summary>弹窗里当前展示的角色行（按 <see cref="HeroQuery"/> 过滤后；命中角色名时保留该角色全部特性卡片）。</summary>
    public IReadOnlyList<HeroPickRowViewModel> FilteredHeroRows
    {
        get => _filteredHeroRows;
        private set
        {
            if (SetProperty(ref _filteredHeroRows, value))
            {
                OnPropertyChanged(nameof(HasNoHeroMatch));
                OnPropertyChanged(nameof(HeroPickerSummaryText));
            }
        }
    }

    /// <summary>搜索无结果时为 true（用于显示无匹配提示）。</summary>
    public bool HasNoHeroMatch => FilteredHeroRows.Count == 0;

    /// <summary>弹窗右上角的统计文案：角色数 · 特性数。</summary>
    public string HeroPickerSummaryText
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_heroQuery))
            {
                return $"共 {HeroRows.Count} 个角色 · {Heroes.Count} 个特性";
            }

            int traits = FilteredHeroRows.Sum(r => r.Options.Count);
            return $"匹配 {FilteredHeroRows.Count} 个角色 · {traits} 个特性";
        }
    }

    /// <summary>点击角色大图：打开选择角色弹窗（清空上次的搜索词）。</summary>
    public ICommand OpenHeroPickerCommand { get; }

    /// <summary>关闭选择角色弹窗。</summary>
    public ICommand CloseHeroPickerCommand { get; }

    /// <summary>右侧详情下方交互说明：树状按点/前置，非树状按同组互斥与取消规则。</summary>
    public string TraitInteractionHint => IsTreeHero
        ? "点击节点查看右侧详情；已点亮节点可取消（会级联取消后续节点），可点亮节点消耗 1 点特性点，灰色节点会在此说明未满足的条件。每携带一个追忆（1 / 2 / 3）特性天赋点 +1。"
        : _currentHero.HasTraitCategories
            ? "点击节点查看右侧详情；同等级同分类内互斥：点击同组其他特性会替换当前选择，同等级大特性与小特性可各选 1 个；再次点击已激活特性可取消（唯一候选组自动生效、不可取消）。"
            : "点击节点查看右侧详情；同一需求等级组内互斥：点击同组其他特性会替换当前选择，再次点击已激活特性可取消（唯一候选组自动生效、不可取消）。";

    // ---------- 特性点与特性等级 ----------

    /// <summary>头部徽标：树状特性显示「特性点 已用 / 携带追忆数」；非树状特性显示「已激活 X / 选择总数」（普通英雄 4，大/小特性英雄 7）。</summary>
    public string PointsText => IsTreeHero
        ? $"特性点 {_selection.PointsUsed} / {_selection.PointsTotal}"
        : $"已激活 {_selection.ActivatedCount} / {_selection.ChoiceCount}";

    public int PointsUsed => _selection.PointsUsed;

    public int PointsTotal => _selection.PointsTotal;

    // ---------- 普通英雄：基础特性光球 + 三列互斥特性（星座式面板） ----------

    public BaseTraitViewModel BaseTrait { get; }

    /// <summary>设计画布宽度（界面用 Viewbox 等比缩放）。</summary>
    public double TraitCanvasWidth => TraitCanvasW;

    /// <summary>设计画布高度。</summary>
    public double TraitCanvasHeight => TraitCanvasH;

    /// <summary>基础特性光球在设计画布上的左上角坐标（直径 112）。</summary>
    public double BaseOrbLeft => BaseOrbCenterX - BaseOrbDiameter / 2.0;

    public double BaseOrbTop => TraitCenterY - BaseOrbDiameter / 2.0;

    public double BaseOrbSize => BaseOrbDiameter;

    /// <summary>三列（需求等级 45 / 60 / 75 三组）的中央徽章与规则。</summary>
    public ObservableCollection<TraitColumnViewModel> TraitColumns { get; }

    /// <summary>全部候选六边形节点（唯一候选组不生成节点，只在中央徽章显示图标）。</summary>
    public ObservableCollection<TraitOptionViewModel> TraitOptions { get; }

    /// <summary>候选节点到中央徽章的连线（选中时高亮）。</summary>
    public ObservableCollection<TraitLinkViewModel> TraitLinks { get; }

    // ---------- 树状英雄：节点画布 + 当前节点详情 ----------

    public double TreeCanvasWidth
    {
        get => _treeCanvasWidth;
        private set => SetProperty(ref _treeCanvasWidth, value);
    }

    public double TreeCanvasHeight
    {
        get => _treeCanvasHeight;
        private set => SetProperty(ref _treeCanvasHeight, value);
    }

    public ObservableCollection<TraitNodeViewModel> TreeNodes { get; }

    public ObservableCollection<TraitEdgeViewModel> TreeEdges { get; }

    /// <summary>统一特性图的星系底图：光晕 / 星轨 / 大弧线。</summary>
    public ObservableCollection<TraitBackdropEllipseViewModel> TraitBackdropEllipses { get; }

    public ObservableCollection<TraitBackdropDotViewModel> TraitBackdropDots { get; }

    public ObservableCollection<TraitBackdropStarViewModel> TraitBackdropStars { get; }

    public TraitDetailViewModel TreeDetail { get; }

    // ---------- 左下：已选择的特性 + 追忆属性 ----------

    /// <summary>当前生效的特性（基础特性 + 已点亮 / 已选中的特性），按特性表顺序。</summary>
    public IReadOnlyList<SelectedTraitViewModel> SelectedTraits { get; private set; } = Array.Empty<SelectedTraitViewModel>();

    /// <summary>三个追忆已选词条按同名相加汇总出的属性行（含纯文本词条）。</summary>
    public IReadOnlyList<MemoryAttributeLine> MemoryAttributes { get; private set; } = Array.Empty<MemoryAttributeLine>();

    public string SelectedTraitCountText => $"{SelectedTraits.Count} 个";

    public string MemoryAttributeCountText => $"{MemoryAttributes.Count} 项";

    /// <summary>是否有任何追忆属性可显示（没有时显示空状态提示）。</summary>
    public bool HasMemoryAttributes => MemoryAttributes.Count > 0;

    // ---------- 右上：追忆选择（0 ~ 3 四个槽位） ----------

    /// <summary>追忆槽位 0 / 1 / 2 / 3（槽位 0 为追忆复苏基础特性追忆槽）。</summary>
    public IReadOnlyList<MemorySlotViewModel> MemorySlots { get; }

    /// <summary>是否已启用追忆复苏（三个英雄追忆带有「基础特性新增基础特性槽位」词缀且 0 号槽已安装追忆）。</summary>
    public bool IsMemoryRevivalEnabled
        => _state.Memories.HasBaseTraitMemory && _state.Memories.HasBaseTraitSlotRevivalAffix;

    /// <summary>三个英雄追忆中是否有「基础特性新增基础特性槽位」复苏词缀（决定 0 号槽位与按钮是否显示）。</summary>
    public bool HasBaseTraitSlotRevivalAffix => _state.Memories.HasBaseTraitSlotRevivalAffix;

    /// <summary>追忆选择卡片上的槽位范围徽标。</summary>
    public string MemorySlotBadgeText => HasBaseTraitSlotRevivalAffix ? "槽位 0 – 3" : "槽位 1 – 3";

    /// <summary>0 号槽位与追忆复苏按钮的规则提示。</summary>
    public string MemoryRevivalHint => HasBaseTraitSlotRevivalAffix
        ? $"已由「{_state.Memories.BaseTraitSlotRevivalSource?.Kind.DisplayName()}」上的「基础特性新增基础特性槽位」{_state.Memories.BaseTraitSlotAffix?.TierLabel} 词缀解锁 0 号槽：仅可安装{_state.Memories.BaseTraitSlotMaxRarity.DisplayName()}及以下品质的{_state.Memories.BaseTraitSlotKind.ShortName()}追忆；基础特性等级随该槽追忆变化；0 号槽 ROLL 值见右侧下拉"
        : "仅当三个英雄追忆（本源 / 守己 / 奋进）之一带有「基础特性新增基础特性槽位」复苏词缀时显示 0 号槽；无该词缀时基础特性默认 1 级";

    /// <summary>
    /// 0 号槽解锁词缀的 roll 值选择项（参考装备页词缀编辑 <c>EquipmentAffixRollFieldViewModel</c>）：
    /// 区间标签 + 全部可选整数 roll 下拉，默认满值；调整后同步 0 号槽显示、追忆属性汇总与计算。
    /// </summary>
    public IReadOnlyList<RevivalAffixRollFieldViewModel> BaseTraitSlotRollFields
    {
        get => _baseTraitSlotRollFields;
        private set => SetProperty(ref _baseTraitSlotRollFields, value);
    }

    /// <summary>是否有可选择的 0 号槽 roll 值。</summary>
    public bool HasBaseTraitSlotRollFields => BaseTraitSlotRollFields.Count > 0;

    /// <summary>0 号槽 roll 值的规则与实际生效倍率说明。</summary>
    public string BaseTraitSlotRollHint
    {
        get
        {
            EquipmentAffixRange? range = _state.Memories.BaseTraitSlotRollRange;
            double? roll = _state.Memories.BaseTraitSlotRollValue;
            if (range is null || roll is null)
            {
                return string.Empty;
            }

            double scale = _state.Memories.BaseTraitSlotValueScale;
            return $"「{_state.Memories.BaseTraitSlotAffix?.TierLabel}」「基础特性新增基础特性槽位」词缀区间 "
                + $"{EquipmentAffixRange.FormatNumber(range.Min)}% ~ {EquipmentAffixRange.FormatNumber(range.Max)}%（默认满值 {EquipmentAffixRange.FormatNumber(range.Max)}）；"
                + $"当前 roll {EquipmentAffixRange.FormatNumber(roll.Value)}%，0 号槽基础与随机词缀数值 ×{scale:0.##}（减少 {((1.0 - scale) * 100.0):0.##}%），直接作用于显示与计算";
        }
    }

    public string MemoryRevivalButtonText => IsMemoryRevivalEnabled ? "追忆复苏 ✓" : "追忆复苏";

    public RelayCommand ToggleMemoryRevivalCommand { get; }

    /// <summary>当前选中槽位的追忆编辑面板（稀有度 / 等级 / 5 个词条位 / 词缀选择器）。</summary>
    public MemoryEditorViewModel MemoryEditor { get; }

    /// <summary>当前查看的槽位编号（1 ~ 3；0 号槽位不可选）。</summary>
    public int SelectedMemorySlotIndex => _selectedMemorySlot;

    public void Dispose()
    {
        _state.SageTraits.PropertyChanged -= OnSageTraitsChanged;
        _state.PropertyChanged -= OnStatePropertyChanged;
    }

    // ---------- 内部逻辑 ----------

    private List<MemorySlotViewModel> BuildMemorySlots()
    {
        var slots = new List<MemorySlotViewModel>(MemorySlotCount);
        for (int i = 0; i < MemorySlotCount; i++)
        {
            bool isBaseTraitSlot = i == 0;
            MemoryDefinition? definition = isBaseTraitSlot ? _memoryDb[MemoryKind.Origin] : _memoryDb.FindBySlot(i);
            slots.Add(new MemorySlotViewModel(
                i,
                definition,
                AssetImages.MemoryIcon(definition?.Icon),
                OnMemorySlotSelected,
                isBaseTraitSlot: isBaseTraitSlot,
                titleOverride: isBaseTraitSlot ? "基础特性追忆" : null));
        }

        return slots;
    }

    private void OnMemorySlotSelected(MemorySlotViewModel slot)
    {
        if (!slot.IsSelectable)
        {
            return;
        }

        _selectedMemorySlot = slot.Index;
        if (slot.Index == 0)
        {
            if (_state.Memories.BaseTraitMemory is not { } baseMemory)
            {
                return;
            }

            MemoryKind baseKind = _state.Memories.BaseTraitSlotKind;
            MemoryEditor.Load(baseMemory, _memoryDb[baseKind], _state.Memories, null);
        }
        else
        {
            MemoryKind kind = (MemoryKind)slot.Index;
            MemoryEditor.Load(_state.Memories[kind], _memoryDb[kind], _state.Memories, kind);
        }

        MemoryEditor.Open();
        RefreshMemorySlots();
        OnPropertyChanged(nameof(SelectedMemorySlotIndex));
    }

    private void OnMemoryEdited()
    {
        // 三个英雄追忆上的「基础特性新增基础特性槽位」词缀决定 0 号槽是否显示并启用：
        // 装上该词缀即自动开放 0 号槽（可直接放入 / 编辑对应英雄追忆），失去该词缀即自动关闭并清空
        _state.Memories.SyncBaseTraitMemory(_state.Memories.HasBaseTraitSlotRevivalAffix);
        _state.NotifyMemoriesChanged();
        _selection.SetExtraTraitSlot(_state.IsUniversalYugaExtraSlotEnabled);
        _selection.RefreshMemories(); // 追忆携带状态变化 → 树状点数 / 非树状分组激活与等级同步
        NotifyMemoryRevivalVisibility();
        RefreshMemorySlots();
        MemoryEditor.Refresh();
        RefreshTraitViews();
    }

    private void NotifyMemoryRevivalVisibility()
    {
        OnPropertyChanged(nameof(HasBaseTraitSlotRevivalAffix));
        OnPropertyChanged(nameof(MemorySlotBadgeText));
        OnPropertyChanged(nameof(MemoryRevivalHint));
        OnPropertyChanged(nameof(IsMemoryRevivalEnabled));
        OnPropertyChanged(nameof(MemoryRevivalButtonText));
        RefreshBaseTraitSlotRollFields();
    }

    /// <summary>
    /// 按解锁 0 号槽复苏词缀的 roll 区间重建 roll 下拉（参考装备页词缀编辑）；
    /// 词缀与区间未变时仅回填当前 roll 值，避免重复创建控件与回调递归。
    /// </summary>
    private void RefreshBaseTraitSlotRollFields()
    {
        EquipmentAffixRange? range = _state.Memories.BaseTraitSlotRollRange;
        MemoryState? source = _state.Memories.BaseTraitSlotRevivalSource;
        string? key = range is null || source is null
            ? null
            : $"{source.Kind}:{_state.Memories.BaseTraitSlotAffix?.Id}:{range.Min}:{range.Max}";

        if (range is null || key is null)
        {
            if (BaseTraitSlotRollFields.Count > 0)
            {
                BaseTraitSlotRollFields = Array.Empty<RevivalAffixRollFieldViewModel>();
                _baseTraitSlotRollKey = null;
                OnPropertyChanged(nameof(HasBaseTraitSlotRollFields));
            }
        }
        else if (key != _baseTraitSlotRollKey || BaseTraitSlotRollFields.Count != 1)
        {
            double initial = Math.Clamp(_state.Memories.BaseTraitSlotRollValue ?? range.Max, range.Min, range.Max);
            BaseTraitSlotRollFields = new[]
            {
                new RevivalAffixRollFieldViewModel(
                    range,
                    _state.Memories.BaseTraitSlotRollRangeIndex,
                    initial,
                    OnBaseTraitSlotRollChanged),
            };
            _baseTraitSlotRollKey = key;
            OnPropertyChanged(nameof(HasBaseTraitSlotRollFields));
        }
        else
        {
            // 外部变更（导入配置 / 切换 T 阶）回填下拉选中项，不触发回调
            RevivalAffixRollFieldViewModel field = BaseTraitSlotRollFields[0];
            double target = Math.Clamp(_state.Memories.BaseTraitSlotRollValue ?? range.Max, range.Min, range.Max);
            MemoryRollOptionViewModel? match = field.Options.FirstOrDefault(o => Math.Abs(o.Value - target) < 1e-6);
            if (match is not null && !ReferenceEquals(field.SelectedOption, match))
            {
                _suppressBaseTraitSlotRollCallback = true;
                field.SelectedOption = match;
                _suppressBaseTraitSlotRollCallback = false;
            }
        }

        OnPropertyChanged(nameof(BaseTraitSlotRollHint));
    }

    /// <summary>0 号槽 roll 下拉变更：写入复苏词缀 roll 并同步 0 号槽倍率、显示、属性汇总与计算。</summary>
    private void OnBaseTraitSlotRollChanged()
    {
        if (_suppressBaseTraitSlotRollCallback || BaseTraitSlotRollFields.Count == 0)
        {
            return;
        }

        _state.Memories.SetBaseTraitSlotRollValue(BaseTraitSlotRollFields[0].SelectedValue);
        _state.NotifyMemoriesChanged();
        RefreshMemorySlots();
        RefreshSideSummary();
        MemoryEditor.Refresh();
        NotifyMemoryRevivalVisibility();
    }

    private void RefreshMemorySlots()
    {
        foreach (MemorySlotViewModel slot in MemorySlots)
        {
            slot.IsSelected = slot.Index == _selectedMemorySlot;
            slot.IsVisible = slot.Index != 0 || HasBaseTraitSlotRevivalAffix;
            if (slot.Index == 0)
            {
                MemoryKind baseKind = _state.Memories.BaseTraitSlotKind;
                MemoryDefinition? baseDefinition = _memoryDb[baseKind];
                slot.SetDefinition(baseDefinition, AssetImages.MemoryIcon(baseDefinition?.Icon));
                bool enabled = HasBaseTraitSlotRevivalAffix && _state.Memories.HasBaseTraitMemory;
                slot.IsBaseSlotEnabled = enabled;
                slot.Refresh(enabled ? _state.Memories.BaseTraitMemory : null);
            }
            else if (slot.IsSelectable)
            {
                slot.Refresh(_state.Memories[(MemoryKind)slot.Index]);
            }
        }
    }

    private void ToggleMemoryRevival()
    {
        _state.Memories.SyncBaseTraitMemory(!_state.Memories.HasBaseTraitMemory);
        _state.NotifyMemoriesChanged();
        NotifyMemoryRevivalVisibility();
        if (_selectedMemorySlot == 0 && !_state.Memories.HasBaseTraitMemory)
        {
            _selectedMemorySlot = (int)MemoryKind.Origin;
        }

        RefreshMemorySlots();
        RefreshSideSummary();
        RefreshTraitViews();
        if (_selectedMemorySlot == 0 && _state.Memories.BaseTraitMemory is { } baseMemory)
        {
            MemoryKind baseKind = _state.Memories.BaseTraitSlotKind;
            MemoryEditor.Load(baseMemory, _memoryDb[baseKind], _state.Memories, null);
        }
        else
        {
            MemoryKind kind = _selectedMemorySlot is >= 1 and <= 3 ? (MemoryKind)_selectedMemorySlot : MemoryKind.Origin;
            MemoryEditor.Load(_state.Memories[kind], _memoryDb[kind], _state.Memories, kind);
        }
    }

    /// <summary>
    /// 特性对应的追忆（树状与非树状通用）：需求等级 45 ↔ 本源的追忆、60 ↔ 守己的追忆、75 ↔ 奋进的追忆；
    /// 基础特性（需求等级 1）不对应追忆（返回 null）。每个追忆只影响其对应需求等级的那一档特性。
    /// </summary>
    private MemoryKind? MemoryKindForTrait(HeroTrait trait) => _currentHero.MemoryKindForTrait(trait);

    /// <summary>特性等级 = 基础 1 级 + 对应追忆提供的加成（不超过该特性最高档）；基础特性固定 1 级，未携带对应追忆时也为 1 级。</summary>
    private int TraitRankFor(HeroTrait trait) => _state.TraitRankFor(trait);

    /// <summary>特性等级构成说明（用于 ToolTip 与树节点详情）。</summary>
    private string TraitLevelNote(HeroTrait trait, int rank)
    {
        if (trait.IsBase)
        {
            if (_state.Memories.BaseTraitMemory is not { } baseMemory)
            {
                return "特性等级 1";
            }

            var baseParts = new List<string> { "基础 1" };
            if (baseMemory.TraitLevelBonusFromLevel > 0)
            {
                baseParts.Add($"追忆 {baseMemory.Level} 级 +{baseMemory.TraitLevelBonusFromLevel}");
            }

            if (baseMemory.TraitLevelFlat > 0)
            {
                baseParts.Add($"追忆词条 +{baseMemory.TraitLevelFlat}");
            }

            return $"特性等级 {rank}（{string.Join(" + ", baseParts)} · 来自基础特性追忆）";
        }

        MemoryKind? kind = MemoryKindForTrait(trait);
        if (kind is null)
        {
            return "特性等级 1（基础特性固定 1 级）";
        }

        if (!_state.IsMemoryCarried(kind.Value))
        {
            return $"特性等级 1（未携带「{kind.Value.DisplayName()}」，不生效）";
        }

        MemoryState memory = _state.Memories[kind.Value];
        var parts = new List<string> { "基础 1" };
        int fromLevel = memory.TraitLevelBonusFromLevel;
        if (fromLevel > 0)
        {
            parts.Add($"追忆 {memory.Level} 级 +{fromLevel}");
        }

        int fromAffix = memory.TraitLevelFlat;
        if (fromAffix > 0)
        {
            parts.Add($"追忆词条 +{fromAffix}");
        }

        return $"特性等级 {rank}（{string.Join(" + ", parts)} · 来自「{kind.Value.DisplayName()}」）";
    }

    private void OnSageTraitsChanged(object? sender, PropertyChangedEventArgs e)
    {
        SagePanel.Refresh();
    }

    private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuildState.SelectedHeroId))
        {
            SagePanel.Refresh();
            return;
        }

        if (e.PropertyName == nameof(BuildState.Rage))
        {
            OnPropertyChanged(nameof(Rage));
            return;
        }

        if (e.PropertyName == nameof(BuildState.IsBerserk))
        {
            OnPropertyChanged(nameof(IsBerserk));
            OnPropertyChanged(nameof(BerserkStateText));
            return;
        }

        if (e.PropertyName == nameof(BuildState.MissingLifePercent))
        {
            OnPropertyChanged(nameof(MissingLifePercent));
            return;
        }

        if (e.PropertyName == nameof(BuildState.BerserkElapsedSeconds))
        {
            OnPropertyChanged(nameof(BerserkElapsedSeconds));
            return;
        }

        if (e.PropertyName == nameof(BuildState.RecentRageGained))
        {
            OnPropertyChanged(nameof(RecentRageGained));
            return;
        }

        if (e.PropertyName != nameof(BuildState.Level))
        {
            return;
        }

        // 角色等级变化：特性解锁状态随之变化
        OnPropertyChanged(nameof(LevelText));
        _selection.SetCharacterLevel(_state.Level);
        _state.NotifyHeroTraitsChanged();
        RefreshTraitViews();
    }

    /// <summary>从共享 <see cref="BuildState"/> 重新载入英雄、等级、特性选择与追忆显示（导入配置后调用，保留已导入数据而不套用默认选择）。</summary>
    public void ReloadFromState()
    {
        IsHeroPickerOpen = false;
        _state.Memories.SyncBaseTraitMemory(_state.Memories.HasBaseTraitSlotRevivalAffix);
        Hero hero = _database.Find(_state.SelectedHeroId)
            ?? _database.Find(BuildState.DefaultHeroId)
            ?? _database.Heroes[0];
        _currentHero = hero;
        _state.SelectedHeroId = hero.Id;

        _selection = _state.HeroTraits is { } selection && ReferenceEquals(selection.Hero, hero)
            ? selection
            : new HeroTraitSelection(hero, _state.Level, _state.IsMemoryCarried, _state.IsUniversalYugaExtraSlotEnabled);
        _selection.SetExtraTraitSlot(_state.IsUniversalYugaExtraSlotEnabled);
        _selection.SetCharacterLevel(_state.Level);
        _selection.RefreshMemories();
        _state.HeroTraits = _selection;
        _state.NotifyHeroTraitsChanged();

        _focusedTrait = hero.BaseTrait;
        if (hero.IsTree)
        {
            BuildTree();
        }
        else
        {
            BuildGroups();
        }

        RefreshTraitViews();
        foreach (HeroOptionViewModel option in Heroes)
        {
            option.IsCurrent = ReferenceEquals(option.Hero, hero);
        }

        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(CurrentHero));
        OnPropertyChanged(nameof(Portrait));
        OnPropertyChanged(nameof(HeroName));
        OnPropertyChanged(nameof(TraitName));
        OnPropertyChanged(nameof(HeroDescription));
        OnPropertyChanged(nameof(IsTreeHero));
        OnPropertyChanged(nameof(IsNormalHero));
        OnPropertyChanged(nameof(MechanicBadge));
        OnPropertyChanged(nameof(MechanicHint));
        OnPropertyChanged(nameof(IsAngerHero));
        OnPropertyChanged(nameof(IsSeethingSilhouetteHero));
        OnPropertyChanged(nameof(IsRageHero));
        OnPropertyChanged(nameof(Rage));
        OnPropertyChanged(nameof(IsBerserk));
        OnPropertyChanged(nameof(BerserkStateText));
        OnPropertyChanged(nameof(MissingLifePercent));
        OnPropertyChanged(nameof(BerserkElapsedSeconds));
        OnPropertyChanged(nameof(RecentRageGained));
        NotifyMemoryRevivalVisibility();
        SagePanel.Refresh();

        RefreshMemorySlots();
        MemoryEditor.SetHeroContext(_currentHero.Name, _currentHero.TraitName);
        if (_selectedMemorySlot == 0)
        {
            if (_state.Memories.BaseTraitMemory is { } baseMemory)
            {
                MemoryKind baseKind = _state.Memories.BaseTraitSlotKind;
            MemoryEditor.Load(baseMemory, _memoryDb[baseKind], _state.Memories, null);
            }
        }
        else
        {
            MemoryKind kind = _selectedMemorySlot is >= 1 and <= 3 ? (MemoryKind)_selectedMemorySlot : MemoryKind.Origin;
            MemoryEditor.Load(_state.Memories[kind], _memoryDb[kind], _state.Memories, kind);
        }
    }

    private void LoadHero(Hero hero)
    {
        _currentHero = hero;
        _state.SelectedHeroId = hero.Id;

        // 英雄限定的追忆复苏词缀仅对限定英雄及基础特性生效：切换英雄后移除不适用的已选复苏词缀
        bool revivalRemoved = _state.Memories.RemoveUnusableRevivalAffixes(hero.Name, hero.TraitName).Count > 0;

        _selection = new HeroTraitSelection(hero, _state.Level, _state.IsMemoryCarried, _state.IsUniversalYugaExtraSlotEnabled);
        _selection.SelectDefaults(); // 英雄特性默认选择第一个（普通英雄每组第一个 / 树状特性按顺序补满点数）
        _focusedTrait = hero.BaseTrait;

        if (hero.IsTree)
        {
            BuildTree();
        }
        else
        {
            BuildGroups();
        }

        _state.HeroTraits = _selection;
        OnPropertyChanged(nameof(IsAngerHero));
        OnPropertyChanged(nameof(IsSeethingSilhouetteHero));
        OnPropertyChanged(nameof(IsRageHero));
        OnPropertyChanged(nameof(Rage));
        OnPropertyChanged(nameof(IsBerserk));
        OnPropertyChanged(nameof(BerserkStateText));
        OnPropertyChanged(nameof(MissingLifePercent));
        OnPropertyChanged(nameof(BerserkElapsedSeconds));
        OnPropertyChanged(nameof(RecentRageGained));
        RefreshTraitViews();

        foreach (HeroOptionViewModel option in Heroes)
        {
            option.IsCurrent = ReferenceEquals(option.Hero, hero);
        }

        OnPropertyChanged(nameof(CurrentHero));
        OnPropertyChanged(nameof(Portrait));
        OnPropertyChanged(nameof(HeroName));
        OnPropertyChanged(nameof(TraitName));
        OnPropertyChanged(nameof(HeroDescription));
        OnPropertyChanged(nameof(IsTreeHero));
        OnPropertyChanged(nameof(IsNormalHero));
        OnPropertyChanged(nameof(MechanicBadge));
        OnPropertyChanged(nameof(MechanicHint));
        OnPropertyChanged(nameof(TraitInteractionHint));
        NotifyMemoryRevivalVisibility();

        // 追忆复苏候选过滤与「不适用当前英雄」提示改用当前英雄与基础特性
        MemoryEditor.SetHeroContext(_currentHero.Name, _currentHero.TraitName);
        if (revivalRemoved)
        {
            _state.NotifyMemoriesChanged();
            RefreshMemorySlots();
            MemoryEditor.Refresh();
        }
    }

    private void BuildGroups()
    {
        TraitColumns.Clear();
        TraitOptions.Clear();
        TraitLinks.Clear();
        TreeNodes.Clear();
        TreeEdges.Clear();

        HeroTrait? baseTrait = _currentHero.BaseTrait;
        double rootX = _currentHero.HasTraitCategories ? CategorizedBaseCenterX : ChoiceBaseCenterX;
        double rootY = _currentHero.HasTraitCategories ? CategorizedBaseCenterY : ChoiceBaseCenterY;
        if (baseTrait is not null)
        {
            TreeNodes.Add(new TraitNodeViewModel(
                baseTrait,
                rootX - ChoiceBaseSize / 2.0,
                rootY - ChoiceBaseSize / 2.0,
                ChoiceBaseSize,
                OnTreeNodeClicked,
                isTree: false));
        }

        bool categorized = _currentHero.HasTraitCategories;
        IReadOnlyList<int> levels = _currentHero.ChoiceGroups
            .Select(g => g.RequiredLevel)
            .Distinct()
            .OrderBy(level => level)
            .ToList();

        int groupIndex = 0;
        foreach (HeroTraitGroup group in _currentHero.ChoiceGroups)
        {
            double hubX;
            double hubY;
            if (categorized)
            {
                int levelIndex = levels.ToList().IndexOf(group.RequiredLevel);
                hubX = CategorizedGroupXs[Math.Min(Math.Max(levelIndex, 0), CategorizedGroupXs.Length - 1)];
                hubY = group.Category == HeroTraitCategory.Major ? CategorizedMajorHubY : CategorizedMinorHubY;
            }
            else
            {
                hubX = ChoiceGroupXs[Math.Min(groupIndex, ChoiceGroupXs.Length - 1)];
                hubY = ChoiceGroupCenterY;
            }

            string groupKey = GroupEdgeKey(group);
            if (baseTrait is not null)
            {
                TreeEdges.Add(new TraitEdgeViewModel(baseTrait.Id, groupKey, rootX, rootY, hubX, hubY));
            }

            IReadOnlyList<(double Dx, double Dy)> offsets = categorized
                ? ComputeCategorizedOffsets(group.Traits.Count, group.Category == HeroTraitCategory.Major)
                : ComputeChoiceOffsets(group.Traits.Count);
            var options = new List<TraitOptionViewModel>(group.Traits.Count);
            for (int i = 0; i < group.Traits.Count; i++)
            {
                HeroTrait trait = group.Traits[i];
                double cx = hubX + offsets[i].Dx;
                double cy = hubY + offsets[i].Dy;
                var option = new TraitOptionViewModel(
                    trait,
                    left: cx - TraitOptionViewModel.NodeWidth / 2.0,
                    top: cy - TraitOptionViewModel.NodeHeight / 2.0,
                    OnTraitOptionClicked);
                options.Add(option);
                TreeNodes.Add(new TraitNodeViewModel(
                    trait,
                    cx - ChoiceTraitSize / 2.0,
                    cy - ChoiceTraitSize / 2.0,
                    ChoiceTraitSize,
                    OnTreeNodeClicked,
                    isTree: false));
                TreeEdges.Add(new TraitEdgeViewModel(groupKey, trait.Id, hubX, hubY, cx, cy));
            }

            TraitColumns.Add(new TraitColumnViewModel(
                groupIndex + 1, group, MemoryKindForTrait(group.Traits[0]), hubX, hubY, options, OnTraitCenterClicked));
            groupIndex++;
        }

        TreeCanvasWidth = categorized ? CategorizedCanvasWidth : ChoiceCanvasWidth;
        TreeCanvasHeight = categorized ? CategorizedCanvasHeight : ChoiceCanvasHeight;
        BuildTraitBackdrop(TreeNodes.FirstOrDefault(n => n.Trait.IsBase));
    }

    /// <summary>分组连线键：普通组 <c>group:{等级}</c>；大 / 小特性组 <c>group:{等级}:major|minor</c>。</summary>
    private static string GroupEdgeKey(HeroTraitGroup group)
        => group.IsCategorized
            ? $"group:{group.RequiredLevel}:{group.Category.Key()}"
            : $"group:{group.RequiredLevel}";

    /// <summary>普通英雄：同组候选在组徽章正上方扇形展开（半径 135，向上）。</summary>
    private static IReadOnlyList<(double Dx, double Dy)> ComputeChoiceOffsets(int count)
    {
        IReadOnlyList<double> angles = ChoiceFanAngles(count);
        var offsets = new List<(double Dx, double Dy)>(count);
        foreach (double angle in angles)
        {
            double radians = angle * Math.PI / 180.0;
            offsets.Add((ChoiceFanRadius * Math.Cos(radians), -ChoiceFanRadius * Math.Sin(radians)));
        }

        return offsets;
    }

    /// <summary>
    /// 创想鬼才：大特性组在组标签上方扇形展开、小特性组在组标签下方扇形展开；
    /// 单候选直接放在正上 / 正下方，2 个候选左右展开，3 个候选上中下（下排为中间低、两侧高）。
    /// </summary>
    private static IReadOnlyList<(double Dx, double Dy)> ComputeCategorizedOffsets(int count, bool major)
    {
        if (count <= 1)
        {
            return new[] { (0.0, major ? -CategorizedSingleOffsetY : CategorizedSingleOffsetY) };
        }

        double radius = major ? CategorizedMajorFanRadius : CategorizedMinorFanRadius;
        double spread = count <= 2 ? 70.0 : 96.0;
        double start = 90.0 - spread / 2.0;
        double step = count == 1 ? 0.0 : spread / (count - 1);
        var offsets = new List<(double Dx, double Dy)>(count);
        for (int i = 0; i < count; i++)
        {
            double radians = (start + step * i) * Math.PI / 180.0;
            double dx = radius * Math.Cos(radians);
            double dy = radius * Math.Sin(radians);
            offsets.Add((dx, major ? -dy : dy));
        }

        return offsets;
    }

    /// <summary>同一需求等级组的候选节点在以组标签为圆心的扇形上排布；人数越多扇面越宽，避免互相重叠。</summary>
    private static IReadOnlyList<double> ChoiceFanAngles(int count)
    {
        if (count <= 1)
        {
            return new[] { 90.0 };
        }

        double spread = count switch
        {
            2 => 80.0,
            3 => 100.0,
            4 => 120.0,
            _ => 140.0,
        };
        double start = 90.0 - spread / 2.0;
        double step = spread / (count - 1);
        return Enumerable.Range(0, count).Select(i => start + step * i).ToList();
    }

    /// <summary>
    /// 计算一组候选节点相对本列中央徽章的偏移：
    /// 1 个候选 → 上下各 1 个；2 个 → 上下各 1 个；3 个 → 上 2 下 1；4 个 → 上下各 2；5 个 → 上 3 下 2（按 2 列排布，超出往上下延伸）。
    /// </summary>
    private static IReadOnlyList<(double Dx, double Dy)> ComputeTraitOffsets(int count)
    {
        if (count == 1)
        {
            return new[] { (0.0, 0.0) };
        }

        int above = (count + 1) / 2;
        int below = count - above;
        var offsets = new List<(double Dx, double Dy)>(count);
        AddSideOffsets(offsets, above, -1);
        AddSideOffsets(offsets, below, +1);
        return offsets;
    }

    private static void AddSideOffsets(List<(double Dx, double Dy)> offsets, int count, int sign)
    {
        switch (count)
        {
            case 0:
                return;
            case 1:
                offsets.Add((0, sign * TraitHexSingleOffsetY));
                return;
            case 2:
                offsets.Add((-TraitHexSideOffsetX, sign * TraitHexNearOffsetY));
                offsets.Add((TraitHexSideOffsetX, sign * TraitHexNearOffsetY));
                return;
            default:
                offsets.Add((-TraitHexSideOffsetX, sign * TraitHexNearOffsetY));
                offsets.Add((TraitHexSideOffsetX, sign * TraitHexNearOffsetY));
                offsets.Add((0, sign * TraitHexFarOffsetY));
                return;
        }
    }

    /// <summary>连线弧度方向：相邻列左右交错，候选在左侧时反向，形成星座般的弧线。</summary>
    private static double ComputeLinkBend(int columnIndex, double dx, double dy)
    {
        double sign = columnIndex % 2 == 0 ? 1 : -1;
        if (Math.Abs(dx) > 1)
        {
            sign = dx > 0 ? -sign : sign;
        }

        return 14 * sign;
    }

    private void BuildTree()
    {
        TraitColumns.Clear();
        TraitOptions.Clear();
        TraitLinks.Clear();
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
        TreeCanvasWidth = TreeCanvasDefaultWidth;
        TreeCanvasHeight = Math.Max(140, Math.Round(vbH * scale));

        var byId = new Dictionary<string, TraitNodeViewModel>(StringComparer.Ordinal);
        foreach (HeroTrait trait in positioned)
        {
            double radius = trait.Radius!.Value * scale;
            double size = radius * 2.0;
            double left = (trait.X!.Value - vbX) * scale - radius;
            double top = (trait.Y!.Value - vbY) * scale - radius;
            var node = new TraitNodeViewModel(trait, left, top, size, OnTreeNodeClicked, isTree: true);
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

        BuildTraitBackdrop(TreeNodes.FirstOrDefault(n => n.Trait.IsBase));
    }

    private void BuildTraitBackdrop(TraitNodeViewModel? baseNode)
    {
        TraitBackdropEllipses.Clear();
        TraitBackdropDots.Clear();
        TraitBackdropStars.Clear();
        if (baseNode is null)
        {
            return;
        }

        double cx = baseNode.CenterX;
        double cy = baseNode.CenterY;
        double s = Math.Clamp(baseNode.Size / 112.0, 0.82, 1.25);

        // 基础特性恒星周围的空间光晕：紫雾 + 蓝光 + 暖金核心光。
        AddBackdropEllipse(cx - 262 * s, cy - 186 * s, 440 * s, 380 * s, 0, 1,
            BackdropPurpleGlow, null, 0);
        AddBackdropEllipse(cx - 152 * s, cy - 160 * s, 310 * s, 310 * s, 0, 1,
            BackdropBlueGlow, null, 0);
        AddBackdropEllipse(cx - 70 * s, cy - 70 * s, 140 * s, 140 * s, 0, 0.9,
            BackdropGoldGlow, null, 0);

        // 原版星图轴线：三层椭圆星轨 + 两条贯穿的大弧线，全部以基础特性为圆心。
        AddBackdropEllipse(cx - 85 * s, cy - 75 * s, 170 * s, 150 * s, -26, 0.50,
            null, BackdropOrbitPale, 1.0);
        AddBackdropEllipse(cx - 125 * s, cy - 88 * s, 250 * s, 176 * s, -24, 0.34,
            null, BackdropOrbitBlue, 1.0);
        AddBackdropEllipse(cx - 175 * s, cy - 125 * s, 350 * s, 250 * s, -18, 0.24,
            null, BackdropOrbitDeep, 1.0);
        AddBackdropEllipse(cx - 440 * s, cy - 260 * s, 880 * s, 520 * s, -10, 0.18,
            null, BackdropOrbitDeep, 1.2);
        AddBackdropEllipse(cx - 520 * s, cy - 310 * s, 1040 * s, 620 * s, -6, 0.12,
            null, BackdropOrbitDeep, 1.0);

        double width = TreeCanvasWidth;
        double height = TreeCanvasHeight;
        foreach ((double x, double y, double size, double opacity) in BackdropDots)
        {
            TraitBackdropDots.Add(new TraitBackdropDotViewModel
            {
                Left = x * width - size / 2.0,
                Top = y * height - size / 2.0,
                Size = size,
                Opacity = opacity,
            });
        }

        foreach ((double x, double y, double size, double angle, double opacity) in BackdropStars)
        {
            TraitBackdropStars.Add(new TraitBackdropStarViewModel
            {
                Left = x * width - size / 2.0,
                Top = y * height - size / 2.0,
                Size = size,
                Angle = angle,
                Opacity = opacity,
            });
        }
    }

    private void AddBackdropEllipse(
        double left,
        double top,
        double width,
        double height,
        double angle,
        double opacity,
        Brush? fill,
        Brush? stroke,
        double strokeThickness)
    {
        TraitBackdropEllipses.Add(new TraitBackdropEllipseViewModel
        {
            Left = left,
            Top = top,
            Width = width,
            Height = height,
            Angle = angle,
            Opacity = opacity,
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = strokeThickness,
        });
    }

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateRadialBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.RelativeToBoundingBox,
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5,
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(a, r, g, b), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, r, g, b), 1));
        brush.Freeze();
        return brush;
    }

    private void OpenHeroPicker()
    {
        HeroQuery = string.Empty;
        RefreshHeroFilter();
        IsHeroPickerOpen = true;
    }

    private void CloseHeroPicker() => IsHeroPickerOpen = false;

    private void RefreshHeroFilter()
    {
        string[] terms = _heroQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (terms.Length == 0)
        {
            FilteredHeroRows = HeroRows;
            return;
        }

        var rows = new List<HeroPickRowViewModel>();
        foreach (HeroPickRowViewModel row in HeroRows)
        {
            // 关键词全部命中角色名 → 保留该角色全部特性；否则只保留命中关键词的特性卡片
            if (terms.All(t => row.CharacterName.Contains(t, StringComparison.OrdinalIgnoreCase)))
            {
                rows.Add(row);
                continue;
            }

            List<HeroOptionViewModel> matched = row.Options.Where(o => terms.All(o.Matches)).ToList();
            if (matched.Count > 0)
            {
                rows.Add(new HeroPickRowViewModel(row.CharacterName, matched));
            }
        }

        FilteredHeroRows = rows;
    }

    private void OnHeroOptionSelected(HeroOptionViewModel option)
    {
        IsHeroPickerOpen = false;
        if (!ReferenceEquals(option.Hero, _currentHero))
        {
            LoadHero(option.Hero);
        }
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

    /// <summary>点击某列中央徽章：已点亮则切换取消（唯一候选不可取消），未点亮则点亮该列预览特性。</summary>
    private void OnTraitCenterClicked(TraitColumnViewModel column)
    {
        TraitOptionViewModel? target = column.Options.FirstOrDefault(o => o.IsSelected) ?? column.Options.FirstOrDefault();
        if (target is null)
        {
            return;
        }

        OnTraitOptionClicked(target);
    }

    private void OnTreeNodeClicked(TraitNodeViewModel node)
    {
        _focusedTrait = node.Trait;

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
        OnPropertyChanged(nameof(PointsText));
        OnPropertyChanged(nameof(PointsUsed));
        OnPropertyChanged(nameof(PointsTotal));
        OnPropertyChanged(nameof(MechanicHint));
        OnPropertyChanged(nameof(TraitInteractionHint));
        RefreshSideSummary();

        foreach (TraitNodeViewModel node in TreeNodes)
        {
            int rank = TraitRankFor(node.Trait);
            node.Refresh(_selection, rank, TraitLevelNote(node.Trait, rank));
        }

        foreach (TraitEdgeViewModel edge in TreeEdges)
        {
            edge.IsActive = IsEdgeActive(edge);
        }

        if (!_currentHero.IsTree)
        {
            // 组标签 / 徽章的选中状态与旧版栏位提示保持同步（界面只需组标签的选中态）。
            foreach (TraitColumnViewModel column in TraitColumns)
            {
                HeroTrait? representative = column.Options.FirstOrDefault()?.Trait;
                if (representative is null)
                {
                    column.Refresh(_selection, 1);
                    continue;
                }

                int rank = TraitRankFor(representative);
                column.Refresh(_selection, rank, TraitLevelNote(representative, rank));
            }
        }

        UpdateTraitDetail();
    }

    /// <summary>树状英雄按子节点点亮高亮；非树状的组分支按同组是否有选中项高亮，其余按具体特性。</summary>
    private bool IsEdgeActive(TraitEdgeViewModel edge)
    {
        const string GroupPrefix = "group:";
        if (edge.ChildId.StartsWith(GroupPrefix, StringComparison.Ordinal))
        {
            string rest = edge.ChildId.Substring(GroupPrefix.Length);
            int separator = rest.IndexOf(':');
            string levelText = separator >= 0 ? rest[..separator] : rest;
            if (int.TryParse(levelText, out int requiredLevel))
            {
                HeroTraitCategory category = separator >= 0
                    ? HeroTraitCategoryRules.Parse(rest[(separator + 1)..])
                    : HeroTraitCategory.None;
                return _selection.SelectedTraits.Any(t => t.RequiredLevel == requiredLevel && t.Category == category);
            }
        }

        return _selection.IsSelected(edge.ChildId);
    }

    /// <summary>刷新左下「已选择的特性 + 追忆属性」面板数据（特性、等级、追忆词条变化时都会调用）。</summary>
    private void RefreshSideSummary()
    {
        var traits = new List<SelectedTraitViewModel>();
        foreach (HeroTrait trait in _selection.ActiveTraits)
        {
            traits.Add(new SelectedTraitViewModel(trait, TraitRankFor(trait)));
        }

        SelectedTraits = traits;
        MemoryAttributes = MemoryAttributeListBuilder.Build(_state.Memories);

        OnPropertyChanged(nameof(SelectedTraits));
        OnPropertyChanged(nameof(MemoryAttributes));
        OnPropertyChanged(nameof(SelectedTraitCountText));
        OnPropertyChanged(nameof(MemoryAttributeCountText));
        OnPropertyChanged(nameof(HasMemoryAttributes));
    }

    private void UpdateTraitDetail()
    {
        HeroTrait? trait = _focusedTrait ?? _currentHero.BaseTrait;
        if (trait is null)
        {
            return;
        }

        int rank = TraitRankFor(trait);
        HeroTraitState state = _selection.GetState(trait);
        bool isTree = _currentHero.IsTree;
        HeroTraitGroup? group = isTree
            ? null
            : _currentHero.ChoiceGroups.FirstOrDefault(g => g.RequiredLevel == trait.RequiredLevel && g.Category == trait.Category);

        string stateText;
        if (state == HeroTraitState.Base)
        {
            stateText = "基础特性 · 默认激活";
        }
        else if (isTree)
        {
            stateText = state switch
            {
                HeroTraitState.Selected => "已点亮：再次点击可取消（会级联取消其后续节点）",
                HeroTraitState.Available => "可点亮：点击节点消耗 1 点特性点",
                HeroTraitState.LevelLocked => $"角色等级不足：需 {trait.RequiredLevel} 级",
                HeroTraitState.PrerequisiteLocked
                    => "需先点亮前置：" + string.Join("、", _currentHero.ParentsOf(trait.Id).Select(p => p.Name)),
                HeroTraitState.PointsExhausted => $"特性点已用完（{_selection.PointsUsed} / {_selection.PointsTotal}）",
                _ => string.Empty,
            };
        }
        else
        {
            string memoryName = MemoryKindForTrait(trait)?.DisplayName() ?? "对应追忆";
            HeroTrait? groupChoice = group?.Traits.FirstOrDefault(t => _selection.IsSelected(t.Id));
            stateText = state switch
            {
                HeroTraitState.Selected => group?.IsForced == true
                    ? "已激活：唯一候选，自动生效（不可取消）"
                    : "已激活：再次点击可取消；点击同组其他特性可替换当前选择",
                HeroTraitState.Available => groupChoice is null
                    ? "可激活：点击激活（不消耗特性点）"
                    : $"可激活：点击后替换同组当前已选「{groupChoice.Name}」（不消耗特性点）",
                HeroTraitState.MemoryLocked => $"未激活：需携带「{memoryName}」后该组激活",
                HeroTraitState.LevelLocked => $"角色等级不足：需 {trait.RequiredLevel} 级",
                _ => string.Empty,
            };
        }

        string requiredText = $"需求等级 {trait.RequiredLevel}";
        if (!isTree && group is not null)
        {
            string memoryShortName = MemoryKindForTrait(trait)?.ShortName() ?? string.Empty;
            string groupRule = group.IsForced ? "唯一候选" : $"{group.Traits.Count} 选 1";
            if (group.IsCategorized)
            {
                groupRule = $"{group.Category.DisplayName()} {groupRule}";
            }

            requiredText += $" · {memoryShortName}追忆 · {groupRule}";
        }

        TreeDetail.Update(trait, stateText, rank, TraitLevelNote(trait, rank), requiredText);
    }
}
