namespace Joey.Cards;

// Answers to the activation of a Spell Card: Counter Traps (Spell Speed 3) and Maryokutai.

// "Discard 1 card from your hand to the Graveyard to negate the activation of a Spell Card
// and destroy it."
[CardId(1029)]
public sealed class MagicJammer : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Card.IsSpell: true } && ctx.Board.HandCount(ctx.Owner) > 0;

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.PreviousLink?.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } spell) yield break;
        var cost = ctx.ChooseDiscards(card => true, min: 1, max: 1, card => card.IsMonster ? -card.Attack : -5000)
            .OnActivation();
        yield return cost;
        foreach (var card in cost.Chosen) yield return ctx.Discard(card).OnActivation();
        yield return ctx.NegateActivation(spell);
    }
}

// "Negates the activation of a Spell Card that designates 1 monster as a target and destroys
// the Spell Card."
[CardId(1531)]
public sealed class RiryokuField : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Card.IsSpell: true, TargetMonsters.Count: 1 };

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.PreviousLink?.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is { } spell) yield return ctx.NegateActivation(spell);
    }
}

// "You can activate this card when your opponent activates a Spell Card. If your opponent
// cannot immediately discard 1 Spell Card from his/her hand, negate the activation of the
// Spell Card and destroy it."
// The opponent may also choose not to discard (conservative reading of "cannot").
[CardId(1321)]
public sealed class MagicDrain : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Card.IsSpell: true } spell && spell.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } spell) yield break;
        var answer = ctx.ChooseFromHandOf(ctx.Opponent, card => card.IsSpell, min: 0, max: 1, card => 1);
        yield return answer;
        if (answer.Chosen.Count > 0) yield return ctx.Discard(answer.Chosen[0]);
        else yield return ctx.NegateActivation(spell);
    }
}

// "The effect of this card can only be applied during your opponent's turn. When your
// opponent activates a Spell Card, offer this face-up card as a Tribute to negate the
// activation of the Spell Card and destroy it."
[CardId(1525)]
public sealed class Maryokutai : EffectMonster
{
    public override bool QuickEffect => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.ActivePlayer == ctx.Opponent && ctx.SelfOnField is not null && ctx.CanTribute &&
        ctx.PreviousLink is { Card.IsSpell: true } spell && spell.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } spell || ctx.SelfOnField is not { } self) yield break;
        yield return ctx.Tribute(self).OnActivation();
        yield return ctx.NegateActivation(spell);
    }
}
