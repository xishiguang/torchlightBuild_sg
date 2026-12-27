using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>非传奇类型详情中的一种形状（含图标）。</summary>
public sealed class DivinityShapeItemViewModel
{
    public DivinityShapeItemViewModel(string shapeId, string name, string itemId, string icon)
    {
        ShapeId = shapeId;
        Name = name;
        ItemId = itemId;
        IconSource = AssetImages.DivinitySlateIcon(icon);
    }

    public string ShapeId { get; }

    public string Name { get; }

    public string ItemId { get; }

    public ImageSource? IconSource { get; }
}

/// <summary>规则分组（标题 + 多行文本）。</summary>
public sealed class DivinityRuleBlockViewModel
{
    public DivinityRuleBlockViewModel(string title, IEnumerable<string> lines)
    {
        Title = title;
        Lines = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).ToList();
    }

    public string Title { get; }

    public IReadOnlyList<string> Lines { get; }

    public bool HasLines => Lines.Count > 0;
}

/// <summary>
/// 「神格分类」图鉴：基础规则、非传奇 6 类（+ 新神额外 27 条）、传奇 7 种、核心天赋 163 条、冥王 3 种。
/// </summary>
public sealed class DivinityLibraryViewModel : ObservableObject
{
    private readonly DivinitySlateDatabase _database;
    private readonly IReadOnlyList<DivinityTabOptionViewModel> _sections;
    private DivinityTabOptionViewModel _selectedSection;

    private readonly IReadOnlyList<DivinityNonLegendaryTypeOptionViewModel> _nonLegendaryTypes;
    private DivinityNonLegendaryTypeOptionViewModel _selectedType;
    private IReadOnlyList<DivinityShapeItemViewModel> _selectedShapes = Array.Empty<DivinityShapeItemViewModel>();

    private readonly IReadOnlyList<DivinityTabOptionViewModel> _talentKindFilters;
    private DivinityTabOptionViewModel _selectedTalentKindFilter;
    private IReadOnlyList<DivinitySlateTalentDefinition> _nonLegendaryTalentSource = Array.Empty<DivinitySlateTalentDefinition>();
    private IReadOnlyList<DivinitySlateTalentDefinition> _nonLegendaryTalentResults = Array.Empty<DivinitySlateTalentDefinition>();
    private string _nonLegendaryTalentSearch = string.Empty;

    private IReadOnlyList<DivinitySlateTalentDefinition> _coreTalentResults = Array.Empty<DivinitySlateTalentDefinition>();
    private string _coreTalentSearch = string.Empty;

    private readonly IReadOnlyList<DivinityRuleBlockViewModel> _ruleBlocks;

    public DivinityLibraryViewModel()
        : this(DivinitySlateDatabase.Default)
    {
    }

    public DivinityLibraryViewModel(DivinitySlateDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));

        var sections = new List<DivinityTabOptionViewModel>
        {
            new("rules", "基础规则", SelectSection),
            new("nonlegendary", "非传奇神格石板", SelectSection),
            new("legendary", "传奇神格石板", SelectSection),
            new("core", "核心天赋", SelectSection),
            new("nether", "冥王神格石板", SelectSection),
        };
        _sections = sections;
        _selectedSection = sections[1];
        _selectedSection.IsSelected = true;

        var types = new List<DivinityNonLegendaryTypeOptionViewModel>();
        foreach (DivinitySlateTypeDefinition type in _database.NonLegendaryTypes)
        {
            types.Add(new DivinityNonLegendaryTypeOptionViewModel(
                type,
                $"小型 {type.SmallTalentCount} · 中型 {type.MediumTalentCount} · 传奇中型 {type.LegendaryMediumTalentCount}"));
        }

        if (_database.ExtraTalents.Count > 0)
        {
            types.Add(new DivinityNonLegendaryTypeOptionViewModel(_database.ExtraTalents.Count));
        }

        _nonLegendaryTypes = types;
        _selectedType = types[0];

        var kindFilters = new List<DivinityTabOptionViewModel>
        {
            new("all", "全部", SelectTalentKind),
            new("small", "小型", SelectTalentKind),
            new("medium", "中型", SelectTalentKind),
            new("legendary", "传奇中型", SelectTalentKind),
        };
        _talentKindFilters = kindFilters;
        _selectedTalentKindFilter = kindFilters[0];
        _selectedTalentKindFilter.IsSelected = true;

        _ruleBlocks = BuildRuleBlocks();

        RefreshSelectedType();
        ApplyNonLegendaryTalentFilter();
        ApplyCoreTalentFilter();
    }

    // ==================== 分类切换 ====================

    public IReadOnlyList<DivinityTabOptionViewModel> Sections => _sections;

    public bool IsRulesSection => _selectedSection.Key == "rules";

    public bool IsNonLegendarySection => _selectedSection.Key == "nonlegendary";

    public bool IsLegendarySection => _selectedSection.Key == "legendary";

    public bool IsCoreSection => _selectedSection.Key == "core";

    public bool IsNetherSection => _selectedSection.Key == "nether";

    public string SelectedSectionTitle => _selectedSection.Label;

    private void SelectSection(DivinityTabOptionViewModel tab)
    {
        if (ReferenceEquals(_selectedSection, tab))
        {
            return;
        }

        _selectedSection.IsSelected = false;
        _selectedSection = tab;
        _selectedSection.IsSelected = true;
        OnPropertyChanged(nameof(SelectedSectionTitle));
        OnPropertyChanged(nameof(IsRulesSection));
        OnPropertyChanged(nameof(IsNonLegendarySection));
        OnPropertyChanged(nameof(IsLegendarySection));
        OnPropertyChanged(nameof(IsCoreSection));
        OnPropertyChanged(nameof(IsNetherSection));
    }

    // ==================== 规则 ====================

    public DivinitySlateRules Rules => _database.Rules;

    public IReadOnlyList<DivinityRuleBlockViewModel> RuleBlocks => _ruleBlocks;

    private IReadOnlyList<DivinityRuleBlockViewModel> BuildRuleBlocks()
    {
        DivinitySlateRules rules = _database.Rules;
        return new List<DivinityRuleBlockViewModel>
        {
            new("基础概述", new[] { rules.Overview, rules.BoardConcept }),
            new("掉落", rules.DropRules),
            new("形状与类别", new[]
            {
                rules.ShapeNote,
                rules.CategoryNote,
                $"每块非传奇神格石板占用 {rules.NonLegendaryCellCount} 格；最高 {rules.NonLegendaryMaxTalentAffixes} 条天赋词缀，理论上最多可同时拥有 {rules.NonLegendaryMaxLegendaryMediumTalents} 条传奇中型天赋。",
            }),
            new("神格生效上限", new[] { rules.CapNote }),
            new("核心天赋", new[] { rules.CoreTalentRule }),
            new("传奇神格石板", new[] { rules.LegendaryCapNote }),
            new("冥王神格石板", new[] { rules.NetherConcept }),
            new("烙印神格石板", rules.ImprintRules),
        };
    }

    // ==================== 非传奇 ====================

    public IReadOnlyList<DivinityNonLegendaryTypeOptionViewModel> NonLegendaryTypes => _nonLegendaryTypes;

    public DivinityNonLegendaryTypeOptionViewModel SelectedType
    {
        get => _selectedType;
        set
        {
            if (value is not null && SetProperty(ref _selectedType, value))
            {
                RefreshSelectedType();
                ApplyNonLegendaryTalentFilter();
            }
        }
    }

    public IReadOnlyList<DivinityShapeItemViewModel> SelectedShapes
    {
        get => _selectedShapes;
        private set
        {
            if (SetProperty(ref _selectedShapes, value))
            {
                OnPropertyChanged(nameof(HasSelectedShapes));
            }
        }
    }

    public bool HasSelectedShapes => SelectedShapes.Count > 0;

    public string SelectedTypeSubtitle
    {
        get
        {
            if (_selectedType.Definition is not null)
            {
                return $"{_selectedType.Definition.GodName} · {_selectedType.Definition.Attribute} · {_selectedType.CountText}";
            }

            return $"{_selectedType.Subtitle} · {_selectedType.CountText}";
        }
    }

    public IReadOnlyList<DivinityTabOptionViewModel> TalentKindFilters => _talentKindFilters;

    public string NonLegendaryTalentSearch
    {
        get => _nonLegendaryTalentSearch;
        set
        {
            if (SetProperty(ref _nonLegendaryTalentSearch, value ?? string.Empty))
            {
                ApplyNonLegendaryTalentFilter();
            }
        }
    }

    public IReadOnlyList<DivinitySlateTalentDefinition> NonLegendaryTalentResults
    {
        get => _nonLegendaryTalentResults;
        private set
        {
            if (SetProperty(ref _nonLegendaryTalentResults, value))
            {
                OnPropertyChanged(nameof(NonLegendaryTalentCountText));
                OnPropertyChanged(nameof(HasNoNonLegendaryTalentMatch));
            }
        }
    }

    public string NonLegendaryTalentCountText => $"显示 {NonLegendaryTalentResults.Count} / {_nonLegendaryTalentSource.Count} 条";

    public bool HasNoNonLegendaryTalentMatch => NonLegendaryTalentResults.Count == 0;

    public string NonLegendaryTypeRuleNote
    {
        get
        {
            if (_selectedType.Definition is null)
            {
                return "编年史「非传奇神格石板」列表中另列的 27 条新神中型天赋，不归入六类标准石板；在此仅作查阅。";
            }

            DivinitySlateTypeDefinition type = _selectedType.Definition;
            return $"当前类别：{type.Name}（{type.GodName}，{type.Attribute}）。六类之一，对应英雄天赋页中的小型 / 中型 / 传奇中型天赋；最高 5 条天赋词缀，理论上最多可拥有 5 条传奇中型天赋。";
        }
    }

    private void RefreshSelectedType()
    {
        if (_selectedType.Definition is null)
        {
            SelectedShapes = Array.Empty<DivinityShapeItemViewModel>();
            _nonLegendaryTalentSource = _database.ExtraTalents;
        }
        else
        {
            SelectedShapes = _selectedType.Definition.Shapes
                .Select(shape =>
                {
                    DivinitySlateShape? definition = _database.FindShape(shape.ShapeId);
                    return new DivinityShapeItemViewModel(shape.ShapeId, definition?.Name ?? shape.ShapeId, shape.ItemId, shape.Icon);
                })
                .ToList();
            _nonLegendaryTalentSource = _database.TalentsForCategory(_selectedType.Id);
        }

        OnPropertyChanged(nameof(SelectedTypeSubtitle));
        OnPropertyChanged(nameof(NonLegendaryTypeRuleNote));
        OnPropertyChanged(nameof(NonLegendaryTalentCountText));
    }

    private void SelectTalentKind(DivinityTabOptionViewModel option)
    {
        if (ReferenceEquals(_selectedTalentKindFilter, option))
        {
            return;
        }

        _selectedTalentKindFilter.IsSelected = false;
        _selectedTalentKindFilter = option;
        _selectedTalentKindFilter.IsSelected = true;
        ApplyNonLegendaryTalentFilter();
    }

    private void ApplyNonLegendaryTalentFilter()
    {
        IReadOnlyList<DivinitySlateTalentDefinition> source = _nonLegendaryTalentSource;
        IEnumerable<DivinitySlateTalentDefinition> filtered = source;
        switch (_selectedTalentKindFilter.Key)
        {
            case "small":
                filtered = filtered.Where(t => t.Kind == DivinitySlateTalentKind.Small);
                break;
            case "medium":
                filtered = filtered.Where(t => t.Kind == DivinitySlateTalentKind.Medium);
                break;
            case "legendary":
                filtered = filtered.Where(t => t.Kind == DivinitySlateTalentKind.LegendaryMedium);
                break;
        }

        string query = _nonLegendaryTalentSearch.Trim();
        if (query.Length > 0)
        {
            filtered = filtered.Where(t => Matches(t, query));
        }

        NonLegendaryTalentResults = filtered.ToList();
        OnPropertyChanged(nameof(NonLegendaryTalentCountText));
    }

    private static bool Matches(DivinitySlateTalentDefinition talent, string query)
    {
        string haystack = string.Join('\n',
            talent.Text,
            talent.KindName,
            talent.KindShortName,
            talent.BoardName,
            talent.GodName,
            talent.CategoryName,
            talent.CapText,
            talent.Name);
        return haystack.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    // ==================== 传奇 ====================

    public IReadOnlyList<DivinityLegendarySlateDefinition> LegendarySlates => _database.LegendarySlates;

    public string LegendarySummaryText => $"{_database.LegendarySlateCount} 种传奇神格石板 · 各自独立效果与形状 · 生效上限见各石板";

    public string LegendaryCoreTalentRule => _database.Rules.CoreTalentRule;

    // ==================== 核心天赋 ====================

    public string CoreTalentSearch
    {
        get => _coreTalentSearch;
        set
        {
            if (SetProperty(ref _coreTalentSearch, value ?? string.Empty))
            {
                ApplyCoreTalentFilter();
            }
        }
    }

    public IReadOnlyList<DivinitySlateTalentDefinition> CoreTalentResults
    {
        get => _coreTalentResults;
        private set
        {
            if (SetProperty(ref _coreTalentResults, value))
            {
                OnPropertyChanged(nameof(CoreTalentCountText));
                OnPropertyChanged(nameof(HasNoCoreTalentMatch));
            }
        }
    }

    public string CoreTalentCountText => $"显示 {CoreTalentResults.Count} / {_database.CoreTalentCount} 条";

    public bool HasNoCoreTalentMatch => CoreTalentResults.Count == 0;

    public string CoreTalentSummaryText =>
        $"{_database.CoreTalentCount} 条核心天赋 · {_database.CoreTalents.Count(t => t.Cap == 1)} 条带神格生效上限 · 只能出现在「神之谱系」";

    private void ApplyCoreTalentFilter()
    {
        string query = _coreTalentSearch.Trim();
        IEnumerable<DivinitySlateTalentDefinition> filtered = _database.CoreTalents;
        if (query.Length > 0)
        {
            filtered = filtered.Where(t => Matches(t, query) || t.GroupName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        CoreTalentResults = filtered.ToList();
    }

    // ==================== 冥王 ====================

    public IReadOnlyList<DivinityNetherKingTypeSummary> NetherTypes => _database.NetherKingTypes;

    public string NetherSummaryText =>
        $"{_database.NetherKingTypeCount} 种冥王神格石板 · {_database.NetherKingAffixCount} 条冥王天赋点 · 每名角色最多安装 {_database.NetherKingMaxEquipped} 枚、{_database.NetherKingSlotCount} 个孔位";

    public string NetherRuleText => _database.Rules.NetherConcept;
}
