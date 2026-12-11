namespace Joey.Cards;

// "You can activate this card when a monster with an ATK of 2000 points or less is summoned
// (including Special Summon). This monster is not destroyed, but all Monster Cards of the
// same name in the summoning player's hand and Deck are destroyed. The summoning player's
// Deck is then shuffled."
// Native availability 00580450 / candidate 0057B010: a Normal, Flip or Special Summon event (kinds 5-7) of a face-up
// monster, not shielded (0056C510), with ATK <= 2000 (0056F690), on either side; the primary 0058CFD0 destroys the
// same-name cards of that monster's controller.
[CardId(969)]
public sealed class ChainDestruction : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, Monster: { FaceDown: false, Shielded: false, Attack: <= 2000 } };

    // Choice, not native: the CPU only thins the opponent's Deck.
    public override bool CpuWantsToRespond(EffectContext ctx, DuelEventView e) => e.Monster?.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        ushort id = e.Monster!.Card.Id;
        yield return ctx.DestroyInHandAndDeck(e.Monster.Side, card => card.Id == id);
    }
}
