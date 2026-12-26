using TorchlightBuild.Core.Items;

namespace TorchlightBuild.App.ViewModels;

/// <summary>「词缀库」页列表中的一行：包装 <see cref="AffixCatalogEntry"/>，并维护展开状态（展开后显示每个档位的数值）。</summary>
public sealed class AffixLibraryRowViewModel : ObservableObject
{
    private bool _isExpanded;

    public AffixLibraryRowViewModel(AffixCatalogEntry entry)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        ToggleCommand = new RelayCommand(() => IsExpanded = !IsExpanded);
    }

    /// <summary>该行对应的词缀条目。</summary>
    public AffixCatalogEntry Entry { get; }

    /// <summary>点击整行切换展开 / 收起。</summary>
    public RelayCommand ToggleCommand { get; }

    /// <summary>是否已展开档位数值。</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    /// <summary>各档位数值（由好到差）。</summary>
    public IReadOnlyList<AffixCatalogTier> Tiers => Entry.Tiers;

    /// <summary>展开面板标题：追忆 / 通用词条为「档位数值（由好到差）」，天赋词缀为「效果词条」。</summary>
    public string PanelTitle => Entry.TierPanelTitle;
}
