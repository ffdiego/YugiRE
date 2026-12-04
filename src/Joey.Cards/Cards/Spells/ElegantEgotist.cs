namespace Joey.Cards;

// "When there are 1 or more "Harpie Lady" cards on the field, you can Special Summon 1 "Harpie Lady" or
// "Harpie Lady Sisters" card from your hand or your Deck."
// Availability 0057F640: Special Summons allowed, a free Monster Zone, and Harpie Lady (0x3D) or Cyber Harpie
// (0x4E1, "treated as Harpie Lady") on the field. The primary 005846B0 asks hand or Deck, then the card; the CPU
// takes Harpie Lady Sisters (0x3E) first, then Cyber Harpie, then Harpie Lady. Here the hand is offered first
// (the pick may be skipped when the Deck also has one) and then the Deck; the native hand/Deck menu is not drawn.
[CardId(317)]
public sealed class ElegantEgotist : SpellCard
{
    private const ushort HarpieLady = 61, HarpieLadySisters = 62, CyberHarpie = 1249;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 &&
        ctx.Board.Monsters.Any(monster => !monster.FaceDown && monster.Card.Id is HarpieLady or CyberHarpie) &&
        (ctx.Board.HandHas(ctx.Owner, Summonable) || ctx.Board.DeckHas(ctx.Owner, Summonable));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        bool inDeck = ctx.Board.DeckHas(ctx.Owner, Summonable);
        if (ctx.Board.HandHas(ctx.Owner, Summonable))
        {
            var fromHand = ctx.ChooseFromHand(Summonable, min: inDeck ? 0 : 1, max: 1, Preference);
            yield return fromHand;
            if (fromHand.Chosen.Count > 0)
            {
                yield return ctx.SpecialSummonAskingPosition(fromHand.Chosen[0]);
                yield break;
            }
        }
        if (!inDeck) yield break;
        var fromDeck = ctx.ChooseFromDeck(Summonable, min: 1, max: 1, Preference);
        yield return fromDeck;
        foreach (var card in fromDeck.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
    }

    private static bool Summonable(CardInfo card) => card.Id is HarpieLady or HarpieLadySisters or CyberHarpie;

    private static int Preference(CardInfo card) => card.Id switch
    {
        HarpieLadySisters => 3, CyberHarpie => 2, _ => 1,
    };
}
