namespace Joey.Cards;

// "If the <stat> of a monster summoned by your opponent (excluding Special Summon) is <limit>,
// the monster is destroyed." Normal and Flip Summons; the value read is the monster's current one.
public abstract class SummonTrapHole(Func<FieldMonster, bool> destroys) : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSummoned, SpecialSummon: false, Monster: { } monster } &&
        e.Side == ctx.Opponent && destroys(monster);

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        yield return ctx.Destroy(e.Monster!);
    }
}

// "... ATK ... is 1000 points or more ..."
[CardId(1002)] public sealed class TrapHole() : SummonTrapHole(monster => monster.Attack >= 1000);

// "... ATK ... is 500 points or less ..."
[CardId(681)] public sealed class Eatgaboon() : SummonTrapHole(monster => monster.Attack <= 500);

// "... DEF ... is 500 points or less ..."
[CardId(680)] public sealed class HouseOfAdhesiveTape() : SummonTrapHole(monster => monster.Defense <= 500);
