using Joey.Cards;
using Joey.Core;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>Frame colour family of a printed card.</summary>
public enum CardFrame { Normal, Effect, Fusion, Ritual, Token, Spell, Trap }

/// <summary>
/// Everything a card face prints, decoded from the local DAT only: name, description,
/// level, ATK/DEF, class code (Type), Spell/Trap subtype (bits 17-19), Attribute (bits 29-31,
/// 00402650) and the monster subtype of the versioned docs/cards/monster-subtypes.json.
/// </summary>
public sealed record CardFaceModel(
    string Name,
    CardFrame Frame,
    CardAttribute Attribute,
    int Level,
    string? TypeLine,
    string Description,
    int Attack,
    int Defense,
    int SpellSubtype)
{
    public bool IsMonster => Frame is not (CardFrame.Spell or CardFrame.Trap);

    public static CardFaceModel From(Card card)
    {
        var frame = card.ClassCode switch
        {
            21 => CardFrame.Trap,
            22 => CardFrame.Spell,
            _ when card.Name.Contains("Token", StringComparison.OrdinalIgnoreCase) => CardFrame.Token,
            _ => MonsterSubtypeCatalog.Kind(card.Id) switch
            {
                MonsterKind.Effect => CardFrame.Effect,
                MonsterKind.Fusion => CardFrame.Fusion,
                MonsterKind.Ritual => CardFrame.Ritual,
                _ => CardFrame.Normal,
            },
        };
        bool monster = frame is not (CardFrame.Spell or CardFrame.Trap);
        return new(
            card.Name,
            frame,
            monster ? (CardAttribute)(card.Properties >> 29 & 7) : CardAttribute.None,
            monster ? card.Level : 0,
            monster ? TypeLineFor(card.ClassCode, frame) : null,
            card.Description.Replace("\r", "", StringComparison.Ordinal).Trim(),
            card.Attack,
            card.Defense,
            card.SpellSubtype);
    }

    /// <summary>"[Warrior]", "[Warrior/Effect]", "[Dragon/Fusion]": the Type name follows 0041B3E0.</summary>
    static string? TypeLineFor(int classCode, CardFrame frame)
    {
        if (NativeDetailPanel.TypeLine(classCode) is not string type) return null;
        string? suffix = frame switch
        {
            CardFrame.Effect => "Effect",
            CardFrame.Fusion => "Fusion",
            CardFrame.Ritual => "Ritual",
            _ => null,
        };
        return suffix is null ? type : $"{type[..^1]}/{suffix}]";
    }
}
