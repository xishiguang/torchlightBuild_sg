using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 武器高塔序列词缀库数据库：读取内嵌资源 <c>Data/tower_sequence_affixes.json</c>
/// （由 <c>tools/fetch_tlidb_tower_sequence.py</c> 从 tlidb 高塔序列页 <c>TOWER_Sequence</c> 抓取生成）。
/// 只读；提供 24 条高塔序列（中阶 10 + 高阶 14）与 111 条序列词缀，按序列 id / 词缀 id / modifierId / 等阶 / 武器类型查询。
/// </summary>
public sealed class TowerSequenceAffixDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.tower_sequence_affixes.json";

    private static readonly Lazy<TowerSequenceAffixDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, TowerSequenceDefinition> _byId;
    private readonly Dictionary<string, TowerSequenceAffixDefinition> _affixById;
    private readonly Dictionary<string, TowerSequenceAffixDefinition> _affixByModifierId;

    private TowerSequenceAffixDatabase(
        IReadOnlyList<TowerSequenceDefinition> sequences,
        string source,
        string fetchedAt,
        string note)
    {
        Sequences = sequences;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _byId = new Dictionary<string, TowerSequenceDefinition>(StringComparer.Ordinal);
        _affixById = new Dictionary<string, TowerSequenceAffixDefinition>(StringComparer.Ordinal);
        _affixByModifierId = new Dictionary<string, TowerSequenceAffixDefinition>(StringComparer.Ordinal);
        var allAffixes = new List<TowerSequenceAffixDefinition>();

        foreach (TowerSequenceDefinition sequence in sequences)
        {
            if (!_byId.TryAdd(sequence.Id, sequence))
            {
                throw new ArgumentException($"高塔序列 id 重复：{sequence.Id}", nameof(sequences));
            }

            foreach (TowerSequenceAffixDefinition affix in sequence.Affixes)
            {
                if (!_affixById.TryAdd(affix.Id, affix))
                {
                    throw new ArgumentException($"高塔序列词缀 id 重复：{affix.Id}", nameof(sequences));
                }

                if (!_affixByModifierId.TryAdd(affix.ModifierId, affix))
                {
                    throw new ArgumentException($"高塔序列词缀 modifierId 重复：{affix.ModifierId}（{affix.Id}）", nameof(sequences));
                }

                allAffixes.Add(affix);
            }
        }

        AllAffixes = allAffixes;
    }

    /// <summary>默认数据库（加载程序集内嵌的 tower_sequence_affixes.json，只加载一次）。</summary>
    public static TowerSequenceAffixDatabase Default => LazyDefault.Value;

    /// <summary>全部高塔序列（顺序：中阶序列 → 高阶序列，各自按 tlidb 页面首次出现顺序，共 24 条）。</summary>
    public IReadOnlyList<TowerSequenceDefinition> Sequences { get; }

    /// <summary>全部高塔序列词缀（按序列顺序拼接，序列内保持 tlidb 页面顺序，共 111 条）。</summary>
    public IReadOnlyList<TowerSequenceAffixDefinition> AllAffixes { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>高塔序列数量（24：中阶 10 + 高阶 14）。</summary>
    public int Count => Sequences.Count;

    /// <summary>序列词缀条数（111：中阶 51 + 高阶 60）。</summary>
    public int AffixCount => AllAffixes.Count;

    /// <summary>按序列 id 查找（如 <c>mid-1-2-6</c>、<c>high-1-1-1-5</c>）；找不到返回 <c>null</c>。</summary>
    public TowerSequenceDefinition? Find(string sequenceId)
        => !string.IsNullOrEmpty(sequenceId) && _byId.TryGetValue(sequenceId, out TowerSequenceDefinition? sequence) ? sequence : null;

    /// <summary>按词缀 id 查找（如 <c>tower-sequence.mid-1-2-6.160401001</c>）；找不到返回 <c>null</c>。</summary>
    public TowerSequenceAffixDefinition? FindAffix(string affixId)
        => !string.IsNullOrEmpty(affixId) && _affixById.TryGetValue(affixId, out TowerSequenceAffixDefinition? affix) ? affix : null;

    /// <summary>按 tlidb modifierId 查找词缀（如 <c>160401001</c>）；找不到返回 <c>null</c>。</summary>
    public TowerSequenceAffixDefinition? FindByModifierId(string modifierId)
        => !string.IsNullOrEmpty(modifierId) && _affixByModifierId.TryGetValue(modifierId, out TowerSequenceAffixDefinition? affix) ? affix : null;

    /// <summary>取指定等阶的全部序列（中阶序列 10 条 / 高阶序列 14 条）。</summary>
    public IReadOnlyList<TowerSequenceDefinition> ByKind(TowerSequenceKind kind)
        => Sequences.Where(s => s.Kind == kind).ToList();

    /// <summary>取适用于指定武器类型（装备类型名，如「法杖」「力量盾牌」）的全部序列词缀（保持库内顺序）。</summary>
    public IReadOnlyList<TowerSequenceAffixDefinition> AffixesFor(string weaponType)
        => string.IsNullOrEmpty(weaponType)
            ? Array.Empty<TowerSequenceAffixDefinition>()
            : AllAffixes.Where(a => a.AppliesTo(weaponType)).ToList();

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static TowerSequenceAffixDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Sequences is null || payload.Sequences.Count == 0)
        {
            throw new InvalidDataException("高塔序列词缀库数据格式不正确：缺少 sequences 数组。");
        }

        var sequences = new List<TowerSequenceDefinition>(payload.Sequences.Count);
        foreach (SequenceDto dto in payload.Sequences)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("高塔序列词缀库数据格式不正确：序列缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"高塔序列 {dto.Id} 缺少名称。");
            }

            if (!TowerSequenceKinds.TryParse(dto.Kind, out TowerSequenceKind kind))
            {
                throw new InvalidDataException($"高塔序列 {dto.Id} 的等阶「{dto.Kind}」未知（应为 中阶序列 / 高阶序列）。");
            }

            if (dto.Chips is null || dto.Chips.Count != kind.ChipCount())
            {
                throw new InvalidDataException($"高塔序列 {dto.Id}：{kind.DisplayName()}应有 {kind.ChipCount()} 枚芯片（chips）。");
            }

            if (dto.Affixes is null || dto.Affixes.Count == 0)
            {
                throw new InvalidDataException($"高塔序列 {dto.Id} 缺少词缀（affixes）。");
            }

            var affixes = new List<TowerSequenceAffixDefinition>(dto.Affixes.Count);
            foreach (AffixDto affixDto in dto.Affixes)
            {
                affixes.Add(BuildAffix(dto.Id, kind, dto.Chips, dto.Name, affixDto));
            }

            sequences.Add(new TowerSequenceDefinition(dto.Id, dto.Name, kind, dto.Chips, affixes));
        }

        return new TowerSequenceAffixDatabase(
            sequences,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 tower_sequence_affixes.json。</summary>
    public static TowerSequenceAffixDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(TowerSequenceAffixDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/tower_sequence_affixes.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private static TowerSequenceAffixDefinition BuildAffix(
        string sequenceId,
        TowerSequenceKind kind,
        IReadOnlyList<int> chips,
        string sequenceName,
        AffixDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Id))
        {
            throw new InvalidDataException($"高塔序列 {sequenceId} 的词缀缺少 id。");
        }

        if (string.IsNullOrWhiteSpace(dto.ModifierId))
        {
            throw new InvalidDataException($"高塔序列词缀 {dto.Id} 缺少 modifierId。");
        }

        if (string.IsNullOrWhiteSpace(dto.Template))
        {
            throw new InvalidDataException($"高塔序列词缀 {dto.Id} 缺少文本模板（template）。");
        }

        if (string.IsNullOrWhiteSpace(dto.Text))
        {
            throw new InvalidDataException($"高塔序列词缀 {dto.Id} 缺少效果文本（text）。");
        }

        if (dto.Sources is null || dto.Sources.Count == 0)
        {
            throw new InvalidDataException($"高塔序列词缀 {dto.Id} 缺少适用武器类型（sources）。");
        }

        if (dto.Sources.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException($"高塔序列词缀 {dto.Id} 的适用武器类型不能为空。");
        }

        return new TowerSequenceAffixDefinition(
            dto.Id,
            dto.ModifierId,
            kind,
            chips,
            sequenceId,
            sequenceName,
            dto.Template,
            dto.Text,
            dto.Sources);
    }

    // ---------- JSON DTO（字段与 tower_sequence_affixes.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<SequenceDto>? Sequences { get; set; }
    }

    private sealed class SequenceDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Kind { get; set; }

        public List<int>? Chips { get; set; }

        public List<AffixDto>? Affixes { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }

        public string? ModifierId { get; set; }

        public string? Template { get; set; }

        public string? Text { get; set; }

        public List<string>? Sources { get; set; }
    }
}
