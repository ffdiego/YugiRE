namespace Joey.Cards;

// "When your opponent Sets a Monster Card in face-down Defense Position, change it to
// face-up Attack Position. If the Monster Card has a Flip Effect, it is not activated."
[CardId(1325)]
public sealed class ShadowOfEyes : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSet, Monster: not null } && e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        yield return ctx.FlipFaceUpAttack(e.Monster!);
    }
}
