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

/// <summary>契灵选择弹窗中的等级选项（1~6 级，默认 6 级）。</summary>
public sealed class PactSpiritLevelOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public PactSpiritLevelOptionViewModel(int level, Action<PactSpiritLevelOptionViewModel> onSelect)
    {
        Level = PactSpiritLevelRules.Clamp(level);
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public int Level { get; }

    public string Label => PactSpiritLevelRules.DisplayName(Level);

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

/// <summary>命运筛选胶囊（全部 / 小型 / 中型 / 天命 / 双生天命）。</summary>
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

    /// <summary>按实际规则整理的安装提示；tlidb 条目底部文案与当前帮助手册存在差异时不直接展示。</summary>
    public string RuleHint => Definition.Category switch
    {
        DestinyCategory.Small => "只能替换内环节点，占用小型安装资格。",
        DestinyCategory.Medium => "只能替换中环节点，占用中型安装资格。",
        DestinyCategory.Kismet => "传奇中型命运：只能替换中环节点，占用中型安装资格。",
        DestinyCategory.DualKismet => "需要同时安装 2 个相同条目才会激活；只能替换中环节点，占用中型安装资格。",
        DestinyCategory.Undetermined => "只能安装在未定宿命槽位；固定预留 5 个额外命运槽位（最多 3 个中型命运）。",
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

/// <summary>
/// 契约盘上的一个可点击节点（内环 / 中环 / 外环 / 未定宿命槽位 / 额外命运槽位）。
/// 显示图标、主标签与副标签（原节点名 / 已安装命运 / 解锁状态）。
/// </summary>
public sealed class PactBoardNodeViewModel : ObservableObject
{
    private readonly Action<PactBoardNodeViewModel> _onSelect;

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
        bool isLocked,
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
        IconFile = iconFile ?? string.Empty;
        IconGlyph = iconGlyph ?? "缺";
        OriginalEffectText = effectText ?? string.Empty;
        IsLocked = isLocked;
        _onSelect = onSelect;
        SelectCommand = new RelayCommand(() => _onSelect(this));

        IconSize = DetermineIconSize();
        ButtonSize = IconSize + 12;

        if (IsUndeterminedSlot)
        {
            PrimaryLabel = "未定宿命";
        }
        else if (IsExtraFateSlot)
        {
            PrimaryLabel = $"槽位 {(ExtraSlotIndex ?? 0) + 1}";
        }
        else
        {
            PrimaryLabel = Name;
        }

        if (IsLocked)
        {
            SecondaryLabel = "未解锁";
        }
        else if (HasFate)
        {
            SecondaryLabel = FateName;
        }
        else if (IsUndeterminedSlot)
        {
            SecondaryLabel = "未安装";
        }
        else if (IsExtraFateSlot)
        {
            SecondaryLabel = "空槽";
        }
        else
        {
            SecondaryLabel = string.Empty;
        }

        LabelWidth = IsSocket ? 62 : 104;
    }

    public int SlotIndex { get; }

    public PactContractNodeDefinition? GainNode { get; }

    public int? GainNodeIndex { get; }

    public int? ExtraSlotIndex { get; }

    public DestinyDefinition? Fate { get; }

    public string Id { get; }

    /// <summary>完整名称（弹窗标题 / 搜索用）。</summary>
    public string Name { get; }

    public string KindText { get; }

    public string IconFile { get; }

    public string IconGlyph { get; }

    public string OriginalEffectText { get; }

    public bool IsLocked { get; }

    public double IconSize { get; }

    public double ButtonSize { get; }

    public string PrimaryLabel { get; }

    public string SecondaryLabel { get; }

    public bool HasSecondaryLabel => !string.IsNullOrWhiteSpace(SecondaryLabel);

    public double LabelWidth { get; }

    public bool CanSelect => !IsLocked;

    public bool IsGainNode => GainNode?.IsGainNode == true;

    public bool IsInnerNode => GainNode?.IsInnerNode == true;

    public bool IsMiddleNode => GainNode?.IsMiddleNode == true;

    public bool IsOuterNode => GainNode?.IsOuterNode == true;

    public bool IsUndeterminedSlot => GainNode?.IsUndeterminedFateSlot == true;

    public bool IsExtraFateSlot => ExtraSlotIndex.HasValue;

    public bool IsSocket => IsUndeterminedSlot || IsExtraFateSlot;

    public bool HasFate => Fate is not null;

    public string FateName => Fate?.Name ?? string.Empty;

    public string FateCategoryName => Fate?.CategoryName ?? string.Empty;

    public string FateEffectText => Fate?.EffectText ?? string.Empty;

    public ImageSource? Icon
    {
        get
        {
            if (Fate is not null)
            {
                return AssetImages.DestinyIcon(Fate.Icon);
            }

            if (!IsLocked && !string.IsNullOrWhiteSpace(IconFile))
            {
                return AssetImages.ContractNodeIcon(IconFile);
            }

            return null;
        }
    }

    public bool HasIcon => Icon is not null;

    public string StatusText
    {
        get
        {
            if (IsLocked)
            {
                return "未解锁（安装未定宿命后开放）";
            }

            if (IsUndeterminedSlot)
            {
                return HasFate ? "未定宿命已安装" : "未安装未定宿命";
            }

            if (IsExtraFateSlot)
            {
                return HasFate ? "已安装命运" : "空槽";
            }

            if (IsOuterNode)
            {
                return "永久生效（不可替换）";
            }

            if (HasFate)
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
            if (IsLocked)
            {
                lines.Add("安装未定宿命后解锁；未定宿命固定提供 5 个额外命运槽位。");
                return string.Join("\n", lines);
            }

            if (!string.IsNullOrWhiteSpace(OriginalEffectText))
            {
                lines.Add(OriginalEffectText);
            }

            if (Fate is not null)
            {
                lines.Add("已安装：" + Fate.Name);
                lines.Add(Fate.EffectText);
            }
            else if (IsUndeterminedSlot)
            {
                lines.Add("点击安装未定宿命；安装后解锁下方 5 个额外命运槽位。");
            }
            else if (IsExtraFateSlot)
            {
                lines.Add("点击安装命运；可安装小型或中型命运（天命 / 双生天命按中型计入）。");
            }

            lines.Add(StatusText);
            return string.Join("\n", lines);
        }
    }

    public RelayCommand SelectCommand { get; }

    private double DetermineIconSize()
    {
        if (GainNode is { IsGainNode: true })
        {
            return GainNode.Kind switch
            {
                PactContractNodeKind.Inner => 31,
                PactContractNodeKind.Middle => 46,
                PactContractNodeKind.Outer => 61,
                _ => 31,
            };
        }

        if (IsUndeterminedSlot)
        {
            return 36;
        }

        if (IsExtraFateSlot)
        {
            if (IsLocked)
            {
                return 30;
            }

            if (Fate is null)
            {
                return 34;
            }

            return Fate.SlotGroup == DestinySlotGroup.Medium ? 40 : 30;
        }

        return 34;
    }
}

/// <summary>战斗契灵槽位（最多 3 个）：按外环 / 中环 / 内环 / 未定宿命分组展示契约盘。</summary>
public sealed class PactSpiritSlotViewModel : ObservableObject
{
    private readonly PactSpiritSlot _slot;
    private readonly Action<PactBoardNodeViewModel> _onSelectNode;
    private IReadOnlyList<PactBoardNodeViewModel> _outerNodes = Array.Empty<PactBoardNodeViewModel>();
    private IReadOnlyList<PactBoardNodeViewModel> _middleNodes = Array.Empty<PactBoardNodeViewModel>();
    private IReadOnlyList<PactBoardNodeViewModel> _innerNodes = Array.Empty<PactBoardNodeViewModel>();
    private IReadOnlyList<PactBoardNodeViewModel> _socketAndExtraNodes = Array.Empty<PactBoardNodeViewModel>();

    public PactSpiritSlotViewModel(
        PactSpiritSlot slot,
        Action<PactBoardNodeViewModel> onSelectNode)
    {
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _onSelectNode = onSelectNode ?? throw new ArgumentNullException(nameof(onSelectNode));
        BuildNodes();
    }

    public int Index => _slot.Index;

    public string DisplayName => _slot.DisplayName;

    public string SlotTitle => "槽位 " + (Index + 1);

    public bool HasPactSpirit => !_slot.IsEmpty;

    public bool IsEmpty => _slot.IsEmpty;

    public string Name => _slot.PactSpirit?.Name ?? "空槽位";

    public string Subtitle
    {
        get
        {
            PactSpiritDefinition? definition = _slot.PactSpirit;
            return definition is null
                ? "点击头像选择战斗契灵"
                : $"{PactSpiritLevelRules.DisplayName(_slot.Level)} · {definition.Rarity.DisplayName()} · {definition.Category.DisplayName()}";
        }
    }

    /// <summary>当前契灵等级（1~6 级）。</summary>
    public int Level => _slot.Level;

    public string LevelText => PactSpiritLevelRules.DisplayName(_slot.Level);

    public string Overview => _slot.PactSpirit?.Overview ?? string.Empty;

    public ImageSource? Icon => _slot.PactSpirit is { HasIcon: true } definition
        ? AssetImages.PactSpiritIcon(definition.Icon)
        : null;

    public bool HasIcon => Icon is not null;

    public string IconGlyph => HasPactSpirit ? (HasIcon ? "契" : "缺") : "＋";

    public bool HasDestinies => _slot.HasDestinies;

    public int DestinyCount => _slot.DestinyCount;

    public string DestinyCountText => HasPactSpirit ? $"已安装命运 {DestinyCount} 件" : string.Empty;

    public string BoardStatusText => HasPactSpirit
        ? "契约盘 10 个增益节点自动生效 · 外环节点永久生效 · 内环 / 中环可替换"
        : "尚未选择战斗契灵";

    public string ExtraSlotStatusText
    {
        get
        {
            if (!HasPactSpirit)
            {
                return string.Empty;
            }

            if (!_slot.HasUndeterminedFate)
            {
                return "安装未定宿命后解锁 5 个额外命运槽位";
            }

            int used = _slot.ExtraFateSlots.Count(destiny => destiny is not null);
            return $"额外槽位 {used}/5 · 中型 {_slot.ExtraMediumFateCount}/{DestinyRules.MaxExtraMediumFates}";
        }
    }

    public string ToolTipText
    {
        get
        {
            PactSpiritDefinition? definition = _slot.PactSpirit;
            if (definition is null)
            {
                return $"{DisplayName}：空槽位，点击选择战斗契灵。";
            }

            var lines = new List<string>
            {
                $"{definition.Name} · {PactSpiritLevelRules.DisplayName(_slot.Level)} · {definition.Rarity.DisplayName()} · {definition.Category.DisplayName()}",
                definition.Overview,
                "契约盘 10 个增益节点自动生效；外环节点永久生效（属性随契灵等级 1~6 级变化），内环 / 中环可被对应大小的命运替换。",
            };
            if (_slot.HasUndeterminedFate)
            {
                lines.Add(ExtraSlotStatusText);
            }

            return string.Join("\n", lines);
        }
    }

    public IReadOnlyList<PactBoardNodeViewModel> OuterNodes
    {
        get => _outerNodes;
        private set => SetProperty(ref _outerNodes, value);
    }

    public IReadOnlyList<PactBoardNodeViewModel> MiddleNodes
    {
        get => _middleNodes;
        private set => SetProperty(ref _middleNodes, value);
    }

    public IReadOnlyList<PactBoardNodeViewModel> InnerNodes
    {
        get => _innerNodes;
        private set => SetProperty(ref _innerNodes, value);
    }

    /// <summary>未定宿命槽位 + 固定 5 个额外命运槽位（安装前显示为未解锁占位）。</summary>
    public IReadOnlyList<PactBoardNodeViewModel> SocketAndExtraNodes
    {
        get => _socketAndExtraNodes;
        private set => SetProperty(ref _socketAndExtraNodes, value);
    }

    public void Refresh()
    {
        BuildNodes();
        OnPropertyChanged(nameof(HasPactSpirit));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(Overview));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(HasIcon));
        OnPropertyChanged(nameof(IconGlyph));
        OnPropertyChanged(nameof(HasDestinies));
        OnPropertyChanged(nameof(DestinyCount));
        OnPropertyChanged(nameof(DestinyCountText));
        OnPropertyChanged(nameof(BoardStatusText));
        OnPropertyChanged(nameof(ExtraSlotStatusText));
        OnPropertyChanged(nameof(ToolTipText));
    }

    private void BuildNodes()
    {
        PactSpiritDefinition? definition = _slot.PactSpirit;
        if (definition is null)
        {
            OuterNodes = Array.Empty<PactBoardNodeViewModel>();
            MiddleNodes = Array.Empty<PactBoardNodeViewModel>();
            InnerNodes = Array.Empty<PactBoardNodeViewModel>();
            SocketAndExtraNodes = Array.Empty<PactBoardNodeViewModel>();
            return;
        }

        OuterNodes = definition.GainNodes
            .Where(node => node.IsOuterNode)
            .Select(CreateGainNode)
            .ToList();
        MiddleNodes = definition.GainNodes
            .Where(node => node.IsMiddleNode)
            .Select(CreateGainNode)
            .ToList();
        // tlidb 数据顺序为 [攻击×2, 暴击×2, 攻速×2]；在卡片中按行优先排成 3 列 × 2 行，
        // 因此先把每对相同节点的第一个 / 第二个拆开排列，使同一列的上下两个节点相同。
        InnerNodes = definition.GainNodes
            .Where(node => node.IsInnerNode)
            .OrderBy(node => node.Index % 2)
            .ThenBy(node => node.Index)
            .Select(CreateGainNode)
            .ToList();

        var socketAndExtras = new List<PactBoardNodeViewModel>(6);
        if (definition.UndeterminedFateSlot is { } undeterminedNode)
        {
            socketAndExtras.Add(new PactBoardNodeViewModel(
                _slot.Index,
                undeterminedNode,
                null,
                null,
                _slot.UndeterminedFate,
                $"slot-{_slot.Index}-undetermined",
                "未定宿命槽位",
                "未定宿命槽位 · 点击安装 / 管理",
                undeterminedNode.Icon,
                "未",
                string.Empty,
                isLocked: false,
                _onSelectNode));
        }

        bool undeterminedInstalled = _slot.HasUndeterminedFate;
        for (int i = 0; i < DestinyRules.MaxExtraFateSlots; i++)
        {
            PactContractNodeDefinition? slotNode = i < definition.FateSlots.Count ? definition.FateSlots[i] : null;
            DestinyDefinition? extraFate = undeterminedInstalled ? _slot.GetExtraFate(i) : null;
            socketAndExtras.Add(new PactBoardNodeViewModel(
                _slot.Index,
                null,
                null,
                i,
                extraFate,
                $"slot-{_slot.Index}-extra-{i}",
                $"未定宿命扩展槽位 {i + 1}",
                undeterminedInstalled
                    ? "未定宿命扩展槽位 · 可安装小型或中型命运"
                    : "未定宿命扩展槽位 · 安装未定宿命后解锁",
                undeterminedInstalled ? slotNode?.Icon ?? string.Empty : string.Empty,
                undeterminedInstalled ? "槽" : "锁",
                string.Empty,
                isLocked: !undeterminedInstalled,
                _onSelectNode));
        }

        SocketAndExtraNodes = socketAndExtras;

        PactBoardNodeViewModel CreateGainNode(PactContractNodeDefinition node)
        {
            DestinyDefinition? fate = _slot.GetNodeDestiny(node.Index);
            string kindText = node.RingDisplayName + "节点 · " + node.Kind switch
            {
                PactContractNodeKind.Inner => "可替换小型天命",
                PactContractNodeKind.Middle => "可替换中型天命",
                PactContractNodeKind.Outer => $"永久生效，不可替换 · {PactSpiritLevelRules.DisplayName(_slot.Level)}",
                _ => "契约盘节点",
            };
            string effectText = node.IsOuterNode
                ? definition.GetLevelEffectText(_slot.Level)
                : node.EffectText;
            return new PactBoardNodeViewModel(
                _slot.Index,
                node,
                node.Index,
                null,
                fate,
                $"slot-{_slot.Index}-gain-{node.Index}",
                node.Name,
                kindText,
                node.Icon,
                "契",
                effectText,
                isLocked: false,
                _onSelectNode);
        }
    }
}

/// <summary>三大类增益下拉框中的一个选项：类别名称 + 当前摘要。</summary>
public sealed class PactGainCategoryOptionViewModel : ObservableObject
{
    private string _summary = string.Empty;

    public PactGainCategoryOptionViewModel(string key, string title)
    {
        Key = key;
        Title = title;
    }

    public string Key { get; }

    public string Title { get; }

    public string Summary
    {
        get => _summary;
        set
        {
            if (SetProperty(ref _summary, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(DisplayText));
            }
        }
    }

    public string DisplayText => string.IsNullOrWhiteSpace(Summary) ? Title : $"{Title} · {Summary}";
}

/// <summary>增益分组：标题 + 效果行。用于分开统计契灵基础 / 外环、内环中环节点与命运。</summary>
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
}
