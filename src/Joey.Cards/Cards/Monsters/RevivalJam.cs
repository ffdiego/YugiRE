namespace Joey.Cards;

// "When this card is sent to the Graveyard as a result of battle, you can Special Summon
// this card in face-up Defense Position at your next Standby Phase by paying 1000 Life
// Points. This must be declared when the monster is destroyed."
[CardId(1405)]
public sealed class RevivalJam : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (!ctx.DestroyedByBattle) yield break;
        // Declared when the monster is destroyed; the 1000 Life Points are asked for when the declaration resolves, after the
        // response window (chainlink replay: a Time Machine that returns it first makes it fizzle, and a declaration can end
        // with the player not paying, records 601-605).
        var declare = ctx.Confirm();
        yield return declare;
        if (declare.Accepted) yield return ctx.ReviveAtNextStandby() with { Cost = 1000 };
    }
}
