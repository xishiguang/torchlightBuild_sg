using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.PactSpirits;

namespace TorchlightBuild.App.ViewModels;

/// <summary>契灵页内部的四个子页签（战斗契灵 / 契约板 / 命运 / 掉落契灵）。</summary>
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

/// <summary>战斗契灵槽位（最多 3 个）。</summary>
public sealed class PactSpiritSlotViewModel : ObservableObject
{
    private readonly PactSpiritSlot _slot;
    private bool _isSelected;

    public PactSpiritSlotViewModel(PactSpiritSlot slot, Action<PactSpiritSlotViewModel> onSelect)
    {
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        SelectCommand = new RelayCommand(() => onSelect(this));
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
                ? "从下方契灵列表选择"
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

    public string IconGlyph => HasPactSpirit ? (HasIcon ? "契" : "缺") : "空";

    public string ToolTipText
    {
        get
        {
            PactSpiritDefinition? definition = _slot.PactSpirit;
            if (definition is null)
            {
                return $"{DisplayName}：空槽位";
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

            return string.Join("\n", lines);
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public RelayCommand SelectCommand { get; }

    public PactSpiritDefinition? Definition => _slot.PactSpirit;

    /// <summary>槽位内容变更后刷新所有展示属性。</summary>
    public void Refresh()
    {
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
        OnPropertyChanged(nameof(ToolTipText));
        OnPropertyChanged(nameof(Definition));
    }
}

/// <summary>手动契约板节点。</summary>
public sealed class PactBoardNodeViewModel : ObservableObject
{
    private readonly PactBoardNode _node;
    private readonly Action<PactBoardNodeViewModel> _onSelect;
    private readonly Action _onActiveChanged;
    private bool _isSelected;

    public PactBoardNodeViewModel(
        PactBoardNode node,
        double left,
        double top,
        Action<PactBoardNodeViewModel> onSelect,
        Action onActiveChanged)
    {
        _node = node ?? throw new ArgumentNullException(nameof(node));
        Left = left;
        Top = top;
        _onSelect = onSelect;
        _onActiveChanged = onActiveChanged;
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
            _onActiveChanged();
        }
    }

    public string ToggleLabel => IsActive ? "取消点亮" : "点亮此节点";

    public string DisplayTitle => Label;

    public string ToolTipText
    {
        get
        {
            var lines = new List<string> { DisplayTitle, EffectDisplay, IsActive ? "已点亮" : "未点亮" };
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
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(ToolTipText));
    }
}
