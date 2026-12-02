namespace Joey.Cards;

// "The monster equipped with this card cannot attack. In addition, the player controlling the equipped
// monster must take damage of 500 Life Points during each of your Standby Phases."
// "Your" is the Equip Card's owner; the damage goes to whoever controls the equipped monster.
[CardId(1419)]
public sealed class MaskOfTheAccursed : CardBehavior
{
    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) =>
        ctx.LinkedMonster is { } equipped && equipped.Side == attacker.Side && equipped.Slot == attacker.Slot;

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.LinkedMonster is not { } equipped) yield break;
        yield return new LoseLifePoints(equipped.Side, 500);
    }
}
