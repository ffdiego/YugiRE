namespace Joey.Cards;

// "You can activate this card when your monster is sent from the field to the Graveyard.
// Destroy 1 monster on the field."
[CardId(1301)]
public sealed class Michizure : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSentToGraveyard } && e.Side == ctx.Owner &&
        ctx.Board.Monsters.Count > 0;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        // The CPU destroys the strongest opposing monster, never its own if it can help it.
        var pick = ctx.ChooseMonster(_ => true,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -10000 - monster.Attack);
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.Destroy(target);
    }
}
