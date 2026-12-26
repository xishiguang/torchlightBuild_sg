using System.ComponentModel;
using System.Globalization;
using TorchlightBuild.Core;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Heroes;

namespace TorchlightBuild.App.ViewModels;

/// <summary>
/// 「计算」页：订阅 <see cref="BuildState"/> 的任何改动并实时重算，
/// 对外暴露 <see cref="Result"/>（供顶部指标卡绑定）与各部分明细行。
/// </summary>
public sealed class CalculatorViewModel : ObservableObject, IDisposable
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private readonly BuildState _state;
    private readonly HeroDatabase _heroDb;
    private BuildResult _result;
    private IReadOnlyList<DetailRow> _survivalRows = Array.Empty<DetailRow>();
    private IReadOnlyList<DetailRow> _damageRows = Array.Empty<DetailRow>();
    private IReadOnlyList<DetailRow> _heroRows = Array.Empty<DetailRow>();

    public CalculatorViewModel(BuildState state, HeroDatabase heroDb)
    {
        _state = state;
        _heroDb = heroDb;
        _result = null!;
        _state.PropertyChanged += OnStateChanged;
        Recalculate();
    }

    /// <summary>共享的构建状态（计算页的临时基础输入直接绑定它）。</summary>
    public BuildState State => _state;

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

    /// <summary>当前英雄与英雄特性选择记录（仅展示，尚未折算为词条数值）。</summary>
    public IReadOnlyList<DetailRow> HeroRows
    {
        get => _heroRows;
        private set => SetProperty(ref _heroRows, value);
    }

    /// <summary>手动触发一次重算（输入时已自动重算，按钮只是兜底入口）。</summary>
    public void Recalculate()
    {
        BuildResult result = BuildCalculator.Calculate(_state);
        Result = result;
        SurvivalRows = BuildSurvivalRows(result.Survival);
        DamageRows = BuildDamageRows(result.Damage);
        HeroRows = BuildHeroRows();
    }

    public void Dispose()
    {
        _state.PropertyChanged -= OnStateChanged;
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e) => Recalculate();

    private static IReadOnlyList<DetailRow> BuildSurvivalRows(SurvivalResult s) => new List<DetailRow>
    {
        new("最大生命（等级基础 50 + 13/级）", Number(s.MaxLife, "N0")),
        new("最大护盾", Number(s.MaxEnergyShield, "N0")),
        new("有效生命池（生命 + 护盾，护盾先结算）", Number(s.EffectivePool, "N0")),
        new("有效抗性上限", Percent(s.ResistanceCap)),
        new("火焰抗性（有效）", Percent(s.FireResistance)),
        new("冰冷抗性（有效）", Percent(s.IceResistance)),
        new("闪电抗性（有效）", Percent(s.LightningResistance)),
        new("腐蚀抗性（有效）", Percent(s.ErosionResistance)),
        new("四系平均抗性", Percent(s.AverageResistance)),
        new("护甲减伤（物理，上限 80%）", Percent(s.ArmorReductionPhysical)),
        new("护甲减伤（非物理，只生效 60%）", Percent(s.ArmorReductionNonPhysical)),
        new("闪避值（等级 +2/级 + 装备）", Number(s.EvasionRating, "N0")),
        new($"闪避率（攻击 · 敌人命中 {Number(s.EnemyHitRating, "0")}）", Percent(s.EvasionChanceAttack)),
        new("闪避率（法术 · 闪避值 −40%）", Percent(s.EvasionChanceSpell)),
        new("物理击中 · 等效生命", Number(s.PhysicalHitEhp, "N0")),
        new("元素法术 · 等效生命", Number(s.ElementalSpellEhp, "N0")),
        new("持续伤害 · 等效生命（只吃抗性）", Number(s.DamageOverTimeEhp, "N0")),
        new($"护盾充能（延迟 {Number(s.ShieldRechargeDelaySeconds, "0.#")} 秒，每秒 {Number(s.ShieldRechargeRatePercent, "0")}% 最大护盾）",
            Number(s.ShieldRechargePerSecond, "N0") + " /秒"),
        new("生命返还上限（30%）", Number(s.LifeRegainCap, "N0")),
        new("护盾返还上限（30%）", Number(s.ShieldRegainCap, "N0")),
        new("返还间隔（生命 / 护盾独立）", Number(s.RegainIntervalSeconds, "0.0") + " 秒"),
    };

    private static IReadOnlyList<DetailRow> BuildDamageRows(DamageResult d)
    {
        bool isDot = d.Kind == DamageKind.DamageOverTime;
        return new List<DetailRow>
        {
            new("点伤类型", d.Kind.DisplayName()),
            new("基础点伤", Number(d.BaseDamage, "N0")),
            new("关联属性点合计", Number(d.AttributePoints, "N0")),
            new("属性乘区（每点 +0.5%）", Multiplier(d.AttributeMultiplier)),
            new("增伤乘区（加法区间）", Multiplier(d.IncreasedMultiplier)),
            new("更多伤害乘区", Multiplier(d.MoreMultiplier)),
            new(isDot ? "暴击前每秒伤害" : "暴击前单次命中", Number(d.PreCritDamage, "N2")),
            new("最终暴击值", Number(d.FinalCritValue, "N0")),
            new("实际暴击率（最终暴击值 ÷ 10000）", isDot ? "不暴击" : Percent(d.CritChance)),
            new("暴击伤害", isDot ? "—" : Multiplier(d.CritDamageMultiplier)),
            new("暴击期望乘区", Multiplier(d.CritExpectedMultiplier)),
            new(isDot ? "期望每秒伤害" : "期望单次命中", Number(d.ExpectedHit, "N2")),
            new("每秒攻击 / 施法次数", isDot ? "—" : Number(d.Speed, "0.00")),
            new("输出间隔（秒）", isDot ? "—" : Number(d.IntervalSeconds, "0.000")),
            new("预期 DPS", Number(d.ExpectedDps, "N2")),
        };
    }

    private IReadOnlyList<DetailRow> BuildHeroRows()
    {
        Hero? hero = _heroDb.Find(_state.SelectedHeroId);
        if (hero is null)
        {
            return new List<DetailRow> { new("英雄", "未选择") };
        }

        HeroTraitSelection? selection = _state.HeroTraits;
        string active = selection is null
            ? "—"
            : string.Join("、", selection.ActiveTraits.Select(t => t.Name));
        string points = selection is null
            ? "—"
            : $"{selection.PointsUsed} / {selection.PointsTotal}";

        return new List<DetailRow>
        {
            new("英雄", hero.DisplayName),
            new("特性机制", hero.IsTree ? "树状特性（需先点亮前置）" : "3 点特性（同需求等级互斥）"),
            new("特性等级", _state.HeroTraitRank.ToString(Invariant)),
            new("生效特性", active),
            new("特性点", points),
        };
    }

    private static string Number(double value, string format) => value.ToString(format, Invariant);

    private static string Percent(double fraction) => (fraction * 100.0).ToString("0.0", Invariant) + "%";

    private static string Multiplier(double multiplier) => "×" + multiplier.ToString("0.000", Invariant);
}
