using System.ComponentModel;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「技能」页：配置主技能的点伤类型（攻击 / 法术 / 持续点伤）、关联属性与基础数值。
/// 攻击的三项基础值来自武器，法术的三项来自技能，持续点伤的基础值为每秒伤害且不参与暴击与速度结算。
/// </summary>
public sealed class SkillViewModel : ObservableObject, IDisposable
{
    private readonly BuildState _state;

    public SkillViewModel(BuildState state)
    {
        _state = state;

        // 技能页槽位（样式占位：主动 5 行 / 被动 4 行，列头与节点状态与游戏技能页一致）
        ActiveColumnHeaders = new[] { "0", "10", "15", "50", "100" };
        PassiveColumnHeaders = new[] { "10", "10", "15", "50", "100" };
        ActiveSkillRows = new[]
        {
            Row(false, SkillNodeState.Unlocked, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame),
            Row(false, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(false, SkillNodeState.Unlocked, SkillNodeState.Highlighted, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(false, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame),
            Row(false, SkillNodeState.Unlocked, SkillNodeState.Unlocked, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame),
        };
        PassiveSkillRows = new[]
        {
            Row(true, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(true, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
            Row(true, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain),
            Row(true, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedFrame, SkillNodeState.LockedPlain, SkillNodeState.LockedPlain),
        };

        _state.PropertyChanged += OnStateChanged;
    }

    /// <summary>共享的构建状态（各输入框直接绑定它）。</summary>
    public BuildState State => _state;

    // ---------- 技能槽位（主动 5 行 / 被动 4 行，列头 0/10/15/50/100 等） ----------

    /// <summary>主动技能每行右侧 5 个节点的等级阈值列头。</summary>
    public IReadOnlyList<string> ActiveColumnHeaders { get; }

    /// <summary>被动技能每行右侧 5 个节点的等级阈值列头。</summary>
    public IReadOnlyList<string> PassiveColumnHeaders { get; }

    /// <summary>主动技能槽位行（5 行）。</summary>
    public IReadOnlyList<SkillSlotRowViewModel> ActiveSkillRows { get; }

    /// <summary>被动技能槽位行（4 行）。</summary>
    public IReadOnlyList<SkillSlotRowViewModel> PassiveSkillRows { get; }

    private static SkillSlotRowViewModel Row(bool isPassive, params SkillNodeState[] nodes) => new(isPassive, nodes);

    // ---------- 点伤类型（三选一） ----------

    public bool IsAttack
    {
        get => _state.DamageKind == DamageKind.Attack;
        set
        {
            if (value)
            {
                SetKind(DamageKind.Attack);
            }
        }
    }

    public bool IsSpell
    {
        get => _state.DamageKind == DamageKind.Spell;
        set
        {
            if (value)
            {
                SetKind(DamageKind.Spell);
            }
        }
    }

    public bool IsDot
    {
        get => _state.DamageKind == DamageKind.DamageOverTime;
        set
        {
            if (value)
            {
                SetKind(DamageKind.DamageOverTime);
            }
        }
    }

    /// <summary>是否为击中类伤害（攻击 / 法术）；持续点伤不暴击、不乘速度。</summary>
    public bool IsHitDamage => _state.DamageKind != DamageKind.DamageOverTime;

    // ---------- 关联属性（多选） ----------

    public bool UsesStrength
    {
        get => _state.SkillAttributes.HasFlag(GameAttribute.Strength);
        set => SetAttribute(GameAttribute.Strength, value);
    }

    public bool UsesDexterity
    {
        get => _state.SkillAttributes.HasFlag(GameAttribute.Dexterity);
        set => SetAttribute(GameAttribute.Dexterity, value);
    }

    public bool UsesIntelligence
    {
        get => _state.SkillAttributes.HasFlag(GameAttribute.Intelligence);
        set => SetAttribute(GameAttribute.Intelligence, value);
    }

    // ---------- 随点伤类型变化的文案 ----------

    public string BaseDamageLabel => _state.DamageKind switch
    {
        DamageKind.Attack => "武器基础点伤（每击）",
        DamageKind.Spell => "技能基础点伤（每击）",
        _ => "每秒基础持续点伤",
    };

    public string SpeedLabel => _state.DamageKind switch
    {
        DamageKind.Attack => "武器基础攻击速度（次/秒）",
        DamageKind.Spell => "技能基础施法速度（次/秒）",
        _ => "基础速度（持续点伤不结算）",
    };

    public string KindHint => _state.DamageKind switch
    {
        DamageKind.Attack => "攻击：基础点伤、基础暴击值、基础速度都来自武器；吃「攻击速度提高」。",
        DamageKind.Spell => "法术：基础点伤、基础暴击值、基础速度都来自技能；吃「施法速度提高」。",
        _ => "持续点伤：基础值为每秒伤害；不暴击，也不按攻击 / 施法速度结算（每秒输出 = 暴击前每秒伤害）。",
    };

    public void Dispose()
    {
        _state.PropertyChanged -= OnStateChanged;
    }

    private void SetKind(DamageKind kind)
    {
        if (_state.DamageKind == kind)
        {
            return;
        }

        _state.DamageKind = kind;
        RefreshKindDependent();
    }

    private void SetAttribute(GameAttribute attribute, bool selected)
    {
        GameAttribute next = selected
            ? _state.SkillAttributes | attribute
            : _state.SkillAttributes & ~attribute;
        if (next == _state.SkillAttributes)
        {
            return;
        }

        _state.SkillAttributes = next;
        OnPropertyChanged(nameof(UsesStrength));
        OnPropertyChanged(nameof(UsesDexterity));
        OnPropertyChanged(nameof(UsesIntelligence));
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BuildState.DamageKind))
        {
            RefreshKindDependent();
        }
        else if (e.PropertyName == nameof(BuildState.SkillAttributes))
        {
            OnPropertyChanged(nameof(UsesStrength));
            OnPropertyChanged(nameof(UsesDexterity));
            OnPropertyChanged(nameof(UsesIntelligence));
        }
    }

    private void RefreshKindDependent()
    {
        OnPropertyChanged(nameof(IsAttack));
        OnPropertyChanged(nameof(IsSpell));
        OnPropertyChanged(nameof(IsDot));
        OnPropertyChanged(nameof(IsHitDamage));
        OnPropertyChanged(nameof(BaseDamageLabel));
        OnPropertyChanged(nameof(SpeedLabel));
        OnPropertyChanged(nameof(KindHint));
    }
}
