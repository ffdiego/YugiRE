namespace Joey.Cards;

// "Remove 1 monster on your side of the field from play until your next Standby Phase. The card still counts towards the
// 5-card Monster Zone limit."
// Native (RE/docs/evidence/c-dimensionhole*.txt): candidate 0057BD90 = a monster in one of the activator's Monster Card
// Zones, not shielded (0056C510); prompt dlg 0x7E (00592BB0); primary 0058F2D0 removes it (00579790, mode 0x23, keeping
// its face and position bits); a chosen token (0x780-0x783) stays. The return is BanishUntilNextStandby (Duel.HeldMonsters).
[CardId(1319)]
public sealed class Dimensionhole : SpellCard
{
    public override bool TargetsOneMonster => true;

    // The CPU's use of it is not known (no AI routine read): it never plays it.
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(monster => Removable(ctx, monster));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = (ctx.ChooseMonster(monster => Removable(ctx, monster), monster => -monster.Attack) with
            { Prompt = "Designate one of your monsters that you wish to remove from play." }).OnActivation(); // dlg 0x7E
        yield return pick;
        if (pick.Chosen is { } monster) yield return ctx.BanishUntilNextStandby(monster);
    }

    private static bool Removable(EffectContext ctx, FieldMonster monster) => monster.Side == ctx.Owner && !monster.Shielded;
}
