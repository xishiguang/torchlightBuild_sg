using System.Collections.ObjectModel;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Prisms;

/// <summary>一条「范围内的所有某类天赋可额外加点 N 次」规则。</summary>
public sealed record PrismExtraPointBonus(TalentNodeKind Kind, int Points);

/// <summary>
/// 一条异度棱镜词缀 / 范围 / 基础词缀 / 异化核心词缀。
/// <para>
/// 校准池中的词缀（<see cref="PrismAffixKind.Range"/> / <see cref="PrismAffixKind.Rare"/> /
/// <see cref="PrismAffixKind.Legendary"/>）可写入对应孔位；基础词缀与异化核心词缀只作为资料与特殊棱镜说明使用。
/// </para>
/// </summary>
public sealed class PrismAffixDefinition
{
    public PrismAffixDefinition(
        string id,
        PrismAffixKind kind,
        string text,
        IReadOnlyList<string>? lines = null,
        IReadOnlyList<string>? modifierIds = null,
        int weight = 1,
        PrismRangeShape? shape = null,
        TalentNodeKind? targetKind = null,
        string? effectText = null,
        IReadOnlyList<PrismExtraPointBonus>? extraPointBonuses = null,
        IReadOnlyList<TalentNodeKind>? ignorePrerequisiteKinds = null,
        bool requiresTwoLegendaryInRange = false,
        string? penaltyText = null,
        string? coreName = null,
        string? coreEffectText = null,
        string? baseKind = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("异度棱镜词缀 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"异度棱镜词缀 {id} 的文本不能为空。", nameof(text));
        }

        if (weight < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), weight, $"异度棱镜词缀 {id} 的权重必须大于 0。");
        }

        Id = id;
        Kind = kind;
        Text = text;
        Lines = new ReadOnlyCollection<string>(
            (lines ?? text.Split('\n')).Select(line => line.Trim()).Where(line => line.Length > 0).ToList());
        ModifierIds = new ReadOnlyCollection<string>((modifierIds ?? Array.Empty<string>()).ToList());
        Weight = weight;
        Shape = shape;
        TargetKind = targetKind;
        EffectText = string.IsNullOrWhiteSpace(effectText) ? text : effectText!;
        ExtraPointBonuses = new ReadOnlyCollection<PrismExtraPointBonus>(
            (extraPointBonuses ?? Array.Empty<PrismExtraPointBonus>())
                .Where(b => b.Points > 0)
                .ToList());
        IgnorePrerequisiteKinds = new ReadOnlyCollection<TalentNodeKind>(
            (ignorePrerequisiteKinds ?? Array.Empty<TalentNodeKind>()).Distinct().ToList());
        RequiresTwoLegendaryInRange = requiresTwoLegendaryInRange;
        PenaltyText = penaltyText ?? string.Empty;
        CoreName = coreName ?? string.Empty;
        CoreEffectText = coreEffectText ?? string.Empty;
        BaseKind = baseKind ?? string.Empty;
    }

    /// <summary>tlidb modifierId / 数据内稳定 id。</summary>
    public string Id { get; }

    /// <summary>词缀类别。</summary>
    public PrismAffixKind Kind { get; }

    /// <summary>类别显示名。</summary>
    public string KindName => Kind.DisplayName();

    /// <summary>完整文本（可能含多行）。</summary>
    public string Text { get; }

    /// <summary>按行拆分的文本。</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>该条词缀在 tlidb 页面出现过的全部 modifierId（按效果文本去重后保留）。</summary>
    public IReadOnlyList<string> ModifierIds { get; }

    /// <summary>页面出现次数（权重，用于校准随机池）。</summary>
    public int Weight { get; }

    /// <summary>影响范围形状（仅范围词缀有值）。</summary>
    public PrismRangeShape? Shape { get; }

    /// <summary>作用的天赋类型（稀有 / 传奇范围类词缀）。</summary>
    public TalentNodeKind? TargetKind { get; }

    /// <summary>去掉「范围内的所有…还获得：」前缀后的效果文本；范围 / 传奇词缀为完整文本的子集。</summary>
    public string EffectText { get; }

    /// <summary>可额外加点的规则列表（传奇机制词缀）。</summary>
    public IReadOnlyList<PrismExtraPointBonus> ExtraPointBonuses { get; }

    /// <summary>可无视前置点数要求的天赋类型（传奇机制词缀）。</summary>
    public IReadOnlyList<TalentNodeKind> IgnorePrerequisiteKinds { get; }

    /// <summary>是否需要「范围内激活 2 个传奇中型天赋」才生效（传奇机制词缀）。</summary>
    public bool RequiresTwoLegendaryInRange { get; }

    /// <summary>异化核心的负面代价文本（如「-5% 元素抗性」）。</summary>
    public string PenaltyText { get; }

    /// <summary>异化核心 / 特殊核心名称（如「一荣俱荣」）。</summary>
    public string CoreName { get; }

    /// <summary>特殊核心效果文本。</summary>
    public string CoreEffectText { get; }

    /// <summary>基础词缀种类（random-affix-bonus / core-bonus / core-replace / inverse）。</summary>
    public string BaseKind { get; }

    /// <summary>该词缀是否可放入指定孔位。</summary>
    public bool IsCompatibleWith(PrismAffixSlot slot) => Kind.IsCompatible(slot);

    /// <summary>是否对指定天赋类型提供额外加点。</summary>
    public bool GrantsExtraPointsTo(TalentNodeKind kind, out int points)
    {
        foreach (PrismExtraPointBonus bonus in ExtraPointBonuses)
        {
            if (bonus.Kind == kind)
            {
                points = bonus.Points;
                return true;
            }
        }

        points = 0;
        return false;
    }

    /// <summary>是否对指定天赋类型无视前置点数要求。</summary>
    public bool IgnoresPrerequisiteFor(TalentNodeKind kind) => IgnorePrerequisiteKinds.Contains(kind);

    /// <summary>是否作用于指定天赋类型（无 TargetKind 时视为通用）。</summary>
    public bool AppliesTo(TalentNodeKind kind) => TargetKind is null || TargetKind == kind;

    /// <summary>是否是唯一一条「范围内激活 2 个传奇中型天赋时」的传奇机制词缀。</summary>
    public bool HasTwoLegendaryCondition => RequiresTwoLegendaryInRange;

    public override string ToString() => $"{KindName}（{Text.Replace('\n', ' ')}）";
}
