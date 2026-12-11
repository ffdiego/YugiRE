namespace Joey.Cards;

/// <summary>Card-specific additive modifiers; state and link lifecycle belong to Core.
/// Null required type permits any face-up monster. A partial entry deliberately
/// models the additive portion only; the unimplemented rider is in the manifest.
/// OwnMonsterOnly: it equips only a monster on its controller's side. ExcludedType: it cannot equip a monster of
/// that Type. Hinders: a handicap for the equipped monster (the CPU equips an opposing one).
/// AttackPerStandby: added once per Standby Phase of the equipped monster's controller, counted on the link
/// by the card's class (Cards/Spells/EquipmentRiders.cs), so it ends when the card leaves.
/// MonsterAsEquip: a Monster Card its owner may activate from the hand as an Equip Spell (Cocoon of Evolution).
/// SetsOwnStats: the equipped monster's ATK/DEF become this card's printed ATK/DEF.
/// AttackOrDefense: only one of Attack/Defense applies, the option its class remembered (ChooseOption.Remember: 0 ATK, 1 DEF).</summary>
public readonly record struct EquipmentEffect(int Attack, int Defense,
    byte? RequiredType = null, bool HasPendingRider = false, bool OwnMonsterOnly = false,
    byte? ExcludedType = null, bool Hinders = false, int AttackPerStandby = 0, ushort? RequiredCard = null,
    bool MonsterAsEquip = false, bool SetsOwnStats = false, bool AttackOrDefense = false);

public static class EquipmentEffects
{
    public const ushort LightningBlade = 1422;

    public static EquipmentEffect? For(ushort id) => id switch
    {
        303 => new(1000, 0), // Axe of Despair
        1242 => new(-500, 0), // Beast of Gilfer from the Graveyard (Cards/Monsters/BeastOfGilfer.cs)
        1170 or 735 => new(0, 0), // Kiseitai, Blast Sphere on their attacker (Cards/Monsters/AttackerEquipMonsters.cs)
        71 => new(0, 0, RequiredCard: 277, MonsterAsEquip: true, SetsOwnStats: true), // Cocoon of Evolution on Petit Moth
        657 => new(300, 300), // Metalmorph (an Equip Trap linked by its class: Cards/Traps/Metalmorph.cs)
        650 => new(500, 0, OwnMonsterOnly: true), // Kunai with Chain (an Equip Trap linked by its class: Cards/Traps/KunaiWithChain.cs)
        310 => new(500, 0), // Black Pendant
        962 => new(700, 700, RequiredType: 7, AttackOrDefense: true), // 7 Completed (choice: Cards/Spells/SevenCompleted.cs)
        312 => new(0, 800), // Horn of Light
        313 => new(700, 700), // Horn of the Unicorn
        320 => new(700, 0), // Malevolent Nuzzler
        1042 => new(500, 500), // Sword of Deep-Seated
        1046 => new(0, 0, ExcludedType: 7, Hinders: true, AttackPerStandby: -300), // Germ Infection
        1060 => new(700, 0, AttackPerStandby: -200), // Stim-Pack
        1047 => new(0, 0, ExcludedType: 7, Hinders: true), // Paralyzing Potion (cannot attack: Cards/Spells/EquipmentRiders.cs)
        1058 => new(-500, -500, OwnMonsterOnly: true), // Ring of Magnetism (forced attacks: Cards/Spells/EquipmentRiders.cs)
        1182 => new(700, 0, RequiredType: 15), // Sword of Dragon's Soul (rider: Cards/Spells/SwordOfDragonsSoul.cs)
        1550 => new(500, 500, RequiredType: 15), // Dragonic Attack (treated as Dragon-Type: Cards/Spells/EquipmentRiders.cs)
        651 => new(0, 0, RequiredCard: 365), // Magical Labyrinth: only Labyrinth Wall (rider: Cards/Spells/MagicalLabyrinth.cs)
        1548 => new(0, 0), // Ekibyo Drakmord (Cards/Spells/EkibyoDrakmord.cs)
        1419 => new(0, 0), // Mask of the Accursed (cannot attack, upkeep damage: Cards/Spells/MaskOfTheAccursed.cs)
        1420 => new(1000, -1000), // Mask of Brutality (upkeep: Cards/Spells/MaskOfBrutality.cs)
        LightningBlade => new(800, 0, RequiredType: 15),
        _ => null
    };

    /// <summary>CPU estimate: the Equip Card helps the monster it equips (the type/attribute bonuses of the fixed table
    /// do); false for handicaps (Germ Infection, Ring of Magnetism, Mask of the Accursed, Ekibyo Drakmord).</summary>
    public static bool Helps(ushort id)
    {
        if (id is 1419 or 1548) return false;
        return For(id) is not { } effect || !(effect.Hinders || effect.Attack + effect.Defense < 0 || effect.AttackPerStandby < 0);
    }

    // One live Lightning Blade affects every face-up WATER monster.
    public static int GlobalAttackDelta(ushort sourceId, byte targetAttribute) =>
        sourceId == LightningBlade && targetAttribute == 3 ? -500 : 0;
}
