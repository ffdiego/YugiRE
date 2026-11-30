namespace Joey.Cards;

// Token cards in the DAT (0x780-0x783).
internal static class Tokens
{
    public const ushort KuribohToken = 1921, SheepToken = 1922, SlimeToken = 1923;
}

// "When this card is activated, you cannot summon any monster in the same turn (including Flip Summon
// and Special Summon). Place 4 "Sheep Token" (Beast-Type/EARTH/1 Star/ATK 0/DEF 0) in Defense Position
// on the your side of the field. The tokens cannot be used as a Tribute for a Tribute Summon."
// Native 005821A0 (availability): nothing summoned by this side this turn, 4 free zones, Special
// Summons allowed. 0058E670 summons the 4 Sheep in Defense, then locks summons for the turn.
[CardId(1902)]
public sealed class Scapegoat : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        !ctx.SummonedThisTurn && ctx.CanSpecialSummon && ctx.FreeMonsterZones >= 4;

    // The CPU walls up when the opponent has a monster able to attack.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && !monster.InDefensePosition);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.SummonTokens(Tokens.SheepToken, count: 4);
        yield return ctx.LockSummonsThisTurn();
    }
}

// "When this card is activated, you cannot summon any monster in the same turn (including Flip Summon
// and Special Summon). You can Special Summon 1 "Dark Magician" from your Deck at the cost of half your
// Life Points." Inferred like Scapegoat: it needs no summon earlier in the turn, and the lock follows
// its own summon. The Life Points are paid only when a Dark Magician is summoned.
[CardId(1212)]
public sealed class DarkMagicCurtain : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        !ctx.SummonedThisTurn && ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0;

    // The Deck is hidden from card code, so the CPU does not gamble half its Life Points on it.
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromDeck(card => card.Name == "Dark Magician" && card.CanBeSpecialSummoned,
            min: 0, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen)
        {
            yield return ctx.LoseLifePoints(ctx.Board.LifePoints[ctx.Owner] / 2);
            yield return ctx.SpecialSummon(card);
            yield return ctx.ShuffleDeck(ctx.Owner);
        }
        yield return ctx.LockSummonsThisTurn();
    }
}

// "Offer 1 face-up "Kuriboh" as a Tribute. Place a "Kuriboh Token" (Fiend-Type/DARK/1 Star/ATK 300/
// DEF 200) in Defense Position on each open Monster Card Zone. These tokens cannot be used as Tribute
// Monsters." The Tribute is the cost; the zone it frees is filled too.
[CardId(1232)]
public sealed class Multiply : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.CanTribute && ctx.Board.MonstersOf(ctx.Owner).Any(IsKuriboh);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var tribute = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && IsKuriboh(monster), _ => 0).OnActivation();
        yield return tribute;
        if (tribute.Chosen is not { } kuriboh) yield break;
        yield return ctx.Tribute(kuriboh).OnActivation();
        yield return ctx.SummonTokens(Tokens.KuribohToken);
    }

    private static bool IsKuriboh(FieldMonster monster) => !monster.FaceDown && monster.Card.Name == "Kuriboh";
}

// "During each of your Standby Phases, Special Summon 1 "Slime Token" (face-up Attack Position/
// Aqua-Type/WATER/LEVEL 1/ATK 500/DEF 500) to your side of the field. As long as this card remains
// face-up on the field, you cannot Summon (including Flip Summon and Special Summon) any other monster."
[CardId(1426)]
public sealed class JamBreedingMachine : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The lock stops the CPU's own summons, so it plays it only with nothing else to summon.
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.HandCount(ctx.Owner) <= 1;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.CannotSummon, RuleScope.Controller)];

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Owner)
            yield return ctx.SummonTokens(Tokens.SlimeToken, count: 1, defense: false);
    }
}
