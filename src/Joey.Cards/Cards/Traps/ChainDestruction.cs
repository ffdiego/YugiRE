namespace Joey.Cards;

// "You can activate this card when a monster with an ATK of 2000 points or less is summoned
// (including Special Summon). This monster is not destroyed, but all Monster Cards of the
// same name in the summoning player's hand and Deck are destroyed. The summoning player's
// Deck is then shuffled."
// Offered only for the opponent's summons (the CPU would otherwise thin its own Deck).
[CardId(969)]
public sealed class ChainDestruction : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, Monster: { Attack: <= 2000 } } && e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        ushort id = e.Monster!.Card.Id;
        yield return ctx.DestroyInHandAndDeck(e.Side, card => card.Id == id);
    }
}
