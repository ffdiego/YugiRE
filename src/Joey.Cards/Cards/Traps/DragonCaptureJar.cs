namespace Joey.Cards;

// "All Dragon-Type monsters on the field are switched to Defense Position and remain in this position as long as
// this card is active."
// Native 005849D0: every face-up Dragon in Attack Position, on both sides, is switched to Defense, one position change
// each; face-down monsters are left alone. While the Jar is face-up its controller-side position check (0056B5A0, the
// Jar counted by 005699C0(0x148)) refuses manual changes of a face-up Dragon (message 0x12). A Dragon that later
// arrives face-up in Attack Position (summon, Flip, change, control) is switched again by the Jar.
[CardId(328)]
public sealed class DragonCaptureJar : TrapCard
{
    private const int Dragon = 1;

    // The CPU springs it when the opponent shows more face-up Dragons in Attack Position than it does.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        AttackingDragons(ctx).Count(monster => monster.Side == ctx.Opponent) >
        AttackingDragons(ctx).Count(monster => monster.Side == ctx.Owner);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => SwitchDragons(ctx);

    public override bool HoldsPosition(EffectContext ctx, FieldMonster monster) => monster.Card.MonsterType == Dragon;

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e) =>
        e.Kind is DuelEventKind.MonsterSummoned or DuelEventKind.MonsterChangedToAttack or DuelEventKind.MonsterControlChanged
            ? SwitchDragons(ctx) : [];

    private static IEnumerable<EffectStep> SwitchDragons(EffectContext ctx) =>
        AttackingDragons(ctx).Select(monster => (EffectStep)ctx.ChangePosition(monster)).ToList();

    private static IEnumerable<FieldMonster> AttackingDragons(EffectContext ctx) =>
        ctx.Board.Monsters.Where(monster => !monster.FaceDown && !monster.InDefensePosition && monster.Card.MonsterType == Dragon);
}
