namespace Joey.Cards;

/// <summary>
/// A Field Spell. Activated through the Field Spell Zone (not as a Normal Spell); while it is the
/// active face-up Field Spell, <see cref="BonusFor"/> is added to every face-up monster.
/// </summary>
public abstract class FieldSpell : CardBehavior
{
    /// <summary>ATK/DEF this field gives a face-up monster (its type and attribute come from the DAT).</summary>
    public virtual (int Attack, int Defense) BonusFor(CardInfo monster, bool inDefensePosition) => default;

    public sealed override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters,
        StatTarget monster, StatTarget? self) =>
        monster.Card.IsMonster && !monster.FaceDown ? BonusFor(monster.Card, monster.InDefensePosition) : default;
}

/// <summary>"Increases the ATK and DEF of [types] by 200 points" (and decreases others by 200).</summary>
public abstract class TypeField(int[] boost, int[] weaken) : FieldSpell
{
    public sealed override (int Attack, int Defense) BonusFor(CardInfo monster, bool inDefensePosition) =>
        boost.Contains(monster.MonsterType) ? (200, 200) : weaken.Contains(monster.MonsterType) ? (-200, -200) : default;
}

// Monster types (DAT class codes): Dragon=1, Zombie=2, Fiend=3, Pyro=4, Sea Serpent=5, Rock=6,
// Machine=7, Fish=8, Dinosaur=9, Insect=10, Beast=11, Beast-Warrior=12, Plant=13, Aqua=14,
// Warrior=15, Winged Beast=16, Fairy=17, Spellcaster=18, Thunder=19.
[CardId(329)] public sealed class Forest() : TypeField([10, 11, 12, 13], []);
[CardId(330)] public sealed class Wasteland() : TypeField([2, 6, 9], []);
[CardId(331)] public sealed class Mountain() : TypeField([1, 16, 19], []);
// Sogen's +200/+200 for Warrior was also observed in native 0x31.
[CardId(332)] public sealed class Sogen() : TypeField([12, 15], []);
[CardId(333)] public sealed class Umi() : TypeField([5, 8, 14, 19], [4, 7]);
[CardId(334)] public sealed class Yami() : TypeField([3, 18], [17]);

/// <summary>"Increases the ATK of all [attribute] monsters by 500 points and decreases their DEF by 400 points."</summary>
public abstract class AttributeField(CardAttribute attribute) : FieldSpell
{
    public sealed override (int Attack, int Defense) BonusFor(CardInfo monster, bool inDefensePosition) =>
        monster.Attribute == attribute ? (500, -400) : default;
}

[CardId(1125)] public sealed class GaiaPower() : AttributeField(CardAttribute.Earth);
[CardId(1126)] public sealed class Umiiruka() : AttributeField(CardAttribute.Water);
[CardId(1127)] public sealed class MoltenDestruction() : AttributeField(CardAttribute.Fire);
[CardId(1128)] public sealed class RisingAirCurrent() : AttributeField(CardAttribute.Wind);
[CardId(1129)] public sealed class LuminousSpark() : AttributeField(CardAttribute.Light);
[CardId(1130)] public sealed class MysticPlasmaZone() : AttributeField(CardAttribute.Dark);

// "Increases the DEF of all monsters in Defense Position by 500 points."
[CardId(1069)]
public sealed class ChorusOfSanctuary : FieldSpell
{
    public override (int Attack, int Defense) BonusFor(CardInfo monster, bool inDefensePosition) =>
        inDefensePosition ? (0, 500) : default;
}

// Fusion without Polymerization (the Fusion path reads this card; it adds no stats).
[CardId(1547)] public sealed class FusionGate : FieldSpell;
