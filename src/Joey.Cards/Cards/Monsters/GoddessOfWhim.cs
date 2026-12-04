namespace Joey.Cards;

// "Toss a coin and call Heads or Tails. Call it right and this card's ATK will be doubled during this turn. Call it
// wrong and it will be halved during this turn."
// Native 00585540 (the call, then the coin) and 00580050 (available while its once-per-turn bit 9 is clear).
[CardId(428)]
public sealed class GoddessOfWhim : EffectMonster
{
    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) => ctx.SelfOnField is { FaceDown: false };

    // The CPU gambles before attacking.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.IsMainPhase1 && ctx.Board.Turn > 1 && ctx.SelfOnField is { InDefensePosition: false };

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var coin = ctx.CallCoinToss();
        yield return coin;
        if (ctx.SelfOnField is not { } self) yield break;
        yield return coin.CalledRight ? ctx.ChangeStats(self, self.Attack) : ctx.ChangeStats(self, -(self.Attack / 2));
    }
}
