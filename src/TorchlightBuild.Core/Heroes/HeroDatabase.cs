using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Heroes;

/// <summary>
/// 英雄特性数据库：读取内嵌资源 <c>Data/heroes.json</c>（由 <c>tools/fetch_tlidb_heroes.py</c> 生成）。
/// 只读；提供按 id 查询与全部英雄列表。
/// </summary>
public sealed class HeroDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.heroes.json";

    private static readonly Lazy<HeroDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, Hero> _byId;

    private HeroDatabase(
        IReadOnlyList<Hero> heroes,
        string source,
        string fetchedAt,
        string note)
    {
        Heroes = heroes;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;
        _byId = new Dictionary<string, Hero>(StringComparer.Ordinal);
        foreach (Hero hero in heroes)
        {
            if (!_byId.TryAdd(hero.Id, hero))
            {
                throw new ArgumentException($"英雄 id 重复：{hero.Id}", nameof(heroes));
            }
        }
    }

    /// <summary>默认数据库（加载程序集内嵌的 heroes.json，只加载一次）。</summary>
    public static HeroDatabase Default => LazyDefault.Value;

    /// <summary>全部英雄，顺序与 tlidb 列表一致。</summary>
    public IReadOnlyList<Hero> Heroes { get; }

    /// <summary>数据来源地址。</summary>
    public string Source { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明（站方注明为测试期数据等）。</summary>
    public string Note { get; }

    public int Count => Heroes.Count;

    public Hero? Find(string id) => id is not null && _byId.TryGetValue(id, out Hero? hero) ? hero : null;

    /// <summary>树状特性（特殊机制）的英雄列表。</summary>
    public IReadOnlyList<Hero> TreeHeroes => Heroes.Where(h => h.IsTree).ToList();

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static HeroDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Heroes is null)
        {
            throw new InvalidDataException("英雄数据格式不正确：缺少 heroes 数组。");
        }

        var heroes = new List<Hero>(payload.Heroes.Count);
        foreach (HeroDto dto in payload.Heroes)
        {
            var traits = new List<HeroTrait>(dto.Traits.Count);
            foreach (TraitDto t in dto.Traits)
            {
                var tiers = t.Tiers
                    .Select(tier => new HeroTraitTier(tier.Level, tier.Lines.ToList()))
                    .ToList();
                traits.Add(new HeroTrait(
                    t.Id,
                    t.Name,
                    t.RequiredLevel,
                    t.Icon,
                    t.X,
                    t.Y,
                    t.R,
                    tiers,
                    HeroTraitCategoryRules.Parse(t.Category)));
            }

            var edges = (dto.TreeEdges ?? new List<string[]>())
                .Where(e => e.Length >= 2)
                .Select(e => new HeroTreeEdge(e[0], e[1]))
                .ToList();

            heroes.Add(new Hero(
                dto.Id,
                dto.Name,
                dto.TraitName,
                dto.Description,
                dto.RecommendedSkill,
                dto.Portrait,
                dto.IsTree,
                dto.TreeViewBox,
                edges,
                traits));
        }

        return new HeroDatabase(heroes, payload.Source ?? string.Empty, payload.FetchedAt ?? string.Empty, payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 heroes.json。</summary>
    public static HeroDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(HeroDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/heroes.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    // ---------- JSON DTO（字段与 heroes.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<HeroDto>? Heroes { get; set; }
    }

    private sealed class HeroDto
    {
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string TraitName { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string RecommendedSkill { get; set; } = string.Empty;

        public string? Portrait { get; set; }

        public bool IsTree { get; set; }

        public List<double>? TreeViewBox { get; set; }

        public List<string[]>? TreeEdges { get; set; }

        public List<TraitDto> Traits { get; set; } = new();
    }

    private sealed class TraitDto
    {
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int RequiredLevel { get; set; }

        /// <summary>特性分类：major / minor；缺省或其它值视为未分类。</summary>
        public string? Category { get; set; }

        public string? Icon { get; set; }

        public double? X { get; set; }

        public double? Y { get; set; }

        public double? R { get; set; }

        public List<TierDto> Tiers { get; set; } = new();
    }

    private sealed class TierDto
    {
        public int Level { get; set; }

        public List<string> Lines { get; set; } = new();
    }
}
