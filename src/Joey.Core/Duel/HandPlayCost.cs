using Joey.Cards;

namespace Joey.Core;

// Chain Energy (FieldRule.HandPlaysCostLifePoints). Native: 005699C0(0x436) counts the face-up, non-negated copies on
// both sides; 0059D040 pays 500 per copy (record 043, a cost) when a card leaves the hand for the field: Spell/Trap
// activation or Set (005796C0 via 0059FD60), Normal Summon or Set (005AD740) and Special Summon from the hand (005ADBF0).
// The gates 00570A10 (monsters) and 0057EAC0 (Spells/Traps, plus their own cost) allow the play only while the cost is
// below the player's Life Points.
public sealed partial class Duel
{
    private const int HandPlayCostPerCopy = 500;

    /// <summary>Life Points a card played or Set from the hand costs now.</summary>
    public int HandPlayCost => HandPlayCostPerCopy * ActiveFieldRules().Count(rule => rule.Rule == FieldRule.HandPlaysCostLifePoints);

    /// <summary>Whether <paramref name="side"/> may play a card from the hand under Chain Energy.</summary>
    internal bool HandPlayAffordable(int side) => HandPlayCost is var cost && (cost == 0 || cost < Life[side]);

    private IEnumerable<DuelCommand> HandPlayCostPrelude(DuelCommand command, ActionOrigin origin) =>
        command is PrepareFusionSummonCommand { Request.FromSet: false } fusion
            ? HandPlayCostFor(fusion.Request.Owner)
            : HandPlaySource(command) is { Zone: DuelZone.Hand } source ? HandPlayCostFor(source.Side) : [];

    private IEnumerable<DuelCommand> HandPlayCostFor(int side) =>
        HandPlayCost is > 0 and var cost ? [new DamageCommand(side, cost) { Paid = true }] : [];

    internal IEnumerable<DuelCommand> HandPlayCostBefore(CardTarget source) =>
        source.Zone == DuelZone.Hand ? HandPlayCostFor(source.Side) : [];

    // The intents that play a card from the hand (the gate 00570A10 / 0057EAC0).
    private bool PlaysFromHand(DuelIntent intent) => intent switch
    {
        NormalPlacementIntent or SpellTrapSetIntent or RaigekiFromHandIntent => true,
        ActivationIntent i => !i.FromSet,
        BeginFusionSelectionIntent i => i.Zone == DuelZone.Hand,
        FieldSpellActivationIntent i => i.Zone == DuelZone.Hand,
        EquipmentAtIntent i => i.SourceZone == DuelZone.Hand,
        ZoneSpellIntent i => i.SourceZone == DuelZone.Hand,
        GraveyardBanishSummonIntent i => i.Source.Zone == DuelZone.Hand,
        RitualSummonIntent i => i.Spell.Zone == DuelZone.Hand,
        BeginRitualSummonIntent i => i.Spell.Zone == DuelZone.Hand,
        TargetedMonsterSpellIntent i => i.Source.Zone == DuelZone.Hand,
        PaidTargetedMonsterSpellIntent i => i.Source.Zone == DuelZone.Hand,
        TargetedSpellTrapIntent i => i.Source.Zone == DuelZone.Hand,
        EquipmentIntent i => i.Source.Zone == DuelZone.Hand,
        TemporaryStatModifierIntent i => i.Source.Zone == DuelZone.Hand,
        FinalDestinyIntent i => i.Source.Zone == DuelZone.Hand,
        _ => false,
    };

    // The commands that start playing a card from the hand.
    private static CardTarget? HandPlaySource(DuelCommand command) => command switch
    {
        ActivateCardCommand c => c.Source,
        PrepareNormalPlacementCommand c => c.Source,
        SetCommand c => c.Source,
        EquipCommand c => c.Source,
        BeginRitualSummonCommand c => c.Spell,
        PrepareRitualSummonCommand c => c.Spell,
        PrepareGraveyardBanishSummonCommand c => c.Source,
        ActivateTemporaryStatCommand c => c.Source,
        ActivateDrawSpellCommand c => c.Source,
        ActivateHandManipulationSpellCommand c => c.Source,
        ActivateDeckSearchSpellCommand c => c.Source,
        ActivateLifePointSpellCommand c => c.Source,
        ActivateTargetedSpellTrapCommand c => c.Source,
        ActivateSpellTrapWipeCommand c => c.Source,
        PrepareFieldSpellActivationCommand c => c.Source,
        ActivateContinuousSpellCommand c => c.Source,
        ActivateFinalDestinyCommand c => c.Source,
        ActivateMonsterWipeCommand c => c.Source,
        ActivateDiscardMonsterSpellCommand c => c.Source,
        ActivateConditionalMonsterSpellCommand c => c.Source,
        ActivateRaigekiCommand c => c.Source,
        _ => null,
    };
}
