namespace Joey.Cards;

// "A monster equipped with this card increases its ATK by 1000 points and decreases its DEF by 1000
// points. Pay 1000 Life Points during each of your Standby Phases. If you cannot, this card is destroyed."
// The equipment itself (+1000/-1000) is the EquipmentEffects entry; this class adds the upkeep, paid
// when possible as for Mirror Wall and Messenger of Peace.
[CardId(1420)]
public sealed class MaskOfBrutality : CardBehavior
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 1000 ? ctx.LoseLifePoints(1000) : ctx.Destroy(self);
    }
}
