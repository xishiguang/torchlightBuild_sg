using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>技能选择弹窗搜索栏下方的可点击标签胶囊。</summary>
public sealed class SkillPickerTagViewModel : ObservableObject
{
    private bool _isSelected;

    public SkillPickerTagViewModel(SkillTagCount tagCount, Action<SkillPickerTagViewModel> onSelectionChanged)
    {
        ArgumentNullException.ThrowIfNull(tagCount);
        ArgumentNullException.ThrowIfNull(onSelectionChanged);
        Tag = tagCount.Tag;
        Count = tagCount.Count;
        _onSelectionChanged = onSelectionChanged;
    }

    private readonly Action<SkillPickerTagViewModel> _onSelectionChanged;

    public string Tag { get; }

    public int Count { get; }

    public string ToolTipText => $"按标签「{Tag}」筛选（{Count} 个技能）；可多选，再次点击取消";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                _onSelectionChanged(this);
            }
        }
    }
}
