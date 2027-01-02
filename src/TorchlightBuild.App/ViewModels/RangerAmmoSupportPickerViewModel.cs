using System.Windows.Input;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 枪1 特殊弹药辅助槽的选择弹窗（与技能页选择弹窗同款交互，候选库限定为「可辅助某一个投射物技能的辅助」）。
/// </summary>
public sealed class RangerAmmoSupportPickerViewModel : ObservableObject
{
    private readonly BuildState _state;
    private readonly Action _onChanged;
    private int _slot = -1;
    private bool _isOpen;
    private string _query = string.Empty;
    private IReadOnlyList<SkillPickerItemViewModel> _items = Array.Empty<SkillPickerItemViewModel>();
    private IReadOnlyList<SkillPickerItemViewModel> _filteredItems = Array.Empty<SkillPickerItemViewModel>();
    private IReadOnlyList<SkillPickerTagViewModel> _tags = Array.Empty<SkillPickerTagViewModel>();
    private SpecialSupportDialogViewModel? _specialSupportDialog;
    private Skill? _pendingSpecialSupport;
    private bool _specialSupportIsEdit;

    public RangerAmmoSupportPickerViewModel(BuildState state, Action onChanged)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _onChanged = onChanged ?? throw new ArgumentNullException(nameof(onChanged));
        CloseCommand = new RelayCommand(Close);
        ClearSelectionCommand = new RelayCommand(ClearSelection);
        ClearTagsCommand = new RelayCommand(ClearTags);
    }

    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    public string Title => _slot >= 0
        ? $"选择辅助技能 · {RangerSpecialAmmoSupportRules.SlotTitle(_slot)}"
        : "选择辅助技能";

    public string HintText => _slot >= 0
        ? RangerSpecialAmmoSupportRules.SlotSectionHint(_slot)
        : string.Empty;

    public bool HasPickerSelection => _slot >= 0 && _state.Skills.GetRangerAmmoSupport(_slot) is not null;
    public bool HasHintText => HintText.Length > 0;

    public string Query
    {
        get => _query;
        set
        {
            if (SetProperty(ref _query, value ?? string.Empty))
            {
                RefreshFilter();
            }
        }
    }

    public IReadOnlyList<SkillPickerTagViewModel> Tags
    {
        get => _tags;
        private set => SetProperty(ref _tags, value);
    }

    public IReadOnlyList<SkillPickerItemViewModel> FilteredItems
    {
        get => _filteredItems;
        private set
        {
            if (SetProperty(ref _filteredItems, value))
            {
                OnPropertyChanged(nameof(HasNoPickerMatch));
                OnPropertyChanged(nameof(SummaryText));
            }
        }
    }

    public bool HasNoPickerMatch => FilteredItems.Count == 0;
    public bool HasSelectedPickerTags => Tags.Any(tag => tag.IsSelected);
    public bool HasActivePickerFilter => !string.IsNullOrWhiteSpace(_query) || HasSelectedPickerTags;

    public string SummaryText => HasActivePickerFilter
        ? $"匹配 {FilteredItems.Count} / {_items.Count} 个辅助"
        : $"共 {_items.Count} 个可选辅助";

    public ICommand CloseCommand { get; }
    public ICommand ClearSelectionCommand { get; }
    public ICommand ClearTagsCommand { get; }

    public SpecialSupportDialogViewModel? SpecialSupportDialog
    {
        get => _specialSupportDialog;
        private set
        {
            if (SetProperty(ref _specialSupportDialog, value))
            {
                OnPropertyChanged(nameof(IsSpecialSupportDialogOpen));
            }
        }
    }

    public bool IsSpecialSupportDialogOpen => SpecialSupportDialog is not null;

    /// <summary>打开指定特殊弹药槽的选择弹窗。</summary>
    public void Open(int slot)
    {
        if (slot < 0 || slot >= RangerSpecialAmmoSupportRules.TotalSlotCount)
        {
            return;
        }

        _slot = slot;
        string? currentId = _state.Skills.GetRangerAmmoSupport(slot);
        IReadOnlyList<Skill> candidates = RangerSpecialAmmoSupportRules.CandidatesFor(slot);
        _items = candidates
            .Select(skill =>
            {
                bool duplicate = _state.Skills.IsRangerAmmoSupportUsed(slot, skill.Id);
                return new SkillPickerItemViewModel(
                    skill,
                    skill.Id == currentId,
                    OnPickerItemSelected,
                    duplicate,
                    "其他槽已用",
                    $"辅助技能「{skill.Name}」已在其他特殊弹药槽中使用，不能重复装配");
            })
            .ToList();
        Tags = SkillSearch.NativeTagCounts(candidates)
            .Select(tagCount => new SkillPickerTagViewModel(tagCount, _ => RefreshFilter()))
            .ToList();
        _query = string.Empty;
        OnPropertyChanged(nameof(Query));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(HasHintText));
        OnPropertyChanged(nameof(HasPickerSelection));
        OnPropertyChanged(nameof(HasSelectedPickerTags));
        RefreshFilter();
        IsOpen = true;
    }

    private void RefreshFilter()
    {
        string[] terms = SkillSearch.SplitTerms(_query);
        string[] selectedTags = Tags.Where(tag => tag.IsSelected).Select(tag => tag.Tag).ToArray();
        FilteredItems = terms.Length == 0 && selectedTags.Length == 0
            ? _items
            : _items.Where(item => SkillSearch.Matches(item.Skill, terms, selectedTags)).ToList();
        OnPropertyChanged(nameof(HasSelectedPickerTags));
        OnPropertyChanged(nameof(SummaryText));
    }

    private void ClearTags()
    {
        foreach (SkillPickerTagViewModel tag in Tags)
        {
            tag.IsSelected = false;
        }

        RefreshFilter();
    }

    private void OnPickerItemSelected(SkillPickerItemViewModel item)
    {
        if (_slot < 0 || item.IsUnavailable)
        {
            return;
        }

        Skill skill = item.Skill;
        if (skill.IsSpecialSupport)
        {
            bool isEdit = string.Equals(_state.Skills.GetRangerAmmoSupport(_slot), skill.Id, StringComparison.Ordinal);
            IsOpen = false;
            _pendingSpecialSupport = skill;
            _specialSupportIsEdit = isEdit;
            SpecialSupportDialog = new SpecialSupportDialogViewModel(
                skill,
                isEdit ? _state.Skills.GetRangerAmmoSupportLevel(_slot) : SkillLoadout.DefaultLevelFor(skill),
                isEdit ? _state.Skills.GetRangerAmmoSupportTier(_slot) : skill.DefaultTier,
                isEdit ? _state.Skills.GetRangerAmmoSupportRolls(_slot) : null,
                isEdit ? "保存修改" : "装配",
                ConfirmSpecialSupportDialog,
                CloseSpecialSupportDialog);
            return;
        }

        _state.Skills.SetRangerAmmoSupport(_slot, skill.Id);
        IsOpen = false;
        _onChanged();
    }

    private void ConfirmSpecialSupportDialog(SpecialSupportConfig config)
    {
        Skill? skill = _pendingSpecialSupport;
        if (_slot >= 0 && skill is not null)
        {
            if (!_specialSupportIsEdit)
            {
                _state.Skills.SetRangerAmmoSupport(_slot, skill.Id);
            }

            _state.Skills.SetRangerAmmoSupportLevel(_slot, config.Level);
            _state.Skills.SetRangerAmmoSupportTier(_slot, config.Tier);
            _state.Skills.SetRangerAmmoSupportRolls(_slot, config.RollRatios);
            _onChanged();
        }

        CloseSpecialSupportDialog();
    }

    private void CloseSpecialSupportDialog()
    {
        _pendingSpecialSupport = null;
        _specialSupportIsEdit = false;
        SpecialSupportDialog = null;
    }

    private void ClearSelection()
    {
        if (_slot >= 0)
        {
            _state.Skills.SetRangerAmmoSupport(_slot, null);
            IsOpen = false;
            _onChanged();
        }
    }

    private void Close()
    {
        IsOpen = false;
        CloseSpecialSupportDialog();
    }
}
