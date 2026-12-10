namespace Joey.Cards;

// "Remove any number of cards in your Graveyard from play. Destroy 1 face-up monster on the
// field whose Level Stars are equal to the number of the cards you removed from play."
// Native 0057CE80 (RE/docs/evidence/v48-skull-lair.txt, v48-field-pick-cards.txt): flipped from Set with a
// target available (00583240 = 2), the human is asked 0x10E "Use the effect now?" (no: it just stays face-up);
// then OK 0xA4 and the own-Graveyard list (mode 0x23, up to 12), reopened without the text until some face-up
// monster's Level equals the count (0059DCA0); the picks are banished; 00591040 shows OK 0x6D and the human
// clicks a face-up monster of that Level (0057C1C0), which is destroyed. The CPU takes the highest count that
// matches an opposing monster, else one of its own.
[CardId(1532)]
public sealed class SkullLair : TrapCard
{
    private const int MaxCount = 12;

    // A Continuous Trap: it stays face-up and its effect can be used again.
    public override bool ActivatesAgainWhileFaceUp => true;

    // A Set Skull Lair can always be flipped (00583240 = 3); face-up, it needs a target.
    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfSpellTrap is { FaceDown: true } || HasTarget(ctx);

    public override bool CpuWantsToActivate(EffectContext ctx) => HasTarget(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (!HasTarget(ctx)) yield break;
        if (!ctx.ActivatedWhileFaceUp)
        {
            var use = new Confirm(ctx.Owner) { Question = "Use the effect now?" };
            yield return use;
            if (!use.Accepted) yield break;
        }

        int max = Math.Min(MaxCount, ctx.Board.GraveyardOf(ctx.Owner).Count);
        int cpuCount = Enumerable.Range(1, max).Reverse()
            .Where(count => Matching(ctx, count).Any(monster => monster.Side == ctx.Opponent))
            .Concat(Enumerable.Range(1, max).Reverse().Where(count => Matching(ctx, count).Any()))
            .First();
        string prompt = "Select the number of monsters to remove from the graveyard.";
        ChooseFromZone cost;
        while (true)
        {
            cost = ctx.ChooseFromGraveyard(_ => true, min: 1, max: max,
                card => card.IsMonster ? -card.Attack : 10000) with { Prompt = prompt, CpuCount = cpuCount };
            yield return cost;
            if (cost.Chosen.Count == 0) yield break;
            if (Matching(ctx, cost.Chosen.Count).Any()) break;
            prompt = "";
        }

        int level = cost.Chosen.Count;
        foreach (var card in cost.Chosen) yield return ctx.Banish(card);
        var target = ctx.ChooseMonster(monster => !monster.FaceDown && monster.Card.Level == level,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -10000) with
            { Prompt = "Designate a monster that you wish to destroy." };
        yield return target;
        if (target.Chosen is { } doomed) yield return ctx.Destroy(doomed);
    }

    private static IEnumerable<FieldMonster> Matching(EffectContext ctx, int count) =>
        ctx.Board.Monsters.Where(monster => !monster.FaceDown && monster.Card.Level == count);

    private static bool HasTarget(EffectContext ctx) =>
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) && ctx.Board.Monsters.Any(monster => !monster.FaceDown &&
            monster.Card.Level >= 1 && monster.Card.Level <= Math.Min(MaxCount, ctx.Board.GraveyardOf(ctx.Owner).Count));
}
