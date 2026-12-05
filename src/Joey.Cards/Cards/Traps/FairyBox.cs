namespace Joey.Cards;

// "Each time a monster on your opponent's side of the field attacks, toss a coin and call Heads or Tails. If you call
// it right, the attacking monster's ATK becomes 0 only during the Battle Phase. Pay 500 Life Points during each of
// your Standby Phases. If you cannot, this card is destroyed."
// Native 0058DA80 with availability 00582BF0: answers an attack declaration (event 0x480) by an opponent's monster;
// the controller calls (dlg 0x38, the CPU at random), the coin lands (bank 0xE0) and a right call sets the
// attacker's ATK to 0 (005747E0 mode 6). The upkeep is paid as for Mirror Wall.
[CardId(1424)]
public sealed class FairyBox : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.AttackDeclared || e.Side == ctx.Owner || e.Monster is not { } attacker) yield break;
        var coin = ctx.CallCoinToss();
        yield return coin;
        var now = ctx.Board.Monsters.FirstOrDefault(monster => monster.Side == attacker.Side && monster.Slot == attacker.Slot);
        if (coin.CalledRight && now is { Attack: > 0 }) yield return ctx.ChangeStats(now, -now.Attack);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 500 ? ctx.LoseLifePoints(500) : ctx.Destroy(self);
    }
}
