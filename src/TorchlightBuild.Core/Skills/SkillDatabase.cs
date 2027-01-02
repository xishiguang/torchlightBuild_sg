using System.Reflection;
using System.Text.Json;

namespace TorchlightBuild.Core.Skills;

/// <summary>
/// 技能数据库：读取内嵌资源 <c>Data/skills.json</c>（由 <c>tools/fetch_tlidb_skills.py</c> 生成）。
/// 只读；提供全部技能、三个技能库（主动 / 辅助 / 被动）以及按 id / 标签查询。
/// <para>
/// 主动技能库 <see cref="ActiveSkills"/>：214 个（1 ~ 21 级）；辅助技能库 <see cref="SupportSkills"/>：468 个
/// （普通 155 + 华贵 148 + 崇高 165，1 ~ 40 级）；被动技能库 <see cref="PassiveSkills"/>：55 个（1 ~ 40 级）。
/// 每个技能都带类型标签（主动 / 辅助 / 被动）与页面原生标签；辅助另有 TLI 实测的兼容标签组。
/// </para>
/// </summary>
public sealed class SkillDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.skills.json";

    private static readonly Lazy<SkillDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, Skill> _byId;
    private readonly List<Skill> _active;
    private readonly List<Skill> _support;
    private readonly List<Skill> _passive;
    private readonly List<Skill> _activationMedium;

    private SkillDatabase(
        IReadOnlyList<Skill> skills,
        string activeSource,
        string supportSource,
        string passiveSource,
        string magnificentSource,
        string nobleSource,
        string activationMediumSource,
        string fetchedAt,
        string note)
    {
        AllSkills = skills;
        ActiveSource = activeSource;
        SupportSource = supportSource;
        PassiveSource = passiveSource;
        MagnificentSupportSource = magnificentSource;
        NobleSupportSource = nobleSource;
        ActivationMediumSource = activationMediumSource;
        FetchedAt = fetchedAt;
        Note = note;

        _byId = new Dictionary<string, Skill>(StringComparer.Ordinal);
        foreach (Skill skill in skills)
        {
            if (!_byId.TryAdd(skill.Id, skill))
            {
                throw new ArgumentException($"技能 id 重复：{skill.Id}", nameof(skills));
            }
        }

        _active = skills.Where(s => s.Kind == SkillKind.Active).ToList();
        _support = skills.Where(s => s.Kind == SkillKind.Support && s.SupportType != SkillSupportType.ActivationMedium).ToList();
        _passive = skills.Where(s => s.Kind == SkillKind.Passive).ToList();
        _activationMedium = skills.Where(s => s.SupportType == SkillSupportType.ActivationMedium).ToList();
    }

    /// <summary>默认数据库（加载程序集内嵌的 skills.json，只加载一次）。</summary>
    public static SkillDatabase Default => LazyDefault.Value;

    /// <summary>全部技能（主动 → 辅助 → 被动，各自保持 tlidb 列表页顺序）。</summary>
    public IReadOnlyList<Skill> AllSkills { get; }

    /// <summary>主动技能库（214 个，1 ~ 21 级，均带「主动」标签）。</summary>
    public IReadOnlyList<Skill> ActiveSkills => _active;

    /// <summary>辅助技能库（468 个 = 普通 155 + 华贵 148 + 崇高 165，1 ~ 40 级，均带「辅助」标签）。</summary>
    public IReadOnlyList<Skill> SupportSkills => _support;

    /// <summary>被动技能库（55 个，1 ~ 40 级，均带「被动」标签）。</summary>
    public IReadOnlyList<Skill> PassiveSkills => _passive;

    /// <summary>触媒技能库（29 个，Tier 0~3 品质档位，均带「触媒 / 辅助」标签）。</summary>
    public IReadOnlyList<Skill> ActivationMediumSkills => _activationMedium;

    /// <summary>数据来源：主动技能列表页。</summary>
    public string ActiveSource { get; }

    /// <summary>数据来源：辅助技能列表页。</summary>
    public string SupportSource { get; }

    /// <summary>数据来源：被动技能列表页。</summary>
    public string PassiveSource { get; }

    /// <summary>数据来源：华贵辅助技能列表页。</summary>
    public string MagnificentSupportSource { get; }

    /// <summary>数据来源：崇高辅助技能列表页。</summary>
    public string NobleSupportSource { get; }

    /// <summary>数据来源：触媒技能列表页。</summary>
    public string ActivationMediumSource { get; }

    /// <summary>抓取日期（yyyy-MM-dd）。</summary>
    public string FetchedAt { get; }

    /// <summary>数据说明。</summary>
    public string Note { get; }

    /// <summary>全部技能数量。</summary>
    public int Count => AllSkills.Count;

    public int ActiveCount => _active.Count;

    public int SupportCount => _support.Count;

    public int PassiveCount => _passive.Count;

    public int ActivationMediumCount => _activationMedium.Count;

    /// <summary>按 id 查找技能（三类之间全局唯一）；找不到返回 null。</summary>
    public Skill? Find(string id) => id is not null && _byId.TryGetValue(id, out Skill? skill) ? skill : null;

    /// <summary>取某一大类的全部技能（主动 / 辅助 / 被动）。</summary>
    public IReadOnlyList<Skill> ByKind(SkillKind kind) => kind switch
    {
        SkillKind.Active => _active,
        SkillKind.Support => _support,
        SkillKind.Passive => _passive,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知技能类型。"),
    };

    /// <summary>按标签筛选全部技能（如「主动」「辅助」「被动」「法术」「召唤」「光环」），保持 主动 → 辅助 → 被动 的顺序。</summary>
    public IReadOnlyList<Skill> FindByTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return Array.Empty<Skill>();
        }

        return AllSkills.Where(s => s.HasTag(tag)).ToList();
    }

    /// <summary>从 JSON 文本构造数据库（便于测试与后续支持外部导入）。</summary>
    public static SkillDatabase FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        PayloadDto? payload = JsonSerializer.Deserialize<PayloadDto>(json, JsonOptions);
        if (payload?.Active is null || payload.Support is null || payload.Passive is null)
        {
            throw new InvalidDataException("技能数据格式不正确：必须同时包含 active / support / passive 三个数组。");
        }

        var skills = new List<Skill>(payload.Active.Count + payload.Support.Count + payload.Passive.Count + (payload.ActivationMedium?.Count ?? 0));
        skills.AddRange(BuildSkills(payload.Active, SkillKind.Active));
        skills.AddRange(BuildSkills(payload.Support, SkillKind.Support));
        skills.AddRange(BuildSkills(payload.Passive, SkillKind.Passive));
        if (payload.ActivationMedium is not null)
        {
            skills.AddRange(BuildSkills(payload.ActivationMedium, SkillKind.Support));
        }

        SourcesDto sources = payload.Sources ?? new SourcesDto();
        return new SkillDatabase(
            skills,
            sources.Active ?? string.Empty,
            sources.Support ?? string.Empty,
            sources.Passive ?? string.Empty,
            sources.Magnificent ?? string.Empty,
            sources.Noble ?? string.Empty,
            sources.ActivationMedium ?? string.Empty,
            payload.FetchedAt ?? string.Empty,
            payload.Note ?? string.Empty);
    }

    /// <summary>加载程序集内嵌的 skills.json。</summary>
    public static SkillDatabase LoadEmbedded()
    {
        Assembly assembly = typeof(SkillDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidDataException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/skills.json 标记为 EmbeddedResource。");
        }

        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    private static IEnumerable<Skill> BuildSkills(List<SkillDto> dtos, SkillKind expectedKind)
    {
        string expectedName = expectedKind.ToString();
        foreach (SkillDto dto in dtos)
        {
            if (dto is null)
            {
                throw new InvalidDataException("技能数据不能包含 null 条目。");
            }

            if (!string.IsNullOrWhiteSpace(dto.Kind) && !string.Equals(dto.Kind, expectedName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"技能 {dto.Id} 的 kind 为 {dto.Kind}，但出现在 {expectedName.ToLowerInvariant()} 数组中。");
            }

            var stats = new List<SkillStat>();
            if (dto.Stats is not null)
            {
                foreach (StatDto stat in dto.Stats)
                {
                    if (stat is not null)
                    {
                        stats.Add(new SkillStat(stat.Label ?? string.Empty, stat.Value ?? string.Empty));
                    }
                }
            }

            var levels = new List<SkillLevel>();
            if (dto.Levels is not null)
            {
                foreach (LevelDto level in dto.Levels)
                {
                    if (level is null)
                    {
                        throw new InvalidDataException($"技能 {dto.Id} 的等级数据不能包含 null 条目。");
                    }

                    levels.Add(new SkillLevel(level.Level, level.Text ?? string.Empty, level.DamageSummary));
                }
            }

            SkillSupportType supportType = Enum.TryParse(dto.SupportType, ignoreCase: true, out SkillSupportType parsedSupportType)
                ? parsedSupportType
                : SkillSupportType.Normal;
            IReadOnlyList<int>? gameTags = dto.GameTags;
            IReadOnlyList<IReadOnlyList<int>>? supportNeeds = dto.SupportNeeds?
                .Select(g => (IReadOnlyList<int>)(g ?? new List<int>()))
                .ToList();
            IReadOnlyList<IReadOnlyList<int>>? supportExcludes = dto.SupportExcludes?
                .Select(g => (IReadOnlyList<int>)(g ?? new List<int>()))
                .ToList();
            var tierTexts = new List<SkillTierText>();
            if (dto.TierTexts is not null)
            {
                foreach (TierTextDto tier in dto.TierTexts)
                {
                    if (tier is null || string.IsNullOrWhiteSpace(tier.Text))
                    {
                        continue;
                    }

                    tierTexts.Add(new SkillTierText(tier.Tier, tier.Text));
                }
            }

            yield return new Skill(
                dto.Id ?? string.Empty,
                dto.Name ?? string.Empty,
                expectedKind,
                dto.Tags ?? new List<string>(),
                dto.SimpleText ?? string.Empty,
                dto.DetailsText ?? string.Empty,
                dto.IconUrl ?? string.Empty,
                stats,
                levels,
                dto.WeaponRestriction ?? string.Empty,
                dto.MinionSkills,
                supportType,
                gameTags,
                supportNeeds,
                supportExcludes,
                dto.BoundSkillId ?? string.Empty,
                tierTexts);
        }
    }

    // ---------- JSON DTO（字段与 skills.json 的 camelCase 对应） ----------

    private sealed class PayloadDto
    {
        public SourcesDto? Sources { get; set; }

        public string? FetchedAt { get; set; }

        public string? Note { get; set; }

        public List<SkillDto>? Active { get; set; }

        public List<SkillDto>? Support { get; set; }

        public List<SkillDto>? Passive { get; set; }

        public List<SkillDto>? ActivationMedium { get; set; }
    }

    private sealed class SourcesDto
    {
        public string? Active { get; set; }

        public string? Support { get; set; }

        public string? Passive { get; set; }

        public string? Magnificent { get; set; }

        public string? Noble { get; set; }

        public string? ActivationMedium { get; set; }
    }

    private sealed class SkillDto
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Kind { get; set; }

        public string? IconUrl { get; set; }

        public List<string>? Tags { get; set; }

        public string? SimpleText { get; set; }

        public string? DetailsText { get; set; }

        public string? WeaponRestriction { get; set; }

        public List<string>? MinionSkills { get; set; }

        public string? SupportType { get; set; }

        public List<int>? GameTags { get; set; }

        public List<List<int>>? SupportNeeds { get; set; }

        public List<List<int>>? SupportExcludes { get; set; }

        public string? BoundSkillId { get; set; }

        public List<StatDto>? Stats { get; set; }

        public List<LevelDto>? Levels { get; set; }

        /// <summary>专属辅助（华贵 / 崇高）与触媒的 Tier 档位文本（tier 0 最好）。</summary>
        public List<TierTextDto>? TierTexts { get; set; }
    }

    private sealed class TierTextDto
    {
        public int Tier { get; set; }

        public string? Text { get; set; }
    }

    private sealed class StatDto
    {
        public string? Label { get; set; }

        public string? Value { get; set; }
    }

    private sealed class LevelDto
    {
        public int Level { get; set; }

        public string? Text { get; set; }

        public string? DamageSummary { get; set; }
    }
}
