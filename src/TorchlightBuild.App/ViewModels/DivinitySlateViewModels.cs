using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using TorchlightBuild.App.Services;
using TorchlightBuild.Core.Divinities;

namespace TorchlightBuild.App.ViewModels;

/// <summary>下拉框中的一项（大类 / 细分 / 形状）。</summary>
public sealed class DivinitySelectOptionViewModel
{
    public DivinitySelectOptionViewModel(string key, string displayText, object? value = null)
    {
        Key = key;
        DisplayText = displayText;
        Value = value;
    }

    public string Key { get; }

    public string DisplayText { get; }

    public object? Value { get; }

    public override string ToString() => DisplayText;
}

/// <summary>神格词缀候选项 / 已选项的统一包装（普通神格天赋、核心天赋或冥王天赋点）。</summary>
public sealed class DivinityAffixChoiceViewModel
{
    public DivinityAffixChoiceViewModel(DivinitySlateTalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(talent);
        Id = talent.Id;
        Text = talent.Text;
        Cap = talent.Cap;
        Talent = talent;
        IsCore = talent.IsCore;
        CoreLevel = talent.CoreLevel;
        KindLabel = talent.IsCore
            ? talent.CoreLevel switch
            {
                1 => "核心·一级",
                2 => "核心·二级",
                _ => "核心",
            }
            : talent.KindShortName;
        SourceLabel = !string.IsNullOrWhiteSpace(talent.BoardName)
            ? talent.BoardName
            : !string.IsNullOrWhiteSpace(talent.GroupName)
                ? talent.GroupName
                : talent.CategoryName;
    }

    public DivinityAffixChoiceViewModel(NetherKingDivinityAffixDefinition affix)
    {
        ArgumentNullException.ThrowIfNull(affix);
        Id = affix.Id;
        Text = affix.Text;
        Cap = affix.Cap;
        NetherAffix = affix;
        KindLabel = affix.KindShortName;
        SourceLabel = "冥王天赋点";
    }

    public string Id { get; }

    public string Text { get; }

    public int? Cap { get; }

    public bool HasCap => Cap is not null;

    public string CapText => Cap is null ? string.Empty : $"神格生效上限：{Cap}";

    public string KindLabel { get; }

    public string SourceLabel { get; }

    public bool IsCore { get; }

    public int? CoreLevel { get; }

    public bool IsNetherKingAffix => NetherAffix is not null;

    public DivinitySlateTalentDefinition? Talent { get; }

    public NetherKingDivinityAffixDefinition? NetherAffix { get; }

    public override string ToString() => Text;
}

/// <summary>词条编辑弹窗中的一个槽位。</summary>
public sealed class DivinitySlateAffixSlotViewModel : ObservableObject
{
    private DivinityAffixChoiceViewModel? _choice;

    public DivinitySlateAffixSlotViewModel(int index, string label, string hint)
    {
        Index = index;
        Label = label;
        Hint = hint;
    }

    public int Index { get; }

    public string Label { get; }

    public string Hint { get; }

    public DivinityAffixChoiceViewModel? Choice
    {
        get => _choice;
        private set
        {
            if (SetProperty(ref _choice, value))
            {
                OnPropertyChanged(nameof(SelectedText));
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public bool HasSelection => Choice is not null;

    public string SelectedText => Choice is null ? "未选择" : Choice.Text.Replace('\n', ' ');

    public void SetChoice(DivinityAffixChoiceViewModel? choice) => Choice = choice;
}

/// <summary>审判位置调整弹窗中的一个候选（“缺哪一格”）。</summary>
public sealed class DivinityJudgmentPositionOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public DivinityJudgmentPositionOptionViewModel(int index, string label, Action<int> onSelect)
    {
        Index = index;
        Label = label;
        SelectCommand = new RelayCommand(() => onSelect(Index));
    }

    public int Index { get; }

    public string Label { get; }

    public RelayCommand SelectCommand { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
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
    public static readonly Brush JudgmentMarkerBorder = Hex("#8B6FD6");

    static DivinitySlatePalette()
    {
        Add("hunting", "#1F3D36", "#4E8C78", "#B7F1DB");
        Add("deception", "#332A4D", "#7C69B8", "#DCCBFF");
        Add("knowledge", "#1D3554", "#4A7EB5", "#BED9FF");
        Add("war", "#4A2624", "#B56760", "#FFD0C9");
        Add("machines", "#3E341B", "#AD8A45", "#FFE0A6");
        Add("might", "#4A3018", "#B47435", "#FFD3A8");
        Add("legendary", "#4B3E1C", "#D8B45B", "#FFF1C4");
        Add("judgment", "#2B2A5A", "#8174D6", "#D8D5FF");
        Add("contamination", "#2B2A5A", "#8174D6", "#D8D5FF");
        Add("banishment", "#2B2A5A", "#8174D6", "#D8D5FF");
        Add("nether", "#2B2A5A", "#8174D6", "#D8D5FF");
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
        DivinitySlateKind.NetherKing => categoryId,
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
