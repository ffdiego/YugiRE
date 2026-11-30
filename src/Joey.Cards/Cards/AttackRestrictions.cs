namespace Joey.Cards;

// "All monsters of Level 4 or higher cannot attack. Their positions may still be changed."
[CardId(1323)]
public sealed class GravityBind : TrapCard
{
    // The CPU binds when the opponent has a monster of Level 4 or higher.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && monster.Card.Level >= 4);

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => attacker.Card.Level >= 4;
}

// "Your opponent's Insect-Type monsters cannot attack as long as this card remains face-up on the field."
[CardId(1352)]
public sealed class InsectBarrier : SpellCard
{
    private const int Insect = 10;

    public override bool CanActivate(EffectContext ctx) => true;

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && monster.Card.MonsterType == Insect);

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) =>
        attacker.Side == ctx.Opponent && attacker.Card.MonsterType == Insect;
}

// "You must pay 100 Life Points at each of your Standby Phases. If you cannot pay, this card is
// destroyed. All monsters with an ATK of 1500 points or more cannot attack."
[CardId(1131)]
public sealed class MessengerOfPeace : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU plays it when the opponent's strongest attacker beats its own.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Strongest(ctx, ctx.Opponent) >= 1500 && Strongest(ctx, ctx.Opponent) > Strongest(ctx, ctx.Owner);

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => attacker.Attack >= 1500;

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfSpellTrap is not { } self) yield break;
        yield return ctx.Board.LifePoints[ctx.Owner] > 100 ? ctx.LoseLifePoints(100) : ctx.Destroy(self);
    }

    private static int Strongest(EffectContext ctx, int side) =>
        ctx.Board.MonstersOf(side).Where(monster => !monster.FaceDown).Select(monster => monster.Attack)
            .DefaultIfEmpty(0).Max();
}

// "All monsters on the field cannot attack in the same turn that they are summoned (includes Flip
// Summon and Special Summon)."
[CardId(1552)]
public sealed class VengefulBogSpirit : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU plays it while the opponent has fewer monsters ready to attack than it does.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Count() < ctx.Board.MonstersOf(ctx.Owner).Count();

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => attacker.SummonedThisTurn;
}
