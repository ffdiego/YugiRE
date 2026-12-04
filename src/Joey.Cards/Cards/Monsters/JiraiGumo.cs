namespace Joey.Cards;

// "When you attack with this card, toss a coin and call it. If you call it right, attack normally. If you call it
// wrong, reduce your Life Points by half before attacking." No native callback is catalogued. The coin is called
// when the attack is declared (with the attack costs) and the attack goes on either way.
[CardId(366)]
public sealed class JiraiGumo : EffectMonster
{
    public override IEnumerable<EffectStep> OnDeclaringAttack(EffectContext ctx)
    {
        var call = ctx.CallCoinToss();
        yield return call;
        if (call.CalledRight) yield break;
        int life = ctx.Board.LifePoints[ctx.Owner];
        yield return ctx.LoseLifePoints(life - life / 2);
    }
}
