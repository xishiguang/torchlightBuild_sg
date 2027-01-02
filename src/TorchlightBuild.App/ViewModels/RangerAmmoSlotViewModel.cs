using System.Windows.Input;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Skills;

namespace TorchlightBuild.App.ViewModels;

/// <summary>计算页「英雄特性配置」中枪1 特殊弹药辅助槽的一行展示。</summary>
public sealed class RangerAmmoSlotViewModel : ObservableObject
{
    private readonly BuildState _state;
    private readonly Action<int> _onOpen;

    public RangerAmmoSlotViewModel(BuildState state, int slotIndex, Action<int> onOpen)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _onOpen = onOpen ?? throw new ArgumentNullException(nameof(onOpen));
        SlotIndex = slotIndex;
        Title = RangerSpecialAmmoSupportRules.SlotTitle(slotIndex);
        Hint = RangerSpecialAmmoSupportRules.SlotSectionHint(slotIndex);
        SelectCommand = new RelayCommand(() => _onOpen(SlotIndex));
        ClearCommand = new RelayCommand(() =>
        {
            if (_state.Skills.GetRangerAmmoSupport(SlotIndex) is not null)
            {
                _state.Skills.SetRangerAmmoSupport(SlotIndex, null);
                _state.NotifySkillsChanged();
                Refresh();
            }
        });
    }

    public int SlotIndex { get; }
    public string Title { get; }
    public string Hint { get; }
    public bool AllowsSpecial => RangerSpecialAmmoSupportRules.KindOf(SlotIndex) == RangerSpecialAmmoSlotKind.SpecialAllowed;
    public ICommand SelectCommand { get; }
    public ICommand ClearCommand { get; }

    public bool HasSupport => _state.Skills.GetRangerAmmoSupport(SlotIndex) is not null;

    public string SupportName
        => _state.Skills.GetRangerAmmoSupport(SlotIndex) is { Length: > 0 } id
            && SkillDatabase.Default.Find(id) is { } skill
            ? skill.Name
            : "未选择";

    public string BadgeText
    {
        get
        {
            if (_state.Skills.GetRangerAmmoSupport(SlotIndex) is not { Length: > 0 } id
                || SkillDatabase.Default.Find(id) is not { } skill)
            {
                return string.Empty;
            }

            string level = $"Lv.{_state.Skills.GetRangerAmmoSupportLevel(SlotIndex)}";
            if (!skill.IsSpecialSupport)
            {
                return level;
            }

            int tier = _state.Skills.GetRangerAmmoSupportTier(SlotIndex);
            return $"{level} · T{tier}";
        }
    }

    public string ToolTipText
        => $"{Title}\n{Hint}\n当前：{SupportName} {BadgeText}；点击「选择」打开辅助技能列表";

    public void Refresh()
    {
        OnPropertyChanged(nameof(HasSupport));
        OnPropertyChanged(nameof(SupportName));
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(ToolTipText));
    }
}
