using Joey.Cards;

namespace Joey.Core;

/// <summary>
/// Text-backed playable Field Spells for the C# sandbox, not full native parity.
/// Sogen's +200/+200 for Warrior (type 15) was also observed in native 0x31.
/// Beast-Warrior (type 12) and the remaining P036 rules follow card text.
/// </summary>
public static class FieldSpellRules
{
    public const ushort SogenId = 332;

    // The rules are the Field Spell classes in Joey.Cards (Cards/Fields); this adapter keeps the
    // old entry points for the activation path and its checks.
    public static bool Supports(ushort resourceId) => CardRegistry.For(resourceId) is FieldSpell;

    /// <summary>A face-up monster's contribution from a Field Spell, by live type, attribute and position.</summary>
    public static NativeAiAttributeDelta Bonus(ushort resourceId,
        int monsterClassCode, byte attributeCode = 0, bool defensePosition = false)
    {
        if (monsterClassCode is < 1 or > 20 || CardRegistry.For(resourceId) is not FieldSpell field) return default;
        var monster = new CardInfo(0, "", IsMonster: true, 0, 0, 0, (CardAttribute)attributeCode) { MonsterType = monsterClassCode };
        var (attack, defense) = field.BonusFor(monster, defensePosition);
        return new(attack, defense);
    }

    public static string EffectSummary(ushort resourceId) => resourceId switch
    {
        329 => "Forest boosts Insect, Beast, Beast-Warrior and Plant by 200 ATK/DEF.",
        330 => "Wasteland boosts Dinosaur, Zombie and Rock by 200 ATK/DEF.",
        331 => "Mountain boosts Dragon, Winged Beast and Thunder by 200 ATK/DEF.",
        332 => "Sogen boosts Warrior and Beast-Warrior by 200 ATK/DEF.",
        333 => "Umi boosts Fish, Sea Serpent, Thunder and Aqua; weakens Machine and Pyro.",
        334 => "Yami boosts Fiend and Spellcaster; weakens Fairy.",
        1069 => "Chorus of Sanctuary gives Defense Position monsters 500 DEF.",
        FusionRules.FusionGate => "Either player can use Fusion Gate during their Main Phase.",
        1125 => "EARTH monsters gain 500 ATK and lose 400 DEF.",
        1126 => "WATER monsters gain 500 ATK and lose 400 DEF.",
        1127 => "FIRE monsters gain 500 ATK and lose 400 DEF.",
        1128 => "WIND monsters gain 500 ATK and lose 400 DEF.",
        1129 => "LIGHT monsters gain 500 ATK and lose 400 DEF.",
        1130 => "DARK monsters gain 500 ATK and lose 400 DEF.",
        _ => "This Field Spell is not yet implemented."
    };
}
