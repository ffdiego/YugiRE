namespace Joey.Cards;

// "FLIP: Each player selects a card from the other's hand and discards it. Any monster destroying this card
// during battle loses 500 points from its ATK and DEF."
// The FLIP's controller picks first, then the other player picks from the controller's hand.
[CardId(1256)]
public sealed class RigrasLeever : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        // The CPU discards the opposing card it fears most: its strongest monster, a Spell/Trap above all.
        int Prefer(CardInfo card) => card.IsMonster ? card.Attack : 2500;
        foreach (var (chooser, side) in new[] { (ctx.Owner, ctx.Opponent), (ctx.Opponent, ctx.Owner) })
        {
            var pick = new ChooseFromZone(chooser, side, CardZone.Hand, _ => true, 1, 1, Prefer);
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.Discard(card);
        }
    }

    public override (int Attack, int Defense) StatChangeForDestroyer => (-500, -500);
}
