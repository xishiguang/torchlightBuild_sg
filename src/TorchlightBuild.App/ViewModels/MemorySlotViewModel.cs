using System.Windows.Input;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「角色」页右上「追忆选择」里的一个槽位（编号 0 ~ 3）。
/// <para>
/// 追忆数据尚未接入，槽位目前只提供选中态与占位说明；接入后由
/// <see cref="TorchlightBuild.Core.Affix.RolledAffix"/> 列表构成的追忆挂入对应槽位，
/// 再经词条聚合进入生存 / 伤害计算。
/// </para>
/// </summary>
public sealed class MemorySlotViewModel : ObservableObject
{
    private bool _isSelected;

    public MemorySlotViewModel(int index, Action<MemorySlotViewModel> onSelect)
    {
        Index = index;
        SelectCommand = new RelayCommand(() => onSelect(this));
    }

    /// <summary>槽位编号：0 / 1 / 2 / 3。</summary>
    public int Index { get; }

    public string IndexText => Index.ToString();

    public string Title => $"追忆 {Index}";

    /// <summary>槽位当前状态文案（暂无追忆数据，统一为占位）。</summary>
    public string StateText => "空槽位 · 待接入";

    /// <summary>是否为当前查看的槽位（界面上高亮）。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public ICommand SelectCommand { get; }
}
