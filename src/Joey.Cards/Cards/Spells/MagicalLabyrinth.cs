namespace Joey.Cards;

// "Equip "Labyrinth Wall" with this card. If you offer "Labyrinth Wall" equipped with this card as a Tribute, you can
// Special Summon "Wall Shadow" from your Deck."
// The equip goes only on Labyrinth Wall (365). Activated again while face-up (native 00586500 with state 0x1000,
// availability 0057FB70): the equipped monster is its owner's and can be Tributed, a Monster Zone is free (or the
// Wall's own), Special Summons are allowed and Wall Shadow (0x170) is in the Deck; 00594780 Tributes the Wall and
// sends this card away, then Wall Shadow is Special Summoned with the position window.
[CardId(651)]
public sealed class MagicalLabyrinth : SpellCard
{
    private const ushort WallShadow = 368;

    public override bool ActivatesAgainWhileFaceUp => true;

    // The link is removed with the Wall, which sends this card to the Graveyard.
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfSpellTrap is { FaceDown: false } && ctx.LinkedMonster is { } wall && wall.Side == ctx.Owner &&
        ctx.CanTribute && ctx.CanSpecialSummon && ctx.Board.DeckHas(ctx.Owner, card => card.Id == WallShadow);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.LinkedMonster is not { } wall) yield break;
        yield return ctx.Tribute(wall).OnActivation();
        var shadow = ctx.ChooseFromDeck(card => card.Id == WallShadow, min: 1, max: 1, card => card.Attack);
        yield return shadow;
        foreach (var card in shadow.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
    }
}
