namespace Joey.Cards;

// "Toss a coin and call Heads or Tails. If you call it right, your opponent's monsters on the field
// are destroyed. If you call it wrong, your own monsters on the field are destroyed and you lose Life
// Points equal to half the total ATK of the destroyed monsters. This card can be used only during your
// own turn, once per turn."
// Native 0057F240 (available while the opponent has a monster) and 005835F0: the player calls (dlg
// 0x38, the CPU at random), the coin lands (bank 0xE0), then a right call destroys every opposing
// monster; a wrong one adds up the current ATK of every own monster, destroys them all (Time Wizard
// too) and takes half of it as damage (005784E0).
[CardId(15)]
public sealed class TimeWizard : EffectMonster
{
    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();

    // The CPU gambles when the opposing field is worth more than its own and it survives a loss.
    public override bool CpuWantsToActivate(EffectContext ctx)
    {
        int own = ctx.Board.MonstersOf(ctx.Owner).Sum(monster => monster.Attack);
        int opposing = ctx.Board.MonstersOf(ctx.Opponent).Sum(monster => monster.FaceDown ? 1500 : monster.Attack);
        return opposing > own && ctx.Board.LifePoints[ctx.Owner] > own / 2 + 1000;
    }

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var coin = ctx.CallCoinToss();
        yield return coin;
        if (coin.CalledRight)
        {
            foreach (var monster in ctx.Board.MonstersOf(ctx.Opponent).ToList()) yield return ctx.Destroy(monster);
            yield break;
        }
        var own = ctx.Board.MonstersOf(ctx.Owner).ToList();
        int total = own.Sum(monster => monster.Attack);
        foreach (var monster in own) yield return ctx.Destroy(monster);
        if (total / 2 > 0) yield return ctx.Damage(ctx.Owner, total / 2);
    }
}
