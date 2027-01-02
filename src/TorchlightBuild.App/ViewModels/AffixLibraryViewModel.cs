using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「词缀库」页：展示词缀库中登记的全部词缀（追忆词缀 + 天赋词缀 + 装备词缀 + 高塔序列词缀 + 传奇装备词缀 + 追忆复苏词缀），并支持关键词搜索；不收录无来源的通用占位词条。
/// 词缀库页只读展示，不参与任何数值计算；追忆复苏词条装配后参与计算，仅作用于英雄追忆，三个英雄追忆中仅一件可装配且最多只生效一条。
/// </summary>
public sealed class AffixLibraryViewModel : ObservableObject
{
    private readonly IReadOnlyList<AffixCatalogEntry> _all;
    private string _query = string.Empty;
    private IReadOnlyList<AffixCatalogEntry> _entries;
    private IReadOnlyList<AffixLibraryRowViewModel> _rows;
    private string _summaryText = string.Empty;

    public AffixLibraryViewModel()
        : this(AffixCatalogBuilder.Build())
    {
    }

    public AffixLibraryViewModel(IReadOnlyList<AffixCatalogEntry> all)
    {
        ArgumentNullException.ThrowIfNull(all);
        _all = all;
        _entries = all;
        _rows = Array.Empty<AffixLibraryRowViewModel>();
        ApplyFilter();
    }

    /// <summary>搜索关键词：空格分隔多个关键词时需全部命中（不区分大小写）。</summary>
    public string Query
    {
        get => _query;
        set
        {
            if (SetProperty(ref _query, value ?? string.Empty))
            {
                ApplyFilter();
            }
        }
    }

    /// <summary>当前展示的词缀列表（有关键词时为过滤结果，否则为全部）。</summary>
    public IReadOnlyList<AffixCatalogEntry> Entries
    {
        get => _entries;
        private set
        {
            if (SetProperty(ref _entries, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(EmptyHint));
            }
        }
    }

    /// <summary>当前展示的行（每行带展开状态，展开后显示各档位数值）。</summary>
    public IReadOnlyList<AffixLibraryRowViewModel> Rows
    {
        get => _rows;
        private set => SetProperty(ref _rows, value);
    }

    /// <summary>当前结果是否为空（用于「无匹配」提示）。</summary>
    public bool IsEmpty => Entries.Count == 0;

    /// <summary>无匹配时的提示文案。</summary>
    public string EmptyHint => $"没有匹配「{_query.Trim()}」的词缀。";

    /// <summary>右上角统计：全部条数；搜索时追加匹配条数。</summary>
    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    private void ApplyFilter()
    {
        Entries = AffixCatalogBuilder.Filter(_all, _query);
        Rows = Entries.Select(entry => new AffixLibraryRowViewModel(entry)).ToList();

        if (string.IsNullOrWhiteSpace(_query))
        {
            int memoryCount = _all.Count(e => e.Library == AffixCatalogBuilder.MemoryLibraryLabel);
            int talentCount = _all.Count(e => e.Library == AffixCatalogBuilder.TalentLibraryLabel);
            int equipmentCount = _all.Count(e => e.Library == AffixCatalogBuilder.EquipmentLibraryLabel);
            int towerSequenceCount = _all.Count(e => e.Library == AffixCatalogBuilder.TowerSequenceLibraryLabel);
            int legendaryCount = _all.Count(e => e.Library == AffixCatalogBuilder.LegendaryLibraryLabel);
            int revivalCount = _all.Count(e => e.Library == AffixCatalogBuilder.MemoryRevivalLibraryLabel);
            int skillCount = _all.Count(e => e.Library == AffixCatalogBuilder.SkillLibraryLabel);
            int prismCount = _all.Count(e => e.Library == AffixCatalogBuilder.PrismLibraryLabel);
            SummaryText = $"共 {_all.Count} 条词缀（追忆 {memoryCount} · 天赋 {talentCount} · 装备 {equipmentCount} · 高塔序列 {towerSequenceCount} · 传奇装备 {legendaryCount} · 追忆复苏 {revivalCount} · 技能 {skillCount} · 神格棱镜 {prismCount}）";
        }
        else
        {
            SummaryText = $"共 {_all.Count} 条 · 匹配 {Entries.Count} 条";
        }
    }
}
