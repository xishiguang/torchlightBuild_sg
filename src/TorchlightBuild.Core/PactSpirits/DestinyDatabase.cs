using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.PactSpirits;

/// <summary>
/// 命运数据库：读取内嵌资源 <c>Data/destinies.json</c>
/// （由 <c>tools/fetch_tlidb_destinies.py</c> 从 tlidb「命运」列表与帮助手册生成）。
/// <para>
/// 共 193 条：小型宿命 51 / 中型宿命 42 / 天命 46 / 双生天命 53 / 未定宿命 1。
/// 安装资格上限：小型 9 / 中型 4 / 天命 5 / 未定宿命 1（独立特殊槽位）。
/// </para>
/// </summary>
public sealed class DestinyDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.destinies.json";

    private static readonly Lazy<DestinyDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, DestinyDefinition> _byId;

    private DestinyDatabase(
        IReadOnlyList<DestinyDefinition> all,
        IReadOnlyList<string> rules,
        IReadOnlyList<string> helpTexts,
        string source,
        string helpSource,
        string fetchedAt,
        string note)
    {
        All = all;
        Rules = rules;
        HelpTexts = helpTexts;
        Source = source;
        HelpSource = helpSource;
        FetchedAt = fetchedAt;
        Note = note;

        Small = all.Where(item => item.Category == DestinyCategory.Small).ToList();
        Medium = all.Where(item => item.Category == DestinyCategory.Medium).ToList();
        Kismet = all.Where(item => item.Category == DestinyCategory.Kismet).ToList();
        DualKismet = all.Where(item => item.Category == DestinyCategory.DualKismet).ToList();
        Undetermined = all.Where(item => item.Category == DestinyCategory.Undetermined).ToList();

        _byId = new Dictionary<string, DestinyDefinition>(StringComparer.Ordinal);
        foreach (DestinyDefinition item in all)
        {
            if (!_byId.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"命运 id 重复：{item.Id}", nameof(all));
            }
        }
    }

    public static DestinyDatabase Default => LazyDefault.Value;

    public IReadOnlyList<DestinyDefinition> All { get; }

    public IReadOnlyList<DestinyDefinition> Small { get; }

    public IReadOnlyList<DestinyDefinition> Medium { get; }

    public IReadOnlyList<DestinyDefinition> Kismet { get; }

    public IReadOnlyList<DestinyDefinition> DualKismet { get; }

    public IReadOnlyList<DestinyDefinition> Undetermined { get; }

    public int Count => All.Count;

    public int SmallCount => Small.Count;

    public int MediumCount => Medium.Count;

    public int KismetCount => Kismet.Count;

    public int DualKismetCount => DualKismet.Count;

    public int UndeterminedCount => Undetermined.Count;

    public int MaxSmall => DestinyRules.MaxSmall;

    public int MaxMedium => DestinyRules.MaxMedium;

    public int MaxKismet => DestinyRules.MaxKismet;

    public int MaxUndetermined => DestinyRules.MaxUndetermined;

    public IReadOnlyList<string> Rules { get; }

    public IReadOnlyList<string> HelpTexts { get; }

    public string Source { get; }

    public string HelpSource { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    public DestinyDefinition? Find(string? id)
        => !string.IsNullOrWhiteSpace(id) && _byId.TryGetValue(id, out DestinyDefinition? item) ? item : null;

    public IReadOnlyList<DestinyDefinition> ByCategory(DestinyCategory category)
        => All.Where(item => item.Category == category).ToList();

    public int CountByCategory(DestinyCategory category) => All.Count(item => item.Category == category);

    public static DestinyDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Destinies is null || payload.Destinies.Count == 0)
        {
            throw new InvalidDataException("命运数据格式不正确：缺少 destinies 数组。");
        }

        var items = new List<DestinyDefinition>(payload.Destinies.Count);
        foreach (DestinyDto dto in payload.Destinies)
        {
            if (string.IsNullOrWhiteSpace(dto.Id))
            {
                throw new InvalidDataException("命运数据格式不正确：条目缺少 id。");
            }

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new InvalidDataException($"命运 {dto.Id} 缺少名称。");
            }

            if (!DestinyCategories.TryParse(dto.CategoryKey ?? dto.Category, out DestinyCategory category))
            {
                throw new InvalidDataException($"命运 {dto.Id} 的类别未知：「{dto.CategoryKey} / {dto.Category}」。");
            }

            items.Add(new DestinyDefinition(
                dto.Id,
                dto.Slug,
                dto.Name,
                category,
                dto.Icon,
                dto.IconUrl,
                dto.EffectLines ?? new List<string>(),
                dto.Footer,
                dto.SourceUrl));
        }

        return new DestinyDatabase(
            items,
            payload.Rules ?? new List<string>(),
            payload.HelpTexts ?? new List<string>(),
            payload.Source ?? string.Empty,
            payload.HelpSource ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    private static DestinyDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(DestinyDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException("缺少内嵌命运数据资源：" + EmbeddedResourceName);
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? HelpSource { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<string>? Rules { get; set; }

        public List<string>? HelpTexts { get; set; }

        public List<DestinyDto>? Destinies { get; set; }
    }

    private sealed class DestinyDto
    {
        public string Id { get; set; } = string.Empty;

        public string Slug { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string? Category { get; set; }

        public string? CategoryKey { get; set; }

        public string Icon { get; set; } = string.Empty;

        public string IconUrl { get; set; } = string.Empty;

        public List<string>? EffectLines { get; set; }

        public string Footer { get; set; } = string.Empty;

        public string SourceUrl { get; set; } = string.Empty;
    }
}
