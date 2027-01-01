using System.Text.Json;

namespace TorchlightBuild.Core.Summons;

/// <summary>召唤物逐级基础数值（来自 tlidb 技能页「Minion /60」页签的 skill_level 表）。</summary>
public sealed record SummonMinionLevel(int Level, double Hp, double Damage, double Armour);

/// <summary>召唤物的召唤物技能（如烈焰挥舞 / 烈焰飞旋），含页面静态数值（施法速度、伤害倍率等）。</summary>
public sealed record SummonMinionSkill(
    string Id,
    string Name,
    IReadOnlyList<string> Tags,
    double? CastSpeed,
    double? AttackSpeed,
    double? DamageMultiplier,
    double? Cooldown);

/// <summary>单个召唤物技能对应的召唤物基础数据（Data/summon_minions.json 的一条）。</summary>
public sealed class SummonMinionDefinition
{
    private readonly IReadOnlyDictionary<int, SummonMinionLevel> _levelMap;

    public SummonMinionDefinition(
        string skillId,
        string name,
        string sourceUrl,
        string fetchedAt,
        IReadOnlyList<string> damageTypes,
        IReadOnlyList<string> tags,
        int? maxCount,
        double? critValue,
        double? critDamage,
        IReadOnlyList<SummonMinionLevel> levels,
        IReadOnlyList<SummonMinionSkill> minionSkills)
    {
        SkillId = skillId;
        Name = name;
        SourceUrl = sourceUrl;
        FetchedAt = fetchedAt;
        DamageTypes = damageTypes;
        Tags = tags;
        MaxCount = maxCount;
        CritValue = critValue;
        CritDamage = critDamage;
        Levels = levels;
        MinionSkills = minionSkills;
        _levelMap = levels.ToDictionary(l => l.Level);
    }

    public string SkillId { get; }

    public string Name { get; }

    public string SourceUrl { get; }

    public string FetchedAt { get; }

    /// <summary>召唤物伤害元素（由技能标签推断，如 火焰 / 物理 / 闪电 / 冰冷 / 腐蚀）。</summary>
    public IReadOnlyList<string> DamageTypes { get; }

    public IReadOnlyList<string> Tags { get; }

    /// <summary>该技能最多召唤数量（来自技能描述「最多召唤 N 个召唤物」，未找到为 null）。</summary>
    public int? MaxCount { get; }

    /// <summary>召唤物暴击值（Minion 页签「暴击值」）。</summary>
    public double? CritValue { get; }

    /// <summary>召唤物暴击伤害（Minion 页签「暴击伤害」，默认 150 表示 150%）。</summary>
    public double? CritDamage { get; }

    public IReadOnlyList<SummonMinionLevel> Levels { get; }

    public IReadOnlyList<SummonMinionSkill> MinionSkills { get; }

    /// <summary>等待召唤的默认基础技能（MinionSkills 第一项；没有时为 null）。</summary>
    public SummonMinionSkill? PrimarySkill => MinionSkills.Count > 0 ? MinionSkills[0] : null;

    /// <summary>是否为魔灵（带「魔灵」标签的召唤物；只有魔灵拥有普通 / 强化 / 终极技能模式）。</summary>
    public bool IsMagus => Tags.Contains("魔灵", StringComparer.Ordinal);

    /// <summary>
    /// 按魔灵技能模式取对应技能：普通 → 「基础技能」（缺失时回退第一项）；强化 → 「强化技能」；终极 → 「终极技能」。
    /// 缺失时返回 null，由调用方回退基础技能。
    /// </summary>
    public SummonMinionSkill? FindSkill(Calculation.MagusSkillMode mode)
    {
        string tag = Calculation.MagusSkillModeRules.SkillTag(mode);
        SummonMinionSkill? found = MinionSkills.FirstOrDefault(s => s.Tags.Contains(tag, StringComparer.Ordinal));
        if (found is not null) return found;
        return mode == Calculation.MagusSkillMode.Normal ? PrimarySkill : null;
    }

    /// <summary>取指定技能等级对应的基础数值（等级超出表范围时夹到最近一级）。</summary>
    public SummonMinionLevel LevelAt(int level)
    {
        if (_levelMap.Count == 0)
        {
            return new SummonMinionLevel(level, 0, 0, 0);
        }

        if (_levelMap.TryGetValue(level, out SummonMinionLevel? exact))
        {
            return exact;
        }

        int clamped = Math.Clamp(level, Levels.Min(l => l.Level), Levels.Max(l => l.Level));
        return _levelMap[clamped];
    }

    /// <summary>指定等级的基础点伤（Minion 表 damage 列）。</summary>
    public double DamageAt(int level) => LevelAt(level).Damage;

    /// <summary>指定等级的生命（Minion 表 hp 列）。</summary>
    public double HpAt(int level) => LevelAt(level).Hp;

    /// <summary>指定等级的护甲（Minion 表 armour 列）。</summary>
    public double ArmourAt(int level) => LevelAt(level).Armour;
}

/// <summary>召唤物基础数据库（内嵌 Data/summon_minions.json，只读单例）。</summary>
public sealed class SummonMinionDatabase
{
    private const string EmbeddedResourceName = "TorchlightBuild.Core.Data.summon_minions.json";
    private static readonly Lazy<SummonMinionDatabase> LazyDefault = new(() => Load());

    private readonly Dictionary<string, SummonMinionDefinition> _bySkillId;

    public static SummonMinionDatabase Default => LazyDefault.Value;

    private SummonMinionDatabase(IReadOnlyList<SummonMinionDefinition> entries)
    {
        Entries = entries;
        _bySkillId = entries.ToDictionary(e => e.SkillId, StringComparer.Ordinal);
    }

    public IReadOnlyList<SummonMinionDefinition> Entries { get; }

    public SummonMinionDefinition? Find(string? skillId)
        => string.IsNullOrEmpty(skillId) ? null : _bySkillId.GetValueOrDefault(skillId);

    public bool TryGet(string? skillId, out SummonMinionDefinition definition)
    {
        if (!string.IsNullOrEmpty(skillId) && _bySkillId.TryGetValue(skillId, out SummonMinionDefinition? found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    private static SummonMinionDatabase Load()
    {
        var assembly = typeof(SummonMinionDatabase).Assembly;
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException(
                $"找不到内嵌资源 {EmbeddedResourceName}；请确认 TorchlightBuild.Core.csproj 已把 Data/summon_minions.json 标记为 EmbeddedResource。");
        }

        using var doc = JsonDocument.Parse(stream);
        var entries = new List<SummonMinionDefinition>();
        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            JsonElement value = prop.Value;
            var levels = new List<SummonMinionLevel>();
            if (value.TryGetProperty("levels", out JsonElement levelArr) && levelArr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement lv in levelArr.EnumerateArray())
                {
                    levels.Add(new SummonMinionLevel(
                        lv.GetProperty("level").GetInt32(),
                        ReadDouble(lv, "hp"),
                        ReadDouble(lv, "damage"),
                        ReadDouble(lv, "armour")));
                }
            }

            var minionSkills = new List<SummonMinionSkill>();
            if (value.TryGetProperty("minionSkills", out JsonElement skillArr) && skillArr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement sk in skillArr.EnumerateArray())
                {
                    minionSkills.Add(new SummonMinionSkill(
                        ReadString(sk, "id"),
                        ReadString(sk, "name"),
                        ReadStringArray(sk, "tags"),
                        ReadNullableDouble(sk, "castSpeed"),
                        ReadNullableDouble(sk, "attackSpeed"),
                        ReadNullableDouble(sk, "damageMultiplier"),
                        ReadNullableDouble(sk, "cooldown")));
                }
            }

            entries.Add(new SummonMinionDefinition(
                prop.Name,
                ReadString(value, "name"),
                ReadString(value, "sourceUrl"),
                ReadString(value, "fetchedAt"),
                ReadStringArray(value, "damageTypes"),
                ReadStringArray(value, "tags"),
                value.TryGetProperty("maxCount", out JsonElement maxCount) && maxCount.ValueKind == JsonValueKind.Number
                    ? maxCount.GetInt32()
                    : null,
                ReadNullableDouble(value, "critValue"),
                ReadNullableDouble(value, "critDamage"),
                levels,
                minionSkills));
        }

        return new SummonMinionDatabase(entries);
    }

    private static string ReadString(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static IReadOnlyList<string> ReadStringArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement v) || v.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        return v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString() ?? "").ToArray();
    }

    private static double ReadDouble(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

    private static double? ReadNullableDouble(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}
