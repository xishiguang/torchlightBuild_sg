using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Memories;

/// <summary>
/// 追忆复苏词缀库：读取内嵌资源 <c>Data/memory_revival.json</c>
/// （由 <c>tools/fetch_tlidb_memory_revival.py</c> 从 tlidb「追忆复苏 Affix /83」与帮助手册生成）。
/// <para>
/// 共 83 条 = 复苏词缀 36 条 + 特殊随机词缀 47 条（其中 37 条英雄专属、10 条无英雄限定）。
/// 这些词条<strong>只会作用于英雄追忆，最多只生效一条</strong>（<see cref="MemoryRevivalRules"/>），
/// 不属于英雄特性可直接获得的属性；装配生效的词条由 <see cref="MemoryRevivalCalculator"/> 参与数值计算，
/// 词缀库页仍以只读方式展示全部 83 条定义。
/// </para>
/// </summary>
public sealed class MemoryRevivalDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.memory_revival.json";

    private static readonly Lazy<MemoryRevivalDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, MemoryRevivalAffixDefinition> _byId;

    private MemoryRevivalDatabase(
        IReadOnlyList<MemoryRevivalAffixDefinition> all,
        IReadOnlyList<HelpTextSection> helpTexts,
        string source,
        string fetchedAt,
        string note)
    {
        All = all;
        HelpTexts = helpTexts;
        Source = source;
        FetchedAt = fetchedAt;
        Note = note;

        RevivalAffixes = all.Where(item => item.Type == "复苏词缀").ToList();
        SpecialRandomAffixes = all.Where(item => item.Type == "特殊随机词缀").ToList();
        Groups = MemoryRevivalAffixGroup.BuildGroups(all);

        _byId = new Dictionary<string, MemoryRevivalAffixDefinition>(StringComparer.Ordinal);
        foreach (MemoryRevivalAffixDefinition item in all)
        {
            if (!_byId.TryAdd(item.Id, item))
            {
                throw new ArgumentException($"追忆复苏词缀 id 重复：{item.Id}", nameof(all));
            }
        }
    }

    public static MemoryRevivalDatabase Default => LazyDefault.Value;

    public IReadOnlyList<MemoryRevivalAffixDefinition> All { get; }

    /// <summary>复苏词缀（36 条）。</summary>
    public IReadOnlyList<MemoryRevivalAffixDefinition> RevivalAffixes { get; }

    /// <summary>特殊随机词缀（47 条）。</summary>
    public IReadOnlyList<MemoryRevivalAffixDefinition> SpecialRandomAffixes { get; }

    /// <summary>
    /// 合并同类不同 T 阶后的词缀组（供角色页复苏词缀选择器使用，参考装备词缀族）：
    /// 60 组 = 复苏词缀 13 组（10 组 T1~T3 + 本源 / 奋进 / 守己基础特性槽位 3 组 T1~T2）+ 特殊随机词缀 47 组（单档 T0）。
    /// </summary>
    public IReadOnlyList<MemoryRevivalAffixGroup> Groups { get; }

    /// <summary>
    /// 取指定英雄与基础特性可选的复苏词缀组（英雄限定词条仅对对应英雄 / 基础特性可用；同组各档位限定一致）。
    /// <paramref name="heroName"/> 为空时返回全部组。
    /// </summary>
    public IReadOnlyList<MemoryRevivalAffixGroup> GroupsForHero(string? heroName, string? baseTraitName)
        => string.IsNullOrEmpty(heroName)
            ? Groups
            : Groups.Where(g => MemoryRevivalRules.IsUsableBy(g.BestTier, heroName, baseTraitName)).ToList();

    /// <summary>帮助手册各标签页正文。</summary>
    public IReadOnlyList<HelpTextSection> HelpTexts { get; }

    public int Count => All.Count;

    public string Source { get; }

    public string FetchedAt { get; }

    public string Note { get; }

    /// <summary>只作用于英雄追忆，最多只生效一条。</summary>
    public string ScopeAndLimitNote => MemoryRevivalRules.ScopeAndLimitNote;

    /// <summary>按 modifier-id 查找；不存在返回 <c>null</c>。</summary>
    public MemoryRevivalAffixDefinition? Find(string id)
        => _byId.TryGetValue(id, out MemoryRevivalAffixDefinition? definition) ? definition : null;

    /// <summary>帮助手册的一个标签页文本。</summary>
    public sealed record HelpTextSection(string Title, IReadOnlyList<string> Lines);

    private static MemoryRevivalDatabase FromJson(string json)
    {
        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Affixes is null)
        {
            throw new InvalidDataException("追忆复苏数据缺少 affixes 字段");
        }

        var items = payload.Affixes
            .Select(a => new MemoryRevivalAffixDefinition(
                a.Id ?? string.Empty,
                a.Tier,
                a.Type ?? string.Empty,
                a.Source ?? string.Empty,
                a.Lines ?? new List<string>()))
            .ToList();

        var helps = (payload.HelpTexts ?? new List<HelpTextDto>())
            .Select(h => new HelpTextSection(h.Title ?? string.Empty, h.Lines ?? new List<string>()))
            .ToList();

        return new MemoryRevivalDatabase(
            items,
            helps,
            payload.Source ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    private static MemoryRevivalDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(MemoryRevivalDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException("缺少内嵌追忆复苏数据资源：" + EmbeddedResourceName);
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<HelpTextDto>? HelpTexts { get; set; }

        public List<AffixDto>? Affixes { get; set; }
    }

    private sealed class HelpTextDto
    {
        public string? Title { get; set; }

        public List<string>? Lines { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }

        public int? Tier { get; set; }

        public string? Type { get; set; }

        public string? Source { get; set; }

        public List<string>? Lines { get; set; }
    }
}
