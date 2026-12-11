namespace Joey.Cards;

// "Discard 1 card from your hand to the Graveyard to destroy 1 Monster Card on the field
// (regardless of its position)."
// The discard (cost) and the monster are picked on activation.
[CardId(1023)]
public sealed class TributeToTheDoomed : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) =>
        // Besides this card when it is still in the hand, one card to discard.
        ctx.Board.Monsters.Count > 0 && ctx.Board.HandCount(ctx.Owner) - (ctx.SelfSpellTrap is null ? 1 : 0) >= 1;

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var cost = ctx.ChooseDiscards(card => true, min: 1, max: 1,
            card => card.IsMonster ? -card.Attack : -5000) with { ExcludeSource = true };
        yield return cost.OnActivation();
        foreach (var card in cost.Chosen) yield return ctx.Discard(card).OnActivation();
        var target = ctx.ChooseMonster(monster => true,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -1 - monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        // Native 00585C80: for this card the designated monster is first checked by 00583510 (Big Shield Gardna).
        var shield = ctx.SpellShield(chosen);
        yield return shield;
        if (!shield.Cancelled) yield return ctx.Destroy(chosen);
    }
}

// "You can activate this card when you have "Dark Magician" on your side of the field.
// Destroy 1 monster on your opponent's side of the field."
[CardId(1211)]
public sealed class ThousandKnives : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Any(monster => !monster.FaceDown && monster.Card.Name == "Dark Magician") &&
        ctx.Board.MonstersOf(ctx.Opponent).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent, monster => monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        // Native 00585C80: for this card the designated monster is first checked by 00583510 (Big Shield Gardna).
        var shield = ctx.SpellShield(chosen);
        yield return shield;
        if (!shield.Cancelled) yield return ctx.Destroy(chosen);
    }
}

// "Destroys 1 opponent's face-up monster with the lowest ATK."
// Not a target: the monster is found when the card resolves (the player picks among ties).
[CardId(1001)]
public sealed class Fissure : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var faceUp = ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown).ToList();
        if (faceUp.Count == 0) yield break;
        int lowest = faceUp.Min(monster => monster.Attack);
        var weakest = faceUp.Where(monster => monster.Attack == lowest).ToList();
        if (weakest.Count == 1)
        {
            yield return ctx.Destroy(weakest[0]);
            yield break;
        }
        // 005883C0: on a tie the human sees dlg 0x62 and clicks one of the tied monsters.
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && !monster.FaceDown && monster.Attack == lowest,
            monster => 1) with { Prompt = "Designate the opponent's monster card that you wish to destroy." };
        yield return pick;
        if (pick.Chosen is { } chosen) yield return ctx.Destroy(chosen);
    }
}
