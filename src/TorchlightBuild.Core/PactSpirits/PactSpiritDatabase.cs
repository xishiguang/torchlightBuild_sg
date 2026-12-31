using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.PactSpirits;

/// <summary>
/// 契灵数据库：读取内嵌资源 <c>Data/pactspirits.json</c>
/// （由 <c>tools/fetch_tlidb_pactspirits.py</c> 从 tlidb「契灵」列表与战斗契灵详情页生成）。
/// <para>
/// 当前数据共 183 条：114 条战斗契灵（攻击 39 / 法术 18 / 召唤 15 / 生存 15 / 持续 12 /
/// 火冰电腐蚀各 3 / 灵药 3）与 69 条掉落契灵；掉落契灵只作数据录入。
/// </para>
/// </summary>
public sealed class PactSpiritDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.pactspirits.json";

    private static readonly Lazy<PactSpiritDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, PactSpiritDefinition> _byId;

    private PactSpiritDatabase(
        IReadOnlyList<PactSpiritDefinition> all,
        int maxBattleSlots,
        int maxDropSlots,
        IReadOnlyList<string> rules,
        string source,
        string fetchedAt,
        string note)
    {
        All = all;
        Battle = all.Where(item => item.IsBattle).ToList();
        Drops = all.Where(item => item.IsDropOnly).ToList();
        MaxBattleSlots = maxBattleSlots > 0 ? maxBattleSlots : 3;
        MaxDropSlots = maxDropSlots > 0 ? maxDropSlots : 3;
        Rules = rules;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        _byId = new Dictionary<string, PactSpiritDefinition>(StringComparer.Ordinal);
        foreach (PactSpiritDefinition item in all)
        {
            if (!_byId.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"契灵 id 重复：{item.Id}", nameof(all));
            }
        }
    }

    /// <summary>默认数据库（程序集内嵌资源，只加载一次）。</summary>
    public static PactSpiritDatabase Default => LazyDefault.Value;

    /// <summary>全部契灵，保持 tlidb 列表顺序。</summary>
    public IReadOnlyList<PactSpiritDefinition> All { get; }

    /// <summary>战斗契灵（114 条）。</summary>
    public IReadOnlyList<PactSpiritDefinition> Battle { get; }

    /// <summary>掉落契灵（69 条，只作数据录入）。</summary>
    public IReadOnlyList<PactSpiritDefinition> Drops { get; }

    /// <summary>可同时结契的战斗契灵数量（3）。</summary>
    public int MaxBattleSlots { get; }

    /// <summary>可同时结契的掉落契灵数量（3，数据参考）。</summary>
    public int MaxDropSlots { get; }

    /// <summary>tlidb / 帮助手册规则摘要。</summary>
    public IReadOnlyList<string> Rules { get; }

    public string Source { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    public int Count => All.Count;

    public int BattleCount => Battle.Count;

    public int DropCount => Drops.Count;

    /// <summary>按 id 查找；找不到返回 null。</summary>
    public PactSpiritDefinition? Find(string? id)
        => !string.IsNullOrWhiteSpace(id) && _byId.TryGetValue(id, out PactSpiritDefinition? item) ? item : null;

    /// <summary>按 id 或名称查找（名称精确匹配）；找不到返回 null。</summary>
    public PactSpiritDefinition? FindByIdOrName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (_byId.TryGetValue(value, out PactSpiritDefinition? byId))
        {
            return byId;
        }

        string trimmed = value.Trim();
        return All.FirstOrDefault(item => string.Equals(item.Name, trimmed, StringComparison.Ordinal));
    }

    /// <summary>按类型筛选；不传类型返回全部。</summary>
    public IReadOnlyList<PactSpiritDefinition> ByCategory(PactSpiritCategory? category = null)
        => category is { } value ? All.Where(item => item.Category == value).ToList() : All;

    /// <summary>按类型统计数量（便于测试 / 页面摘要）。</summary>
    public int CountByCategory(PactSpiritCategory category) => All.Count(item => item.Category == category);

    /// <summary>按稀有度统计数量。</summary>
    public int CountByRarity(PactSpiritRarity rarity) => All.Count(item => item.Rarity == rarity);

    /// <summary>从 JSON 文本构造数据库（便于测试）。</summary>
    public static PactSpiritDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Pactspirits is null || payload.Pactspirits.Count == 0)
        {
            throw new InvalidDataException("契灵数据格式不正确：缺少 pactspirits 数组。");
        }

        var items = new List<PactSpiritDefinition>(payload.Pactspirits.Count);
        foreach (PactSpiritDto dto in payload.Pactspirits)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("契灵数据格式不正确：契灵缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"契灵 {dto.Id} 缺少名称。");
            }

            if (!PactSpiritCategories.TryParse(dto.CategoryKey ?? dto.Category, out PactSpiritCategory category))
            {
                throw new InvalidDataException($"契灵 {dto.Id} 的类型未知：「{dto.CategoryKey} / {dto.Category}」。");
            }

            if (!PactSpiritRarities.TryParse(dto.RarityKey ?? dto.Rarity, out PactSpiritRarity rarity))
            {
                throw new InvalidDataException($"契灵 {dto.Id} 的稀有度未知：「{dto.RarityKey} / {dto.Rarity}」。");
            }

            var levelEffects = new List<PactSpiritLevelEffect>();
            foreach (PactSpiritLevelEffectDto effectDto in dto.LevelEffects ?? new List<PactSpiritLevelEffectDto>())
            {
                if (effectDto.Level < PactSpiritLevelRules.MinLevel || effectDto.Level > PactSpiritLevelRules.MaxLevel)
                {
                    continue;
                }

                levelEffects.Add(new PactSpiritLevelEffect(effectDto.Level, effectDto.Lines ?? new List<string>()));
            }

            var contractNodes = new List<PactContractNodeDefinition>();
            foreach (PactContractNodeDto nodeDto in dto.ContractNodes ?? new List<PactContractNodeDto>())
            {
                if (!TryParseContractKind(nodeDto.Kind, out PactContractNodeKind kind))
                {
                    throw new InvalidDataException($"契灵 {dto.Id} 的契约盘节点类型未知：「{nodeDto.Kind}」。");
                }

                contractNodes.Add(new PactContractNodeDefinition(
                    nodeDto.Index,
                    nodeDto.Level,
                    kind,
                    nodeDto.Ring ?? string.Empty,
                    nodeDto.Name ?? string.Empty,
                    nodeDto.EffectLines ?? new List<string>(),
                    nodeDto.Icon ?? string.Empty,
                    nodeDto.IconUrl ?? string.Empty,
                    nodeDto.DataId));
            }

            items.Add(new PactSpiritDefinition(
                dto.Id,
                dto.Slug,
                dto.Name,
                category,
                rarity,
                dto.Icon,
                dto.IconUrl,
                dto.Overview,
                dto.EnhancementName,
                dto.EnhancementModifiers ?? new List<string>(),
                dto.AscensionRewards ?? new List<string>(),
                dto.EnhancementIconUrl,
                dto.EnhancementId,
                dto.EnhancementLevel,
                dto.SourceUrl,
                dto.IsUnnamed,
                contractNodes,
                levelEffects));
        }

        var rules = payload.Rules ?? new List<string>();
        return new PactSpiritDatabase(
            items,
            payload.MaxBattleSlots,
            payload.MaxDropSlots,
            rules,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    private static bool TryParseContractKind(string? value, out PactContractNodeKind kind)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "inner":
                kind = PactContractNodeKind.Inner;
                return true;
            case "middle":
                kind = PactContractNodeKind.Middle;
                return true;
            case "outer":
                kind = PactContractNodeKind.Outer;
                return true;
            case "fateslot":
                kind = PactContractNodeKind.FateSlot;
                return true;
            case "undeterminedfateslot":
                kind = PactContractNodeKind.UndeterminedFateSlot;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static PactSpiritDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(PactSpiritDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException("缺少内嵌契灵数据资源：" + EmbeddedResourceName);
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public int MaxBattleSlots { get; set; }

        public int MaxDropSlots { get; set; }

        public List<string>? Rules { get; set; }

        public List<PactSpiritDto>? Pactspirits { get; set; }
    }

    private sealed class PactSpiritDto
    {
        public string Id { get; set; } = string.Empty;

        public string Slug { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string? Category { get; set; }

        public string? CategoryKey { get; set; }

        public string? Rarity { get; set; }

        public string? RarityKey { get; set; }

        public string Icon { get; set; } = string.Empty;

        public string IconUrl { get; set; } = string.Empty;

        public string Overview { get; set; } = string.Empty;

        public string EnhancementName { get; set; } = string.Empty;

        public List<string>? EnhancementModifiers { get; set; }

        public List<string>? AscensionRewards { get; set; }

        public string EnhancementIconUrl { get; set; } = string.Empty;

        public int EnhancementId { get; set; }

        public int EnhancementLevel { get; set; }

        public string SourceUrl { get; set; } = string.Empty;

        public bool IsUnnamed { get; set; }

        public List<PactContractNodeDto>? ContractNodes { get; set; }

        public List<PactSpiritLevelEffectDto>? LevelEffects { get; set; }
    }

    private sealed class PactSpiritLevelEffectDto
    {
        public int Level { get; set; }

        public List<string>? Lines { get; set; }
    }

    private sealed class PactContractNodeDto
    {
        public int Index { get; set; }

        public int Level { get; set; }

        public string? Kind { get; set; }

        public string? Ring { get; set; }

        public string? Name { get; set; }

        public List<string>? EffectLines { get; set; }

        public string? EffectText { get; set; }

        public string? Icon { get; set; }

        public string? IconUrl { get; set; }

        public int DataId { get; set; }
    }
}
