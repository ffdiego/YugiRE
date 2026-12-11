namespace Joey.Cards;

// "Return 1 Fusion Monster Card on the field to the Fusion Deck. In addition, if all the Fusion-Material monsters
// for the returned Fusion Monster Card are in your Graveyard, you can Special Summon them all to the field in
// face-up Attack or Defense Position."
// Either player's face-up Fusion Monster may be picked. The materials are asked for only when the Graveyard holds
// all of them and the zones suffice; the summoning player picks each position.
[CardId(1546)]
public sealed class DeFusion : SpellCard
{
    public override bool TargetsOneMonster => true;

    private static bool IsFusion(FieldMonster monster) => monster.Card.Kind == MonsterKind.Fusion && !monster.FaceDown;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Concat(ctx.Board.MonstersOf(ctx.Opponent)).Any(IsFusion);

    // The CPU undoes the opposing Fusion Monster that is strongest.
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(IsFusion);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(IsFusion, monster => monster.Side == ctx.Opponent ? monster.Attack : -monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } fusion) yield break;
        var recipe = fusion.Card.FusionMaterials;
        yield return ctx.ReturnToDeck(fusion);

        var graveyard = ctx.Board.GraveyardOf(ctx.Owner);
        var needs = recipe.GroupBy(id => id).Select(group => (Id: group.Key, Count: group.Count())).ToArray();
        int free = ctx.FreeMonsterZones + (fusion.Side == ctx.Owner ? 1 : 0);
        if (recipe.Count == 0 || free < recipe.Count || !ctx.CanSpecialSummon ||
            needs.Any(need => graveyard.Count(card => Matches(card, need.Id)) < need.Count))
            yield break;

        var ask = ctx.Confirm();
        yield return ask;
        if (!ask.Accepted) yield break;
        foreach (var (id, count) in needs)
        {
            var pick = ctx.ChooseFromGraveyard(card => Matches(card, id), min: count, max: count, card => card.Attack);
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card, toSide: ctx.Owner);
        }
    }

    // The alternate-art copy (+2000) is the same card.
    private static bool Matches(CardInfo card, ushort id) => card.IsMonster && (card.Id == id || card.Id == id + 2000);
}
