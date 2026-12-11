namespace Joey.Cards;

// "Discard 2 cards from your hand. Select 1 face-up monster and flip it face-down, but do not change its battle
// position."
// Native 00581480 (2 other cards in hand), 0057D7C0 (the 2 discards, a cost), 0057AF30 (a face-up monster that is
// not a token) and 00589B70 (turned face-down in place). Light of Intervention's block (0x47F) is not modelled.
[CardId(1072)]
public sealed class DarknessApproaches : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.Monsters.Any(Candidate) && ctx.Board.HandCount(ctx.Owner) - (ctx.SelfSpellTrap is null ? 1 : 0) >= 2;

    // Hide the opponent's strongest face-up monster when it beats ours.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(Candidate).Select(monster => monster.Attack).DefaultIfEmpty(0).Max() >
        ctx.Board.MonstersOf(ctx.Owner).Where(monster => !monster.FaceDown).Select(monster => monster.Attack).DefaultIfEmpty(0).Max();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var cost = ctx.ChooseDiscards(_ => true, min: 2, max: 2,
            card => card.IsMonster ? -card.Attack : -5000) with { ExcludeSource = true };
        yield return cost.OnActivation();
        foreach (var card in cost.Chosen) yield return ctx.Discard(card).OnActivation();
        var target = ctx.ChooseMonster(Candidate,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -1 - monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.TurnFaceDown(chosen);
    }

    private static bool Candidate(FieldMonster monster) => !monster.FaceDown && monster.Card.Id is < 0x780 or > 0x783;
}
