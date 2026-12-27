using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>契灵页内部子页签（契约板 / 掉落契灵）。</summary>
public sealed class PactSpiritTabOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public PactSpiritTabOptionViewModel(string key, string label, Action<PactSpiritTabOptionViewModel> onSelect)
    {
        Key = key;
        Label = label;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public string Key { get; }

    public string Label { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>契灵 / 掉落契灵筛选胶囊（全部 / 类型 / 稀有度）。</summary>
public sealed class PactSpiritFilterOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public PactSpiritFilterOptionViewModel(
        string label,
        PactSpiritCategory? category,
        PactSpiritRarity? rarity,
        Action<PactSpiritFilterOptionViewModel> onSelect)
    {
        Label = label;
        Category = category;
        Rarity = rarity;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public string Label { get; }

    public PactSpiritCategory? Category { get; }

    public PactSpiritRarity? Rarity { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>命运筛选胶囊（全部 / 小型 / 中型 / 天命 / 双生天命 / 未定）。</summary>
public sealed class DestinyFilterOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public DestinyFilterOptionViewModel(string label, DestinyCategory? category, Action<DestinyFilterOptionViewModel> onSelect)
    {
        Label = label;
        Category = category;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public string Label { get; }

    public DestinyCategory? Category { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>契灵列表 / 详情共用的展示项。</summary>
public sealed class PactSpiritCatalogItemViewModel
{
    public PactSpiritCatalogItemViewModel(PactSpiritDefinition definition)
    {
        Definition = definition;
    }

    public PactSpiritDefinition Definition { get; }

    public string Id => Definition.Id;

    public string Name => Definition.Name;

    public string CategoryName => Definition.Category.DisplayName();

    public string CategoryKey => Definition.Category.Key();

    public string RarityName => Definition.Rarity.DisplayName();

    public string RarityKey => Definition.Rarity.Key();

    public string Overview => Definition.Overview;

    public string EnhancementName => Definition.EnhancementName;

    public bool HasEnhancementName => !string.IsNullOrWhiteSpace(EnhancementName);

    public string EnhancementHeader
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EnhancementName))
            {
                return "进攻强化";
            }

            return string.Equals(EnhancementName, "进攻强化", StringComparison.Ordinal)
                ? "进攻强化"
                : "进攻强化 · " + EnhancementName;
        }
    }

    public IReadOnlyList<string> EnhancementModifiers => Definition.EnhancementModifiers;

    public IReadOnlyList<string> AscensionRewards => Definition.AscensionRewards;

    public bool HasEnhancementModifiers => EnhancementModifiers.Count > 0;

    public bool HasAscensionRewards => AscensionRewards.Count > 0;

    public string EnhancementModifiersText => string.Join("\n", EnhancementModifiers);

    public string AscensionRewardsText => string.Join("\n", AscensionRewards);

    public ImageSource? Icon => Definition.HasIcon ? AssetImages.PactSpiritIcon(Definition.Icon) : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => Definition.HasIcon ? "契" : "缺";

    public string SourceUrl => Definition.SourceUrl;

    public bool HasSourceUrl => !string.IsNullOrWhiteSpace(SourceUrl);

    public string SearchText => Definition.SearchText;

    public string CompactTooltip
    {
        get
        {
            var lines = new List<string> { $"{Name} · {RarityName} · {CategoryName}" };
            if (!string.IsNullOrWhiteSpace(Overview))
            {
                lines.Add(Overview);
            }

            return string.Join("\n", lines);
        }
    }

    public string DetailTooltip
    {
        get
        {
            var lines = new List<string> { $"{Name} · {RarityName} · {CategoryName}" };
            if (!string.IsNullOrWhiteSpace(Overview))
            {
                lines.Add(Overview);
            }

            if (Definition.EnhancementModifiers.Count > 0)
            {
                lines.Add("【" + (string.IsNullOrWhiteSpace(Definition.EnhancementName) ? "进攻强化" : Definition.EnhancementName) + "】");
                lines.AddRange(Definition.EnhancementModifiers);
            }

            if (Definition.AscensionRewards.Count > 0)
            {
                lines.Add("【升阶奖励】");
                lines.AddRange(Definition.AscensionRewards);
            }

            return string.Join("\n", lines);
        }
    }
}

/// <summary>一条已安装的命运（侧栏列表用）。</summary>
public sealed class InstalledDestinyViewModel
{
    private readonly InstalledDestiny _installed;

    public InstalledDestinyViewModel(InstalledDestiny installed, Action<InstalledDestiny> onRemove)
    {
        _installed = installed;
        RemoveCommand = new RelayCommand(() => onRemove(installed));
    }

    public DestinyDefinition Definition => _installed.Destiny;

    public InstalledDestiny Installed => _installed;

    public string Name => Definition.Name;

    public string CategoryName => Definition.CategoryName;

    public bool IsDualKismet => Definition.IsDualKismet;

    public bool IsActive => _installed.IsActive;

    public bool IsInactive => IsDualKismet && !IsActive;

    public bool UsesInstallQualification => _installed.UsesInstallQualification;

    public string LocationText => _installed.LocationText;

    public string StatusText => IsInactive
        ? "未激活（需 2 个相同）"
        : UsesInstallQualification ? "生效" : "生效（不占安装资格）";

    public ImageSource? Icon => Definition.HasIcon ? AssetImages.DestinyIcon(Definition.Icon) : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => Definition.HasIcon ? "命" : "缺";

    public string ToolTipText => $"{Name} · {CategoryName}\n{Definition.EffectText}";

    public string RemoveTooltip => Definition.IsUndetermined
        ? "移除未定宿命会同时移除其扩展槽位上的全部命运"
        : "移除该命运，对应位置恢复原本效果";

    public RelayCommand RemoveCommand { get; }
}

/// <summary>命运图鉴 / 详情共用的展示项。</summary>
public sealed class DestinyCatalogItemViewModel
{
    public DestinyCatalogItemViewModel(DestinyDefinition definition)
    {
        Definition = definition;
    }

    public DestinyDefinition Definition { get; }

    public string Id => Definition.Id;

    public string Name => Definition.Name;

    public string CategoryName => Definition.CategoryName;

    public string CategoryKey => Definition.CategoryKey;

    public string SlotGroupName => Definition.IsUndetermined
        ? "独立槽位"
        : Definition.SlotGroup == DestinySlotGroup.Small ? "小型资格" : "中型资格";

    public string EffectText => Definition.EffectText;

    public string EffectPreview => Definition.EffectLines.Count > 0 ? Definition.EffectLines[0] : string.Empty;

    public IReadOnlyList<string> EffectLines => Definition.EffectLines;

    public string Footer => Definition.Footer;

    public bool HasFooter => !string.IsNullOrWhiteSpace(Footer);

    /// <summary>按帮助手册整理的安装规则提示；不使用 tlidb 条目底部可能过时的“替换中型天赋点”文案。</summary>
    public string RuleHint => Definition.Category switch
    {
        DestinyCategory.Small => "安装后替换一个内环（Micro）节点原本效果；占用小型安装资格。",
        DestinyCategory.Medium => "安装后替换一个内环（Micro）节点原本效果；占用中型安装资格。",
        DestinyCategory.Kismet => "传奇中型命运：安装后替换一个内环（Micro）节点原本效果；占用中型安装资格。",
        DestinyCategory.DualKismet => "需要同时安装 2 个相同条目才会激活；占用中型安装资格。",
        DestinyCategory.Undetermined => "只能安装在未定宿命槽位；扩展额外命运槽位。",
        _ => string.Empty,
    };

    public bool IsDualKismet => Definition.IsDualKismet;

    public bool IsUndetermined => Definition.IsUndetermined;

    public ImageSource? Icon => Definition.HasIcon ? AssetImages.DestinyIcon(Definition.Icon) : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => Definition.HasIcon ? "命" : "缺";

    public string SearchText => Definition.SearchText;

    public string ToolTipText
    {
        get
        {
            var lines = new List<string> { $"{Name} · {CategoryName}" };
            if (!string.IsNullOrWhiteSpace(EffectText))
            {
                lines.Add(EffectText);
            }

            if (!string.IsNullOrWhiteSpace(RuleHint))
            {
                lines.Add(RuleHint);
            }

            return string.Join("\n", lines);
        }
    }
}

/// <summary>战斗契灵槽位（最多 3 个）：显示契灵、契约盘状态与已安装命运。</summary>
public sealed class PactSpiritSlotViewModel : ObservableObject
{
    private readonly PactSpiritSlot _slot;
    private readonly PactSpiritLoadout _loadout;
    private readonly Action<PactSpiritSlotViewModel> _onSelect;
    private IReadOnlyList<InstalledDestinyViewModel> _destinyItems = Array.Empty<InstalledDestinyViewModel>();
    private bool _isSelected;

    public PactSpiritSlotViewModel(
        PactSpiritSlot slot,
        PactSpiritLoadout loadout,
        Action<PactSpiritSlotViewModel> onSelect,
        Action<InstalledDestiny> onRemoveDestiny)
    {
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _loadout = loadout ?? throw new ArgumentNullException(nameof(loadout));
        _onSelect = onSelect;
        RemoveDestinyAction = onRemoveDestiny;
        SelectCommand = new RelayCommand(() => _onSelect(this));
        RefreshDestinies();
    }

    private Action<InstalledDestiny> RemoveDestinyAction { get; }

    public int Index => _slot.Index;

    public string DisplayName => _slot.DisplayName;

    public bool HasPactSpirit => !_slot.IsEmpty;

    public bool IsEmpty => _slot.IsEmpty;

    public string Name => _slot.PactSpirit?.Name ?? "空槽位";

    public string Subtitle
    {
        get
        {
            PactSpiritDefinition? definition = _slot.PactSpirit;
            return definition is null
                ? "点击选择战斗契灵"
                : $"{definition.Rarity.DisplayName()} · {definition.Category.DisplayName()}";
        }
    }

    public string Overview => _slot.PactSpirit?.Overview ?? string.Empty;

    public string EnhancementName => _slot.PactSpirit?.EnhancementName ?? string.Empty;

    public ImageSource? Icon => _slot.PactSpirit is { HasIcon: true } definition
        ? AssetImages.PactSpiritIcon(definition.Icon)
        : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => HasPactSpirit ? (HasIcon ? "契" : "缺") : "＋";

    public double PortraitLeft => PactContractBoardLayout.PortraitPosition(Index).X - PactContractBoardLayout.PortraitWidth / 2;
    public double PortraitTop => PactContractBoardLayout.PortraitPosition(Index).Y - PactContractBoardLayout.PortraitHeight / 2;

    public bool HasDestinies => _slot.HasDestinies;

    public int DestinyCount => _slot.DestinyCount;

    public string DestinyHeaderText => $"已安装命运 {DestinyCount} 件";

    public string DestinyEmptyHint => HasPactSpirit
        ? "点击契约盘内环节点可替换命运；点击未定宿命槽位可安装未定宿命"
        : "请先选择战斗契灵";

    public string BoardStatusText => HasPactSpirit
        ? "契约盘 10 / 10 增益节点已自动点满 · 内环 6 个可替换"
        : "尚未选择战斗契灵";

    public string ToolTipText
    {
        get
        {
            PactSpiritDefinition? definition = _slot.PactSpirit;
            if (definition is null)
            {
                return $"{DisplayName}：空槽位，点击选择战斗契灵";
            }

            var lines = new List<string>
            {
                $"{definition.Name} · {definition.Rarity.DisplayName()} · {definition.Category.DisplayName()}",
                definition.Overview,
            };
            if (definition.EnhancementModifiers.Count > 0)
            {
                lines.Add("【" + (string.IsNullOrWhiteSpace(definition.EnhancementName) ? "进攻强化" : definition.EnhancementName) + "】");
                lines.AddRange(definition.EnhancementModifiers);
            }

            if (definition.AscensionRewards.Count > 0)
            {
                lines.Add("【升阶奖励】");
                lines.AddRange(definition.AscensionRewards);
            }

            lines.Add("契约盘 10 个增益节点自动点满；命运只替换对应内环节点。");
            return string.Join("\n", lines);
        }
    }

    public IReadOnlyList<InstalledDestinyViewModel> DestinyItems
    {
        get => _destinyItems;
        private set
        {
            if (SetProperty(ref _destinyItems, value))
            {
                OnPropertyChanged(nameof(HasDestinies));
                OnPropertyChanged(nameof(DestinyCount));
                OnPropertyChanged(nameof(DestinyHeaderText));
            }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }

    public void RefreshDestinies()
    {
        InstalledDestiny[] installed = _loadout.InstalledDestinies
            .Where(item => item.SlotIndex == _slot.Index)
            .ToArray();
        DestinyItems = installed
            .Select(item => new InstalledDestinyViewModel(item, RemoveDestinyAction))
            .ToList();
        OnPropertyChanged(nameof(HasDestinies));
        OnPropertyChanged(nameof(DestinyCount));
        OnPropertyChanged(nameof(DestinyHeaderText));
        OnPropertyChanged(nameof(DestinyEmptyHint));
    }

    public void Refresh()
    {
        RefreshDestinies();
        OnPropertyChanged(nameof(HasPactSpirit));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Overview));
        OnPropertyChanged(nameof(EnhancementName));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(HasIcon));
        OnPropertyChanged(nameof(IconGlyph));
        OnPropertyChanged(nameof(BoardStatusText));
        OnPropertyChanged(nameof(ToolTipText));
    }
}

/// <summary>契约盘上的一个可点击节点（增益节点 / 未定宿命槽位 / 未定宿命扩展槽位）。</summary>
public sealed class PactBoardNodeViewModel : ObservableObject
{
    private readonly Action<PactBoardNodeViewModel> _onSelect;
    private bool _isSelected;

    public PactBoardNodeViewModel(
        int slotIndex,
        PactContractNodeDefinition? gainNode,
        int? gainNodeIndex,
        int? extraSlotIndex,
        DestinyDefinition? fate,
        string id,
        string name,
        string kindText,
        string iconFile,
        string iconGlyph,
        string effectText,
        double x,
        double y,
        double iconSize,
        int extraFateSlotCount,
        Action<PactBoardNodeViewModel> onSelect)
    {
        SlotIndex = slotIndex;
        GainNode = gainNode;
        GainNodeIndex = gainNodeIndex;
        ExtraSlotIndex = extraSlotIndex;
        Fate = fate;
        Id = id;
        Name = name;
        KindText = kindText;
        IconFile = iconFile;
        IconGlyph = iconGlyph;
        OriginalEffectText = effectText;
        X = x;
        Y = y;
        IconSize = iconSize;
        ExtraFateSlotCount = extraFateSlotCount;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(this));
    }

    public int SlotIndex { get; }

    public PactContractNodeDefinition? GainNode { get; }

    public int? GainNodeIndex { get; }

    public int? ExtraSlotIndex { get; }

    public DestinyDefinition? Fate { get; }

    public string Id { get; }

    public string Name { get; }

    public string KindText { get; }

    public string IconFile { get; }

    public string IconGlyph { get; }

    public string OriginalEffectText { get; }

    public double X { get; }

    public double Y { get; }

    public double IconSize { get; }

    /// <summary>未定宿命槽位当前扩展出的命运槽位数量（仅未定宿命槽位有意义）。</summary>
    public int ExtraFateSlotCount { get; }

    public double ButtonSize => IconSize + 12;

    public double CanvasLeft => X - ButtonSize / 2;

    public double CanvasTop => Y - ButtonSize / 2;

    public bool IsInnerNode => GainNode?.IsInnerNode == true;

    public bool IsUndeterminedSlot => GainNode?.IsUndeterminedFateSlot == true;

    public bool IsExtraFateSlot => ExtraSlotIndex.HasValue;

    public bool IsSocket => IsUndeterminedSlot || IsExtraFateSlot;

    public bool CanModifyFate => IsInnerNode || IsExtraFateSlot || IsUndeterminedSlot;

    public bool HasFate => Fate is not null;

    public string FateName => Fate?.Name ?? string.Empty;

    public string FateCategoryName => Fate?.CategoryName ?? string.Empty;

    public string FateEffectText => Fate?.EffectText ?? string.Empty;

    public bool ShowFateMarker => Fate is not null;

    public string MarkerText => IsUndeterminedSlot ? "未" : IsExtraFateSlot ? "槽" : "命";

    public string IconSourceText => Fate is not null ? Fate.Icon : IconFile;

    public ImageSource? Icon => Fate is not null
        ? AssetImages.DestinyIcon(Fate.Icon)
        : AssetImages.ContractNodeIcon(IconFile);

    public bool HasIcon => Icon is not null;

    public string StatusText
    {
        get
        {
            if (IsUndeterminedSlot)
            {
                return HasFate ? "未定宿命已安装" : "未安装未定宿命";
            }

            if (IsExtraFateSlot)
            {
                return HasFate ? "已安装命运" : "空槽";
            }

            if (Fate is not null)
            {
                return "已被命运替换";
            }

            return "生效";
        }
    }

    public string ToolTipText
    {
        get
        {
            var lines = new List<string> { Name, KindText };
            if (!string.IsNullOrWhiteSpace(OriginalEffectText))
            {
                lines.Add(OriginalEffectText);
            }

            if (Fate is not null)
            {
                lines.Add("已安装：" + Fate.Name);
                lines.Add(Fate.EffectText);
            }

            lines.Add(StatusText);
            return string.Join("\n", lines);
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }
}

/// <summary>契约盘上一条白色连线。</summary>
public sealed class PactBoardConnectionViewModel
{
    public PactBoardConnectionViewModel(double x1, double y1, double x2, double y2, bool isExtra = false)
    {
        X1 = x1;
        Y1 = y1;
        X2 = x2;
        Y2 = y2;
        IsExtra = isExtra;
    }

    public double X1 { get; }

    public double Y1 { get; }

    public double X2 { get; }

    public double Y2 { get; }

    public bool IsExtra { get; }

    public double StrokeThickness => IsExtra ? 2 : 4;

    public double StrokeOpacity => IsExtra ? 0.34 : 0.58;
}

/// <summary>已生效增益分组：标题 + 效果行。用于分开统计契灵基础、契约盘节点与命运。</summary>
public sealed class PactGainGroupViewModel
{
    public PactGainGroupViewModel(string title, IReadOnlyList<string> lines, string statusText, bool isMuted)
    {
        Title = title;
        Lines = lines;
        StatusText = statusText;
        IsMuted = isMuted;
    }

    public string Title { get; }

    public IReadOnlyList<string> Lines { get; }

    public string StatusText { get; }

    public bool IsMuted { get; }

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);
}
