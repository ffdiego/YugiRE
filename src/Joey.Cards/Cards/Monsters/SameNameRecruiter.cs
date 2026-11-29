namespace Joey.Cards;

// "When this card is sent to the Graveyard as a result of battle, <bonus>. You can also take
// cards of the same name from your Deck and Special Summon them to the field in <position>.
// The Deck is then shuffled."
public abstract class SameNameRecruiter(bool faceDownDefense) : EffectMonster
{
    protected abstract EffectStep Bonus(EffectContext ctx);

    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From != CardZone.Field || !ctx.DestroyedByBattle) yield break;
        yield return Bonus(ctx);
        if (ctx.FreeMonsterZones == 0) yield break;
        var copies = ctx.ChooseFromDeck(card => card.Id == ctx.Self.Id, min: 0,
            max: Math.Min(2, ctx.FreeMonsterZones), card => 1);
        yield return copies;
        foreach (var card in copies.Chosen) yield return ctx.SpecialSummon(card, faceDownDefense);
        if (copies.Chosen.Count > 0) yield return ctx.ShuffleDeck(ctx.Owner);
    }
}

// "...increase your Life Points by 1000 points ... in face-down Defense Position."
[CardId(1115)]
public sealed class NimbleMomonga() : SameNameRecruiter(faceDownDefense: true)
{
    protected override EffectStep Bonus(EffectContext ctx) => ctx.GainLifePoints(ctx.Owner, 1000);
}

// "...inflict 500 points of Direct Damage to your opponent's Life Points ... in face-up Attack Position."
[CardId(1114)]
public sealed class GiantGerm() : SameNameRecruiter(faceDownDefense: false)
{
    protected override EffectStep Bonus(EffectContext ctx) => ctx.Damage(ctx.Opponent, 500);
}
