using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>契灵页内部子页签（当前：契约板 / 掉落契灵）。</summary>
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

    public string ContractPointText => Definition.ContractPointText;

    public bool HasContractPoint => !string.IsNullOrWhiteSpace(ContractPointText);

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

            if (HasContractPoint)
            {
                lines.Add(ContractPointText);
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

            if (HasContractPoint)
            {
                lines.Add(ContractPointText);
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
    public InstalledDestinyViewModel(
        DestinyDefinition definition,
        int indexInSlot,
        bool isActive,
        Action onRemove)
    {
        Definition = definition;
        IndexInSlot = indexInSlot;
        IsActive = isActive;
        RemoveCommand = new RelayCommand(onRemove);
    }

    public DestinyDefinition Definition { get; }

    public int IndexInSlot { get; }

    public bool IsActive { get; }

    public string Name => Definition.Name;

    public string CategoryName => Definition.CategoryName;

    public bool IsDualKismet => Definition.IsDualKismet;

    public bool IsInactive => IsDualKismet && !IsActive;

    public string StatusText => IsInactive ? "未激活（需 2 个相同）" : "生效";

    public ImageSource? Icon => Definition.HasIcon ? AssetImages.DestinyIcon(Definition.Icon) : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => Definition.HasIcon ? "命" : "缺";

    public string ToolTipText => $"{Name} · {CategoryName}\n{Definition.EffectText}";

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

    public string SlotGroupName => Definition.SlotGroup.DisplayName();

    public string EffectText => Definition.EffectText;

    public string EffectPreview => Definition.EffectLines.Count > 0 ? Definition.EffectLines[0] : string.Empty;

    public IReadOnlyList<string> EffectLines => Definition.EffectLines;

    public string Footer => Definition.Footer;

    public bool HasFooter => !string.IsNullOrWhiteSpace(Footer);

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

            if (HasFooter)
            {
                lines.Add(Footer);
            }

            return string.Join("\n", lines);
        }
    }
}

/// <summary>战斗契灵槽位（最多 3 个）：显示契灵、命运与抵消状态。</summary>
public sealed class PactSpiritSlotViewModel : ObservableObject
{
    private readonly PactSpiritSlot _slot;
    private readonly Action<PactSpiritSlotViewModel> _onSelect;
    private readonly Action<int, int> _onRemoveDestiny;
    private readonly Func<DestinyDefinition, bool> _isDestinyActive;
    private IReadOnlyList<InstalledDestinyViewModel> _destinyItems = Array.Empty<InstalledDestinyViewModel>();
    private bool _isSelected;

    public PactSpiritSlotViewModel(
        PactSpiritSlot slot,
        Action<PactSpiritSlotViewModel> onSelect,
        Action<int, int> onRemoveDestiny,
        Func<DestinyDefinition, bool> isDestinyActive)
    {
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _onSelect = onSelect;
        _onRemoveDestiny = onRemoveDestiny;
        _isDestinyActive = isDestinyActive;
        SelectCommand = new RelayCommand(() => _onSelect(this));
        RefreshDestinies();
    }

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

    public string ContractPointText => _slot.PactSpirit?.ContractPointText ?? string.Empty;

    public bool HasContractPoint => !string.IsNullOrWhiteSpace(ContractPointText);

    public string EnhancementName => _slot.PactSpirit?.EnhancementName ?? string.Empty;

    public ImageSource? Icon => _slot.PactSpirit is { HasIcon: true } definition
        ? AssetImages.PactSpiritIcon(definition.Icon)
        : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => HasPactSpirit ? (HasIcon ? "契" : "缺") : "＋";

    public bool IsOffset => _slot.IsOffset;

    public bool HasDestinies => _slot.HasDestinies;

    public int DestinyCount => _slot.DestinyCount;

    public string DestinyHeaderText => $"已安装命运 {DestinyCount} 件";

    public string DestinyEmptyHint => HasPactSpirit
        ? "尚未安装命运；安装后该契灵原属性将被抵消"
        : "请先选择战斗契灵，再为其安装命运";

    public string OriginalStatusText
    {
        get
        {
            if (!HasPactSpirit)
            {
                return "尚未选择战斗契灵";
            }

            return IsOffset
                ? "原属性已抵消（含契约点加成）"
                : "原属性与契约点加成生效";
        }
    }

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
            if (!string.IsNullOrWhiteSpace(definition.ContractPointText))
            {
                lines.Add(definition.ContractPointText);
            }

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

            if (IsOffset)
            {
                lines.Add("【已安装命运：原属性与契约点加成被抵消】");
            }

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
        var items = new List<InstalledDestinyViewModel>(_slot.Destinies.Count);
        int slotIndex = _slot.Index;
        for (int i = 0; i < _slot.Destinies.Count; i++)
        {
            int destinyIndex = i;
            DestinyDefinition destiny = _slot.Destinies[i];
            items.Add(new InstalledDestinyViewModel(
                destiny,
                i,
                _isDestinyActive(destiny),
                () => _onRemoveDestiny(slotIndex, destinyIndex)));
        }

        DestinyItems = items;
        OnPropertyChanged(nameof(HasDestinies));
        OnPropertyChanged(nameof(DestinyCount));
        OnPropertyChanged(nameof(DestinyHeaderText));
        OnPropertyChanged(nameof(DestinyEmptyHint));
    }

    /// <summary>槽位内容变更后刷新所有展示属性。</summary>
    public void Refresh()
    {
        RefreshDestinies();
        OnPropertyChanged(nameof(HasPactSpirit));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Overview));
        OnPropertyChanged(nameof(ContractPointText));
        OnPropertyChanged(nameof(HasContractPoint));
        OnPropertyChanged(nameof(EnhancementName));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(HasIcon));
        OnPropertyChanged(nameof(IconGlyph));
        OnPropertyChanged(nameof(IsOffset));
        OnPropertyChanged(nameof(OriginalStatusText));
        OnPropertyChanged(nameof(ToolTipText));
    }
}

/// <summary>手动契约板节点。</summary>
public sealed class PactBoardNodeViewModel : ObservableObject
{
    private readonly PactBoardNode _node;
    private readonly Action<PactBoardNodeViewModel> _onSelect;
    private readonly Action _onChanged;
    private bool _isSelected;

    public PactBoardNodeViewModel(
        PactBoardNode node,
        double left,
        double top,
        Action<PactBoardNodeViewModel> onSelect,
        Action onChanged)
    {
        _node = node ?? throw new ArgumentNullException(nameof(node));
        Left = left;
        Top = top;
        _onSelect = onSelect;
        _onChanged = onChanged;
        SelectCommand = new RelayCommand(() => _onSelect(this));
        ToggleCommand = new RelayCommand(() => IsActive = !IsActive);
    }

    public string Id => _node.Id;

    public int RegionIndex => _node.RegionIndex;

    public string RegionName => PactBoardPlan.RegionName(_node.RegionIndex);

    public PactBoardRing Ring => _node.Ring;

    public string RingName => PactBoardPlan.RingName(_node.Ring);

    public string IndexText => (_node.IndexInRing + 1).ToString();

    public double Left { get; }

    public double Top { get; }

    public string Label
    {
        get => _node.Label;
        set
        {
            string next = string.IsNullOrWhiteSpace(value) ? _node.DefaultLabel : value.Trim();
            if (string.Equals(_node.Label, next, StringComparison.Ordinal))
            {
                return;
            }

            _node.Label = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayTitle));
            OnPropertyChanged(nameof(ToolTipText));
            _onChanged();
        }
    }

    public string Effect
    {
        get => _node.Effect;
        set
        {
            string next = (value ?? string.Empty).Trim();
            if (string.Equals(_node.Effect, next, StringComparison.Ordinal))
            {
                return;
            }

            _node.Effect = next;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectDisplay));
            OnPropertyChanged(nameof(ToolTipText));
            _onChanged();
        }
    }

    public string EffectDisplay => string.IsNullOrWhiteSpace(_node.Effect) ? "（未填写效果）" : _node.Effect;

    public bool IsActive
    {
        get => _node.IsActive;
        set
        {
            if (_node.IsActive == value)
            {
                return;
            }

            _node.IsActive = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ToggleLabel));
            OnPropertyChanged(nameof(StatusText));
            _onChanged();
        }
    }

    public bool HasEffect => !string.IsNullOrWhiteSpace(_node.Effect);

    public string ToggleLabel => IsActive ? "取消点亮" : "点亮此节点";

    public string StatusText => IsActive ? "已点亮" : "未点亮";

    public string DisplayTitle => Label;

    public string ToolTipText
    {
        get
        {
            var lines = new List<string> { DisplayTitle, EffectDisplay, StatusText };
            return string.Join("\n", lines);
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }

    public RelayCommand ToggleCommand { get; }

    public void RefreshFromModel()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Effect));
        OnPropertyChanged(nameof(EffectDisplay));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(ToggleLabel));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(ToolTipText));
    }
}

/// <summary>已生效增益分组：标题 + 效果行。用于分开统计契灵、命运与契约板节点。</summary>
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
