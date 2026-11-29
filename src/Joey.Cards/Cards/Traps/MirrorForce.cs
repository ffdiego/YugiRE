namespace Joey.Cards;

// "When an opponent's monster declares an attack: Destroy all your opponent's Attack Position monsters."
[CardId(1056)]
public sealed class MirrorForce : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(m => !m.FaceDown && !m.InDefensePosition).Select(ctx.Destroy);
}
