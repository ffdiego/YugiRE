namespace Joey.Cards;

// "When this card is sent to the Graveyard as a result of battle, <bonus>. You can also take
// cards of the same name from your Deck and Special Summon them to the field in <position>.
// The Deck is then shuffled."
// The game asks "Do you wish to Special Summon ...?" before each copy (maintainer, 02/12/2026): a yes summons one copy, then it
// asks again while a copy and a free zone remain. With none to summon the game shows an OK-only notice, "There are no card to
// be added from your deck"; the App has no notice dialog yet, so that case just ends.
public abstract class SameNameRecruiter(bool faceDownDefense) : EffectMonster
{
    protected abstract EffectStep Bonus(EffectContext ctx);

    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From != CardZone.Field || !ctx.DestroyedByBattle) yield break;
        yield return Bonus(ctx);
        bool summonedAny = false;
        while (true)
        {
            var probe = new SummonSameNameFromDeck(ctx.Owner, ctx.Self.Id, faceDownDefense) { ProbeOnly = true };
            yield return probe;
            if (!probe.Available) break;
            var ask = ctx.Confirm();
            yield return ask;
            if (!ask.Accepted) break;
            var summon = new SummonSameNameFromDeck(ctx.Owner, ctx.Self.Id, faceDownDefense);
            yield return summon;
            if (!summon.Summoned) break;
            summonedAny = true;
        }
        if (summonedAny) yield return ctx.ShuffleDeck(ctx.Owner);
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
