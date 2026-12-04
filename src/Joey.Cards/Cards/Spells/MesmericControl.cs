namespace Joey.Cards;

// "When this card is played your opponent cannot change the position of monsters during his/her next turn."
// Native 00588380 calls 00579790 on the opponent's side with flags 3 (bit 4 when it is not the active player's
// turn). Here the lock blocks every manual position change of that side, Flip Summons included, through their
// next turn, like the existing per-monster position lock; whether the native flag stops Flip Summons is inferred.
[CardId(970)]
public sealed class MesmericControl : SpellCard
{
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LockPositionsThroughNextTurn(ctx.Opponent);
    }
}
