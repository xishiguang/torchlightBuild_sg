namespace TorchlightBuild.App.ViewModels;

/// <summary>占位面板中「规划模块」的一条：名称 + 一句话说明。</summary>
public sealed record PlannedModule(string Name, string Description);

/// <summary>
/// 占位页签的共享 ViewModel：装备 / 天赋 / 神格 / 宠物 / 追随者 目前均复用 <c>PlaceholderView</c>，
/// 各自只需提供标题、标语、角标字符、规划模块列表与底部说明。
/// </summary>
public abstract class PlaceholderTabViewModel
{
    protected PlaceholderTabViewModel(
        string title,
        string tagline,
        string glyph,
        string footerNote,
        params PlannedModule[] plannedModules)
    {
        Title = title;
        Tagline = tagline;
        Glyph = glyph;
        FooterNote = footerNote;
        PlannedModules = plannedModules;
    }

    public string Title { get; }

    public string Tagline { get; }

    /// <summary>标题左侧圆角方块内的单个汉字角标。</summary>
    public string Glyph { get; }

    public string FooterNote { get; }

    public IReadOnlyList<PlannedModule> PlannedModules { get; }
}
