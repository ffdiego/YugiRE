namespace Joey.Cards;

// "Decrease the ATK of all your opponent's attacking monsters by half. You must pay 2000 Life Points
// during each of your Standby Phases. If you cannot, this card is destroyed."
// Native 0058D860: while face-up, each opponent monster that declares an attack is linked to it once;
// 0056DD30 halves ATK once per link, after every other change, and the link lasts while Mirror Wall
// stays on the field (not only during that battle). Hypothesis: activated in answer to an attack, it
// also links that attacker. The Standby payment follows Messenger of Peace: paid when possible.
[CardId(1099)]
public sealed class MirrorWall : AttackResponseTrap
{
    public override bool HalvesOpponentAttackers => true;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.HalveAttack(attack.Attacker);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 2000 ? ctx.LoseLifePoints(2000) : ctx.Destroy(self);
    }
}
