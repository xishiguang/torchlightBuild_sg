using System.Text.Json;

namespace TorchlightBuild.Core.Equipment;

/// <summary>一条腰带调香词缀（来自 tlidb Blending_Rituals / 调香秘仪）。</summary>
public sealed class BlendingRitualAffixDefinition
{
    public BlendingRitualAffixDefinition(string id, string modifierId, string text, string type)
    {
        Id = id;
        ModifierId = modifierId;
        Text = text;
        Type = type;
    }

    public string Id { get; }
    public string ModifierId { get; }
    public string Text { get; }
    public string Type { get; }
    public override string ToString() => $"{Type} · {Text.Replace('\n', ' ')}";
}

/// <summary>腰带调香词缀库（97 条：中型天赋 / 核心天赋 / 异香天赋）。</summary>
public sealed class BlendingRitualsDatabase
{
    private static readonly Lazy<BlendingRitualsDatabase> LazyDefault = new(LoadEmbedded, isThreadSafe: true);
    private readonly Dictionary<string, BlendingRitualAffixDefinition> _byId;
    private readonly Dictionary<string, BlendingRitualAffixDefinition> _byModifierId;

    private BlendingRitualsDatabase(IReadOnlyList<BlendingRitualAffixDefinition> affixes, string source, string fetchedAt)
    {
        Affixes = affixes;
        Source = source;
        FetchedAt = fetchedAt;
        _byId = affixes.ToDictionary(a => a.Id, StringComparer.Ordinal);
        _byModifierId = affixes.ToDictionary(a => a.ModifierId, StringComparer.Ordinal);
    }

    public static BlendingRitualsDatabase Default => LazyDefault.Value;
    public IReadOnlyList<BlendingRitualAffixDefinition> Affixes { get; }
    public string Source { get; }
    public string FetchedAt { get; }
    public BlendingRitualAffixDefinition? Find(string? id) => !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out var a) ? a : null;
    public BlendingRitualAffixDefinition? FindByModifierId(string? modifierId) => !string.IsNullOrEmpty(modifierId) && _byModifierId.TryGetValue(modifierId, out var a) ? a : null;

    private static BlendingRitualsDatabase LoadEmbedded()
    {
        using Stream stream = typeof(BlendingRitualsDatabase).Assembly.GetManifestResourceStream("TorchlightBuild.Core.Data.blending_rituals.json")
            ?? throw new InvalidDataException("缺少内嵌资源 Data/blending_rituals.json。");
        PayloadDto payload = JsonSerializer.Deserialize<PayloadDto>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Data/blending_rituals.json 解析失败。");
        var list = new List<BlendingRitualAffixDefinition>();
        foreach (AffixDto dto in payload.Affixes ?? new List<AffixDto>())
        {
            if (string.IsNullOrWhiteSpace(dto.Id) || string.IsNullOrWhiteSpace(dto.ModifierId) || string.IsNullOrWhiteSpace(dto.Text)) continue;
            list.Add(new BlendingRitualAffixDefinition(dto.Id, dto.ModifierId, dto.Text, dto.Type ?? string.Empty));
        }
        if (list.Count == 0) throw new InvalidDataException("Data/blending_rituals.json 没有词缀。");
        return new BlendingRitualsDatabase(list, payload.Source ?? string.Empty, payload.FetchedAt ?? string.Empty);
    }

    private sealed class PayloadDto
    {
        public string? Source { get; set; }
        public string? FetchedAt { get; set; }
        public List<AffixDto>? Affixes { get; set; }
    }

    private sealed class AffixDto
    {
        public string? Id { get; set; }
        public string? ModifierId { get; set; }
        public string? Text { get; set; }
        public string? Type { get; set; }
    }
}
