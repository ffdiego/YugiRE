using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Joey.Cards;

namespace Joey.Core;

/// <summary>Monster subtype per resource ID, from the versioned docs/cards/monster-subtypes.json.</summary>
internal static class MonsterSubtypeCatalog
{
    private static readonly FrozenDictionary<ushort, MonsterKind> Kinds = Load();

    public static MonsterKind Kind(ushort resourceId) => Kinds.GetValueOrDefault(resourceId, MonsterKind.None);

    private static FrozenDictionary<ushort, MonsterKind> Load()
    {
        using var stream = typeof(MonsterSubtypeCatalog).Assembly.GetManifestResourceStream("Joey.Core.monster-subtypes.json")
            ?? throw new InvalidOperationException("The versioned monster subtype inventory is missing.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("subtypes").EnumerateObject().ToFrozenDictionary(
            property => ushort.Parse(property.Name, CultureInfo.InvariantCulture),
            property => Enum.Parse<MonsterKind>(property.Value.GetString()!));
    }
}

internal static class NormalMonsterCatalog
{
    public static bool Contains(ushort resourceId) => MonsterSubtypeCatalog.Kind(resourceId) == MonsterKind.Normal;
}
