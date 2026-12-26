using System.ComponentModel;
using System.Runtime.CompilerServices;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.Core;

/// <summary>
/// BD 构建状态：保存单个角色的全部可调输入，是 UI 与计算引擎之间唯一的数据契约。
/// <para>
/// 单位约定：凡名称以 <c>Percent</c> 结尾的输入均使用“百分点”（例如 75 表示 75%，
/// 150 表示 150%）；计算层内部一律换算为小数（0.75、1.50）后再参与运算。
/// </para>
/// <para>
/// 默认值是一套“示例角色”数值，仅用于让骨架打开即有结果可看。
/// </para>
/// </summary>
public sealed class BuildState : INotifyPropertyChanged
{
    private int _level = 90;

    private double _strength = 120;
    private double _dexterity = 80;
    private double _intelligence = 150;

    private double _baseLife = 1200;
    private double _baseEnergyShield = 150;
    private double _armor = 2500;

    private double _fireResistancePercent = 75;
    private double _iceResistancePercent = 45;
    private double _lightningResistancePercent = 30;
    private double _erosionResistancePercent = 20;

    private string _mainSkillName = "占位主技能";
    private double _skillBaseDamage = 120;
    private double _increasedDamagePercent = 150;
    private double _moreDamagePercent = 20;
    private double _critChancePercent = 35;
    private double _critMultiplierPercent = 180;
    private double _skillSpeed = 1.6;

    private string _selectedHeroId = string.Empty;
    private int _heroTraitRank = 1;
    private HeroTraitSelection? _heroTraits;

    public event PropertyChangedEventHandler? PropertyChanged;

    // ---------- 角色：基础信息 ----------

    /// <summary>角色等级（骨架阶段仅作展示，不参与公式）。</summary>
    public int Level
    {
        get => _level;
        set => Set(ref _level, value);
    }

    /// <summary>力量：占位公式中每点提供 <see cref="GameConstants.LifePerStrength"/> 点生命。</summary>
    public double Strength
    {
        get => _strength;
        set => Set(ref _strength, value);
    }

    /// <summary>敏捷：字段已预留，暂未接入占位公式。</summary>
    public double Dexterity
    {
        get => _dexterity;
        set => Set(ref _dexterity, value);
    }

    /// <summary>智慧：占位公式中每点提供 <see cref="GameConstants.EnergyShieldPerIntelligence"/> 点护盾。</summary>
    public double Intelligence
    {
        get => _intelligence;
        set => Set(ref _intelligence, value);
    }

    // ---------- 角色：生存基础 ----------

    /// <summary>基础生命（装备与天赋加成前的裸值）。</summary>
    public double BaseLife
    {
        get => _baseLife;
        set => Set(ref _baseLife, value);
    }

    /// <summary>基础护盾（装备与天赋加成前的裸值）。</summary>
    public double BaseEnergyShield
    {
        get => _baseEnergyShield;
        set => Set(ref _baseEnergyShield, value);
    }

    /// <summary>护甲值，用于计算物理减伤率。</summary>
    public double Armor
    {
        get => _armor;
        set => Set(ref _armor, value);
    }

    /// <summary>火焰抗性，单位：百分点。</summary>
    public double FireResistancePercent
    {
        get => _fireResistancePercent;
        set => Set(ref _fireResistancePercent, value);
    }

    /// <summary>冰冷抗性，单位：百分点。</summary>
    public double IceResistancePercent
    {
        get => _iceResistancePercent;
        set => Set(ref _iceResistancePercent, value);
    }

    /// <summary>闪电抗性，单位：百分点。</summary>
    public double LightningResistancePercent
    {
        get => _lightningResistancePercent;
        set => Set(ref _lightningResistancePercent, value);
    }

    /// <summary>腐蚀抗性，单位：百分点。</summary>
    public double ErosionResistancePercent
    {
        get => _erosionResistancePercent;
        set => Set(ref _erosionResistancePercent, value);
    }

    // ---------- 技能：主技能占位配置 ----------

    /// <summary>主技能名称（仅展示）。</summary>
    public string MainSkillName
    {
        get => _mainSkillName;
        set => Set(ref _mainSkillName, value ?? string.Empty);
    }

    /// <summary>技能基础伤害。</summary>
    public double SkillBaseDamage
    {
        get => _skillBaseDamage;
        set => Set(ref _skillBaseDamage, value);
    }

    /// <summary>增伤加成（加法区间），单位：百分点。</summary>
    public double IncreasedDamagePercent
    {
        get => _increasedDamagePercent;
        set => Set(ref _increasedDamagePercent, value);
    }

    /// <summary>更多伤害加成（独立乘区），单位：百分点。</summary>
    public double MoreDamagePercent
    {
        get => _moreDamagePercent;
        set => Set(ref _moreDamagePercent, value);
    }

    /// <summary>暴击率，单位：百分点。</summary>
    public double CritChancePercent
    {
        get => _critChancePercent;
        set => Set(ref _critChancePercent, value);
    }

    /// <summary>暴击伤害，单位：百分点（150 表示 150%，即 1.5 倍）。</summary>
    public double CritMultiplierPercent
    {
        get => _critMultiplierPercent;
        set => Set(ref _critMultiplierPercent, value);
    }

    /// <summary>每秒攻击 / 施法次数。</summary>
    public double SkillSpeed
    {
        get => _skillSpeed;
        set => Set(ref _skillSpeed, value);
    }

    // ---------- 角色：英雄与英雄特性 ----------

    /// <summary>当前选中的英雄 id（对应 <see cref="HeroDatabase"/> 中的 <see cref="Hero.Id"/>）；空串表示未选择。</summary>
    public string SelectedHeroId
    {
        get => _selectedHeroId;
        set => Set(ref _selectedHeroId, value ?? string.Empty);
    }

    /// <summary>特性等级（1 起，通常最高 5；创想鬼才的分支特性数据到 6）。决定显示各特性的哪一档数值。</summary>
    public int HeroTraitRank
    {
        get => _heroTraitRank;
        set
        {
            int clamped = Math.Max(1, value);
            if (_heroTraitRank == clamped)
            {
                return;
            }

            _heroTraitRank = clamped;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeroTraitRank)));
            NotifyHeroTraitsChanged();
        }
    }

    /// <summary>
    /// 当前英雄的特性选择器（基础特性 + 已点亮的特性 + 剩余特性点）。
    /// 选择变化后由界面调用 <see cref="NotifyHeroTraitsChanged"/> 通知订阅者（如「计算」页）。
    /// </summary>
    public HeroTraitSelection? HeroTraits
    {
        get => _heroTraits;
        set
        {
            if (ReferenceEquals(_heroTraits, value))
            {
                return;
            }

            _heroTraits = value;
            NotifyHeroTraitsChanged();
        }
    }

    /// <summary>特性选择在 <see cref="HeroTraitSelection"/> 内发生变化后，通知外部（计算页等）刷新。</summary>
    public void NotifyHeroTraitsChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeroTraits)));

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
