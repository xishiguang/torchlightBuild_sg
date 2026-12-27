namespace TorchlightBuild.Core.PactSpirits;

/// <summary>一条命运（Destiny）的定义。</summary>
public sealed class DestinyDefinition
{
    public DestinyDefinition(
        string id,
        string slug,
        string name,
        DestinyCategory category,
        string icon,
        string iconUrl,
        IReadOnlyList<string> effectLines,
        string footer,
        string sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("命运 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"命运 {id} 的名称不能为空。", nameof(name));
        }

        Id = id;
        Slug = slug ?? string.Empty;
        Name = name;
        Category = category;
        Icon = icon ?? string.Empty;
        IconUrl = iconUrl ?? string.Empty;
        EffectLines = effectLines ?? Array.Empty<string>();
        Footer = footer ?? string.Empty;
        SourceUrl = sourceUrl ?? string.Empty;
    }

    public string Id { get; }

    public string Slug { get; }

    public string Name { get; }

    public DestinyCategory Category { get; }

    public string CategoryName => Category.DisplayName();

    public string CategoryKey => Category.Key();

    public DestinySlotGroup SlotGroup => Category.SlotGroup();

    public bool IsDualKismet => Category == DestinyCategory.DualKismet;

    public bool IsUndetermined => Category == DestinyCategory.Undetermined;

    public string Icon { get; }

    public string IconUrl { get; }

    public bool HasIcon => !string.IsNullOrWhiteSpace(Icon);

    public IReadOnlyList<string> EffectLines { get; }

    public string EffectText => string.Join("\n", EffectLines);

    public string Footer { get; }

    public string SourceUrl { get; }

    public string SearchText =>
        string.Join(
            " ",
            new[]
            {
                Name,
                CategoryName,
                CategoryKey,
                EffectText,
                Footer,
                Id,
            });

    public override string ToString() => $"{Name}（{CategoryName}）";
}
