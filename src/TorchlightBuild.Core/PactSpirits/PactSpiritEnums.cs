namespace TorchlightBuild.Core.PactSpirits;

/// <summary>契灵类型（tlidb 列表页类型标签；「掉落」为掉落契灵，其余为战斗契灵）。</summary>
public enum PactSpiritCategory
{
    Attack,
    Spell,
    Summon,
    Survival,
    Duration,
    Fire,
    Cold,
    Lightning,
    Erosion,
    Elixir,
    Drop,
}

/// <summary>契灵稀有度（魔法 / 稀有 / 传奇）。</summary>
public enum PactSpiritRarity
{
    Magic,
    Rare,
    Legendary,
}

/// <summary>契约板环位（内环 / 中环 / 外环）。</summary>
public enum PactBoardRing
{
    Inner,
    Middle,
    Outer,
}

/// <summary>契灵类型的显示名、数据键、顺序与判定。</summary>
public static class PactSpiritCategories
{
    /// <summary>全部类型，按 tlidb 列表顺序排列（掉落放在最后）。</summary>
    public static IReadOnlyList<PactSpiritCategory> All { get; } = new[]
    {
        PactSpiritCategory.Attack,
        PactSpiritCategory.Spell,
        PactSpiritCategory.Summon,
        PactSpiritCategory.Survival,
        PactSpiritCategory.Duration,
        PactSpiritCategory.Fire,
        PactSpiritCategory.Cold,
        PactSpiritCategory.Lightning,
        PactSpiritCategory.Erosion,
        PactSpiritCategory.Elixir,
        PactSpiritCategory.Drop,
    };

    /// <summary>战斗契灵的类型顺序（不含掉落）。</summary>
    public static IReadOnlyList<PactSpiritCategory> Battle { get; } = new[]
    {
        PactSpiritCategory.Attack,
        PactSpiritCategory.Spell,
        PactSpiritCategory.Summon,
        PactSpiritCategory.Survival,
        PactSpiritCategory.Duration,
        PactSpiritCategory.Fire,
        PactSpiritCategory.Cold,
        PactSpiritCategory.Lightning,
        PactSpiritCategory.Erosion,
        PactSpiritCategory.Elixir,
    };

    /// <summary>中文显示名。</summary>
    public static string DisplayName(this PactSpiritCategory category) => category switch
    {
        PactSpiritCategory.Attack => "攻击",
        PactSpiritCategory.Spell => "法术",
        PactSpiritCategory.Summon => "召唤",
        PactSpiritCategory.Survival => "生存",
        PactSpiritCategory.Duration => "持续",
        PactSpiritCategory.Fire => "火焰",
        PactSpiritCategory.Cold => "冰冷",
        PactSpiritCategory.Lightning => "闪电",
        PactSpiritCategory.Erosion => "腐蚀",
        PactSpiritCategory.Elixir => "灵药",
        PactSpiritCategory.Drop => "掉落",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的契灵类型。"),
    };

    /// <summary>数据文件中的稳定键。</summary>
    public static string Key(this PactSpiritCategory category) => category switch
    {
        PactSpiritCategory.Attack => "attack",
        PactSpiritCategory.Spell => "spell",
        PactSpiritCategory.Summon => "summon",
        PactSpiritCategory.Survival => "survival",
        PactSpiritCategory.Duration => "duration",
        PactSpiritCategory.Fire => "fire",
        PactSpiritCategory.Cold => "cold",
        PactSpiritCategory.Lightning => "lightning",
        PactSpiritCategory.Erosion => "erosion",
        PactSpiritCategory.Elixir => "elixir",
        PactSpiritCategory.Drop => "drop",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "未知的契灵类型。"),
    };

    /// <summary>是否掉落契灵（掉落契灵只作数据录入，不进入战斗契灵配置）。</summary>
    public static bool IsDrop(this PactSpiritCategory category) => category == PactSpiritCategory.Drop;

    /// <summary>按中文显示名或数据键解析；无法识别返回 false。</summary>
    public static bool TryParse(string? value, out PactSpiritCategory category)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            string trimmed = value.Trim();
            foreach (PactSpiritCategory candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal)
                    || string.Equals(candidate.Key(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    category = candidate;
                    return true;
                }
            }
        }

        category = default;
        return false;
    }
}

/// <summary>契灵稀有度的显示名、数据键与解析。</summary>
public static class PactSpiritRarities
{
    /// <summary>全部稀有度，由低到高：魔法 → 稀有 → 传奇。</summary>
    public static IReadOnlyList<PactSpiritRarity> All { get; } = new[]
    {
        PactSpiritRarity.Magic,
        PactSpiritRarity.Rare,
        PactSpiritRarity.Legendary,
    };

    /// <summary>中文显示名。</summary>
    public static string DisplayName(this PactSpiritRarity rarity) => rarity switch
    {
        PactSpiritRarity.Magic => "魔法",
        PactSpiritRarity.Rare => "稀有",
        PactSpiritRarity.Legendary => "传奇",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的契灵稀有度。"),
    };

    /// <summary>数据文件中的稳定键。</summary>
    public static string Key(this PactSpiritRarity rarity) => rarity switch
    {
        PactSpiritRarity.Magic => "magic",
        PactSpiritRarity.Rare => "rare",
        PactSpiritRarity.Legendary => "legendary",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "未知的契灵稀有度。"),
    };

    /// <summary>按中文显示名或数据键解析；无法识别返回 false。</summary>
    public static bool TryParse(string? value, out PactSpiritRarity rarity)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            string trimmed = value.Trim();
            foreach (PactSpiritRarity candidate in All)
            {
                if (string.Equals(candidate.DisplayName(), trimmed, StringComparison.Ordinal)
                    || string.Equals(candidate.Key(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    rarity = candidate;
                    return true;
                }
            }
        }

        rarity = default;
        return false;
    }
}
