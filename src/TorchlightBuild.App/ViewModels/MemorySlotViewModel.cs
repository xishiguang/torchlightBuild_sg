using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.Core.Memories;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「角色」页右上「追忆选择」里的一个槽位（编号 0 ~ 3）。
/// 槽位 0 暂不可选（<see cref="IsSelectable"/> = false）；槽位 1 / 2 / 3 分别对应
/// 本源的追忆 / 守己的追忆 / 奋进的追忆，带图标并显示稀有度与强化等级。
/// </summary>
public sealed class MemorySlotViewModel : ObservableObject
{
    private bool _isSelected;
    private string _stateText;

    public MemorySlotViewModel(int index, MemoryDefinition? definition, ImageSource? icon, Action<MemorySlotViewModel> onSelect)
    {
        Index = index;
        Definition = definition;
        Icon = icon;
        _stateText = IsSelectable ? "未装配" : "暂不可选";
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    /// <summary>槽位编号：0 / 1 / 2 / 3。</summary>
    public int Index { get; }

    /// <summary>槽位 0 不可选；1 / 2 / 3 有对应的追忆定义。</summary>
    public bool IsSelectable => Index != 0 && Definition is not null;

    /// <summary>槽位 0（或缺失数据）为锁定态，界面置灰且不可点选。</summary>
    public bool IsLocked => !IsSelectable;

    /// <summary>该槽位的追忆定义（槽位 0 为 null）。</summary>
    public MemoryDefinition? Definition { get; }

    /// <summary>追忆图标（Assets/Memories 下的 PNG；槽位 0 为 null）。</summary>
    public ImageSource? Icon { get; }

    public bool HasIcon => Icon is not null;

    public string IndexText => Index.ToString();

    /// <summary>槽位标题：槽位 0 显示「追忆 0」，其余显示追忆全名（本源的追忆等）。</summary>
    public string Title => Definition?.Name ?? "追忆 0";

    /// <summary>槽位状态文案：稀有度 · 等级 / 上限（+ 特性等级加成）；槽位 0 为「暂不可选」。</summary>
    public string StateText
    {
        get => _stateText;
        private set => SetProperty(ref _stateText, value);
    }

    /// <summary>是否为当前查看的槽位（界面上高亮）。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public ICommand SelectCommand { get; }

    /// <summary>按当前追忆状态刷新状态文案（稀有度、等级、特性等级加成）。</summary>
    public void Refresh(MemoryState? memory)
    {
        if (memory is null)
        {
            StateText = "暂不可选";
            return;
        }

        string main = $"{memory.Rarity.DisplayName()} · {memory.Level}/{memory.MaxLevel} 级";
        StateText = memory.TraitLevelBonusFromLevel > 0
            ? $"{main}\n特性 +{memory.TraitLevelBonusFromLevel}"
            : main;
    }
}
