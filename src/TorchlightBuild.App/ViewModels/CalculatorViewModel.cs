using System.ComponentModel;
using System.Globalization;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：订阅 <see cref="BuildState"/> 的任何改动并实时重算，
/// 对外暴露 <see cref="Result"/>（供顶部指标卡绑定）与 <see cref="SurvivalRows"/> / <see cref="DamageRows"/>（明细行）。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly BuildState _state;
    private BuildResult _result;
    private IReadOnlyList<DetailRow> _survivalRows = Array.Empty<DetailRow>();
    private IReadOnlyList<DetailRow> _damageRows = Array.Empty<DetailRow>();

    public CalculatorViewModel(BuildState state)
    {
        _state = state;
        _result = null!;
        _state.PropertyChanged += OnStateChanged;
        Recalculate();
    }

    /// <summary>最近一次计算结果。</summary>
    public BuildResult Result
    {
        get => _result;
        private set => SetProperty(ref _result, value);
    }

    /// <summary>生存明细行。</summary>
    public IReadOnlyList<DetailRow> SurvivalRows
    {
        get => _survivalRows;
        private set => SetProperty(ref _survivalRows, value);
    }

    /// <summary>伤害明细行。</summary>
    public IReadOnlyList<DetailRow> DamageRows
    {
        get => _damageRows;
        private set => SetProperty(ref _damageRows, value);
    }

    /// <summary>手动触发一次重算（输入时已自动重算，按钮只是兜底入口）。</summary>
    public void Recalculate()
    {
        BuildResult result = BuildCalculator.Calculate(_state);
        Result = result;
        SurvivalRows = BuildSurvivalRows(result.Survival);
        DamageRows = BuildDamageRows(result.Damage);
    }

    public void Dispose()
    {
        _state.PropertyChanged -= OnStateChanged;
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e) => Recalculate();

    private static IReadOnlyList<DetailRow> BuildSurvivalRows(SurvivalResult s) => new List<DetailRow>
    {
        new("最大生命", Number(s.MaxLife, "N0")),
        new("最大护盾", Number(s.MaxEnergyShield, "N0")),
        new("有效生命池", Number(s.EffectivePool, "N0")),
        new("护甲物理减伤", Percent(s.PhysicalReduction)),
        new("火焰抗性（上限 75%）", Percent(s.FireResistance)),
        new("冰冷抗性", Percent(s.IceResistance)),
        new("闪电抗性", Percent(s.LightningResistance)),
        new("腐蚀抗性", Percent(s.ErosionResistance)),
        new("平均元素减伤", Percent(s.AverageElementalReduction)),
        new("物理等效生命", Number(s.PhysicalEhp, "N0")),
        new("元素等效生命", Number(s.ElementalEhp, "N0")),
    };

    private static IReadOnlyList<DetailRow> BuildDamageRows(DamageResult d) => new List<DetailRow>
    {
        new("技能基础伤害", Number(d.BaseDamage, "N0")),
        new("增伤乘区", Multiplier(d.IncreasedMultiplier)),
        new("更多伤害乘区", Multiplier(d.MoreMultiplier)),
        new("理论单次命中（未计暴击）", Number(d.ExpectedHit, "N1")),
        new("暴击率", Percent(d.CritChance)),
        new("暴击伤害", Multiplier(d.CritMultiplier)),
        new("暴击期望乘区", Multiplier(d.CritExpectedMultiplier)),
        new("每秒攻击 / 施法次数", Number(d.AttacksPerSecond, "0.00")),
        new("期望单次命中", Number(d.ExpectedHitWithCrit, "N1")),
        new("预期 DPS", Number(d.ExpectedDps, "N1")),
    };

    private static string Number(double value, string format) => value.ToString(format, Invariant);

    private static string Percent(double fraction) => (fraction * 100.0).ToString("0.0", Invariant) + "%";

    private static string Multiplier(double multiplier) => "×" + multiplier.ToString("0.00", Invariant);
}
