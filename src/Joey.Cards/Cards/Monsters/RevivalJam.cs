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
        var pay = ctx.OfferToPayLifePoints(1000);
        yield return pay;
        if (pay.Accepted) yield return ctx.ReviveAtNextStandby() with { Cost = 1000 };
    }
}
