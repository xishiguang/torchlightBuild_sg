using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>神格页顶部分类 / 图鉴分区的切换按钮（IsSelected + SelectCommand）。</summary>
public sealed class DivinityTabOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public DivinityTabOptionViewModel(string key, string label, Action<DivinityTabOptionViewModel> onSelect)
    {
        Key = key;
        Label = label;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    public string Key { get; }

    public string Label { get; }

    public RelayCommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>神格石板摆放右侧列表的筛选（全部 / 非传奇神格石板 / 传奇神格石板）。</summary>
public sealed class DivinitySlateFilterOptionViewModel
{
    public DivinitySlateFilterOptionViewModel(string label, DivinitySlateKind? kind)
    {
        Label = label;
        Kind = kind;
    }

    public string Label { get; }

    public DivinitySlateKind? Kind { get; }

    public string DisplayText => Label;
}

/// <summary>可放置到棋盘的神格石板（非传奇类型 × 形状，或传奇神格石板）。</summary>
public sealed class DivinitySlateOptionViewModel
{
    public DivinitySlateOptionViewModel(
        DivinitySlateKind kind,
        string slateId,
        string title,
        string subtitle,
        string icon,
        DivinitySlateShape shape,
        string categoryId,
        string categoryName,
        string glyph,
        IReadOnlyList<string> effectLines,
        int? effectCap,
        string capText,
        string? poolSummary)
    {
        Kind = kind;
        SlateId = slateId;
        Title = title;
        Subtitle = subtitle;
        Icon = icon;
        IconSource = AssetImages.DivinitySlateIcon(icon);
        Shape = shape;
        CategoryId = categoryId;
        CategoryName = categoryName;
        Glyph = glyph;
        AccentBrush = DivinitySlatePalette.BorderBrush(kind, categoryId);
        EffectLines = effectLines;
        EffectCap = effectCap;
        CapText = capText;
        PoolSummary = poolSummary ?? string.Empty;
    }

    public DivinitySlateKind Kind { get; }

    public string SlateId { get; }

    public string Title { get; }

    public string Subtitle { get; }

    public string Icon { get; }

    public ImageSource? IconSource { get; }

    public DivinitySlateShape Shape { get; }

    public string CategoryId { get; }

    public string CategoryName { get; }

    public string Glyph { get; }

    public Brush AccentBrush { get; }

    public IReadOnlyList<string> EffectLines { get; }

    public int? EffectCap { get; }

    public string CapText { get; }

    public string PoolSummary { get; }

    public bool IsLegendary => Kind == DivinitySlateKind.Legendary;

    public bool IsNonLegendary => Kind == DivinitySlateKind.NonLegendary;
}

/// <summary>棋盘的 36 个 6×6 网格位置（其中 24 个是黑色可放置格，其余 12 个隐藏）。</summary>
public sealed class DivinityBoardCellViewModel
{
    public DivinityBoardCellViewModel(
        int row,
        int column,
        bool isBoardCell,
        Brush background,
        Brush borderBrush,
        Brush glyphBrush,
        string glyph,
        string toolTipText,
        Action<int, int> onClick)
    {
        Row = row;
        Column = column;
        IsBoardCell = isBoardCell;
        Background = background;
        BorderBrush = borderBrush;
        GlyphBrush = glyphBrush;
        DisplayGlyph = glyph;
        ToolTipText = toolTipText;
        Visibility = isBoardCell ? Visibility.Visible : Visibility.Collapsed;
        Command = new RelayCommand(_ =>
        {
            if (isBoardCell)
            {
                onClick(row, column);
            }
        });
    }

    public int Row { get; }

    public int Column { get; }

    public bool IsBoardCell { get; }

    public Visibility Visibility { get; }

    public Brush Background { get; }

    public Brush BorderBrush { get; }

    public Brush GlyphBrush { get; }

    public string DisplayGlyph { get; }

    public string ToolTipText { get; }

    public RelayCommand Command { get; }
}

/// <summary>神格石板 / 棋盘格配色（按六神、传奇、冥王与空位区分）。</summary>
public static class DivinitySlatePalette
{
    private static readonly Dictionary<string, Brush> BorderBrushes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Brush> BackgroundBrushes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Brush> GlyphBrushes = new(StringComparer.Ordinal);

    public static readonly Brush EmptyBackground = Hex("#0E141D");
    public static readonly Brush EmptyBorder = Hex("#263245");
    public static readonly Brush EmptyGlyph = Hex("#8C96AB");
    public static readonly Brush SelectedBorder = Hex("#FFE0A0");
    public static readonly Brush SelectedBackground = Hex("#223044");

    static DivinitySlatePalette()
    {
        Add("hunting", "#1F3D36", "#4E8C78", "#B7F1DB");
        Add("deception", "#332A4D", "#7C69B8", "#DCCBFF");
        Add("knowledge", "#1D3554", "#4A7EB5", "#BED9FF");
        Add("war", "#4A2624", "#B56760", "#FFD0C9");
        Add("machines", "#3E341B", "#AD8A45", "#FFE0A6");
        Add("might", "#4A3018", "#B47435", "#FFD3A8");
        Add("legendary", "#4B3E1C", "#D8B45B", "#FFF1C4");
        Add("nether", "#2B2A5A", "#7A76D1", "#D8D5FF");
    }

    public static Brush BackgroundBrush(DivinitySlateKind kind, string categoryId)
    {
        string key = Key(kind, categoryId);
        return BackgroundBrushes.TryGetValue(key, out Brush? brush) ? brush : EmptyBackground;
    }

    public static Brush BorderBrush(DivinitySlateKind kind, string categoryId)
    {
        string key = Key(kind, categoryId);
        return BorderBrushes.TryGetValue(key, out Brush? brush) ? brush : EmptyBorder;
    }

    public static Brush GlyphBrush(DivinitySlateKind kind, string categoryId)
    {
        string key = Key(kind, categoryId);
        return GlyphBrushes.TryGetValue(key, out Brush? brush) ? brush : EmptyGlyph;
    }

    private static string Key(DivinitySlateKind kind, string categoryId) => kind switch
    {
        DivinitySlateKind.NonLegendary => categoryId,
        DivinitySlateKind.Legendary => "legendary",
        DivinitySlateKind.NetherKing => "nether",
        _ => "unknown",
    };

    private static void Add(string key, string background, string border, string glyph)
    {
        BackgroundBrushes[key] = Hex(background);
        BorderBrushes[key] = Hex(border);
        GlyphBrushes[key] = Hex(glyph);
    }

    private static Brush Hex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

/// <summary>类型列表中的一项：六类非传奇之一，或额外的「新神」天赋分组。</summary>
public sealed class DivinityNonLegendaryTypeOptionViewModel
{
    public DivinityNonLegendaryTypeOptionViewModel(DivinitySlateTypeDefinition definition, string countText)
    {
        Id = definition.Id;
        Name = definition.Name;
        Subtitle = $"{definition.GodName} · {definition.Attribute}";
        CountText = countText;
        Definition = definition;
        IsExtra = false;
    }

    public DivinityNonLegendaryTypeOptionViewModel(int extraCount)
    {
        Id = "new-god";
        Name = "新神（额外）";
        Subtitle = "编年史中另列的 27 条新神中型天赋";
        CountText = $"额外 {extraCount} 条";
        IsExtra = true;
    }

    public string Id { get; }

    public string Name { get; }

    public string Subtitle { get; }

    public string CountText { get; }

    public DivinitySlateTypeDefinition? Definition { get; }

    public bool IsExtra { get; }

    public override string ToString() => Name;
}
