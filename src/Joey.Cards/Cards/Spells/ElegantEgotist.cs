namespace Joey.Cards;

// "When there are 1 or more "Harpie Lady" cards on the field, you can Special Summon 1 "Harpie Lady" or
// "Harpie Lady Sisters" card from your hand or your Deck."
// Availability 0057F640: Special Summons allowed, a free Monster Zone, and Harpie Lady (0x3D) or Cyber Harpie
// (0x4E1, "treated as Harpie Lady") on the field. The primary 005846B0 offers one list of hand and Deck
// candidates; the CPU takes Harpie Lady Sisters (0x3E) first, then Cyber Harpie, then Harpie Lady.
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
        // Native 005846B0: OK with dlg 0x19, one list of the hand's and the Deck's candidates (00599E30 case 0x13D,
        // list mode 6), then the position window.
        var pick = ctx.ChooseFromHand(Summonable, min: 1, max: 1, Preference) with
        {
            AlsoFromDeck = true,
            Prompt = "Select a monster from the list that you wish to @3Special-Summon@0 from your @2Deck@0 or your @2Hand@0."
        };
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
    }

    private static bool Summonable(CardInfo card) => card.Id is HarpieLady or HarpieLadySisters or CyberHarpie;

    private static int Preference(CardInfo card) => card.Id switch
    {
        HarpieLadySisters => 3, CyberHarpie => 2, _ => 1,
    };
}
