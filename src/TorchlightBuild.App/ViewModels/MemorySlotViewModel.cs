using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「角色」页右上「追忆选择」里的一个槽位（编号 0 ~ 3）。
/// 槽位 0 暂不可选（<see cref="IsSelectable"/> = false）；槽位 1 / 2 / 3 分别对应
/// 本源的追忆 / 守己的追忆 / 奋进的追忆，带图标并显示稀有度与强化等级。
/// 卡片底色与文字颜色随追忆稀有度变化（稀有 · 紫 / 卓越 · 金 / 至臻 · 红）。
/// </summary>
public sealed class MemorySlotViewModel : ObservableObject
{
    private static readonly Brush DefaultCardBackground = Frozen("#10131B");
    private static readonly Brush DefaultCardBorder = Frozen("#2A3040");
    private static readonly Brush DefaultTitleBrush = Frozen("#ECEFF6");
    private static readonly Brush DefaultStateBrush = Frozen("#6E778C");

    private bool _isSelected;
    private string _stateText;
    private Brush _cardBackground = DefaultCardBackground;
    private Brush _cardBorderBrush = DefaultCardBorder;
    private Brush _titleBrush = DefaultTitleBrush;
    private Brush _stateBrush = DefaultStateBrush;

    private readonly bool _isBaseTraitSlot;
    private readonly string? _titleOverride;
    private bool _isBaseSlotEnabled;
    private bool _isVisible = true;

    public MemorySlotViewModel(
        int index,
        MemoryDefinition? definition,
        ImageSource? icon,
        Action<MemorySlotViewModel> onSelect,
        bool isBaseTraitSlot = false,
        string? titleOverride = null)
    {
        Index = index;
        Definition = definition;
        Icon = icon;
        _isBaseTraitSlot = isBaseTraitSlot;
        _titleOverride = titleOverride;
        _stateText = IsSelectable ? "未装配" : "暂不可选";
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    /// <summary>槽位编号：0 / 1 / 2 / 3。</summary>
    public int Index { get; }

    /// <summary>槽位 0 为追忆复苏基础特性追忆（启用后可点选）；1 / 2 / 3 有对应的追忆定义。</summary>
    public bool IsSelectable => Definition is not null && (Index != 0 || (_isBaseTraitSlot && _isBaseSlotEnabled));

    /// <summary>槽位 0 未启用追忆复苏（或缺失数据）为锁定态，界面置灰且不可点选。</summary>
    public bool IsLocked => !IsSelectable;

    /// <summary>是否为 0 号基础特性追忆槽。</summary>
    public bool IsBaseTraitSlot => _isBaseTraitSlot;

    /// <summary>该槽位卡是否显示：0 号槽仅在三个英雄追忆带有「基础特性新增基础特性槽位」复苏词缀时显示。</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (SetProperty(ref _isVisible, value))
            {
                OnPropertyChanged(nameof(Visibility));
            }
        }
    }

    /// <summary>
    /// 槽位卡可见性：隐藏时使用 <see cref="Visibility.Hidden"/> 而非 Collapsed，
    /// 始终为 0 号基础特性槽预留位置，避免解锁时其余三个按钮发生位移 / 宽度收缩。
    /// </summary>
    public Visibility Visibility => _isVisible ? Visibility.Visible : Visibility.Hidden;

    /// <summary>0 号基础特性追忆槽是否已由「基础特性新增基础特性槽位」词缀解锁并安装。</summary>
    public bool IsBaseSlotEnabled
    {
        get => _isBaseSlotEnabled;
        set
        {
            if (SetProperty(ref _isBaseSlotEnabled, value))
            {
                OnPropertyChanged(nameof(IsSelectable));
                OnPropertyChanged(nameof(IsLocked));
            }
        }
    }

    /// <summary>该槽位的追忆定义（槽位 0 随「基础特性新增基础特性槽位」词缀描述切换）。</summary>
    public MemoryDefinition? Definition { get; private set; }

    /// <summary>追忆图标（Assets/Memories 下的 PNG）。</summary>
    public ImageSource? Icon { get; private set; }

    public bool HasIcon => Icon is not null;

    public string IndexText => Index.ToString();

    /// <summary>槽位标题：追忆复苏槽显示「基础特性追忆」，其余显示追忆全名或「追忆 0」。</summary>
    public string Title => _titleOverride ?? Definition?.Name ?? "追忆 0";

    /// <summary>槽位状态文案：稀有度 · 追忆等级（等级由稀有度绑定，如「稀有 · 30 级」；+ 对应特性等级加成）；槽位 0 为「暂不可选」。</summary>
    public string StateText
    {
        get => _stateText;
        private set => SetProperty(ref _stateText, value);
    }

    /// <summary>卡片底色：随追忆稀有度变化（稀有度颜色的低透明度底色）；槽位 0 为默认深色。</summary>
    public Brush CardBackground
    {
        get => _cardBackground;
        private set => SetProperty(ref _cardBackground, value);
    }

    /// <summary>卡片边框色：追忆稀有度颜色；槽位 0 为默认边框色。</summary>
    public Brush CardBorderBrush
    {
        get => _cardBorderBrush;
        private set => SetProperty(ref _cardBorderBrush, value);
    }

    /// <summary>标题文字颜色：追忆稀有度颜色（稀有 · 紫 / 卓越 · 金 / 至臻 · 红）；槽位 0 为默认浅色。</summary>
    public Brush TitleBrush
    {
        get => _titleBrush;
        private set => SetProperty(ref _titleBrush, value);
    }

    /// <summary>状态文字颜色：与标题同色系的浅一档（稀有度颜色的 85% 不透明度）；槽位 0 为默认灰字。</summary>
    public Brush StateBrush
    {
        get => _stateBrush;
        private set => SetProperty(ref _stateBrush, value);
    }

    /// <summary>是否为当前查看的槽位（界面上高亮）。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public ICommand SelectCommand { get; }

    /// <summary>切换 0 号基础特性槽对应的追忆种类（本源 / 守己 / 奋进）与图标。</summary>
    public void SetDefinition(MemoryDefinition? definition, ImageSource? icon)
    {
        Definition = definition;
        Icon = icon;
        OnPropertyChanged(nameof(Definition));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(HasIcon));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsSelectable));
        OnPropertyChanged(nameof(IsLocked));
    }

    /// <summary>按当前追忆状态刷新状态文案（稀有度、等级、特性等级加成）与稀有度配色。</summary>
    public void Refresh(MemoryState? memory)
    {
        if (memory is null)
        {
            StateText = "暂不可选";
            CardBackground = DefaultCardBackground;
            CardBorderBrush = DefaultCardBorder;
            TitleBrush = DefaultTitleBrush;
            StateBrush = DefaultStateBrush;
            return;
        }

        string main = $"{memory.Rarity.DisplayName()} · {memory.Level} 级";
        string traitLabel = _isBaseTraitSlot ? "基础特性" : "对应特性";
        StateText = memory.TraitLevelBonus > 0
            ? $"{main}\n{traitLabel} +{memory.TraitLevelBonus}"
            : main;

        // 底色 / 边框 / 文字颜色随稀有度变化：紫（稀有）/ 金（卓越）/ 红（至臻）
        string hex = memory.Rarity.ColorHex();
        CardBackground = Tint(hex, 0x38);
        CardBorderBrush = Tint(hex, 0x99);
        TitleBrush = Tint(hex, 0xFF);
        StateBrush = Tint(hex, 0xD9);
    }

    private static Brush Tint(string hex, byte alpha)
    {
        Color color = (Color)ColorConverter.ConvertFromString(hex)!;
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}
