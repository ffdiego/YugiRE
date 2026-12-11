namespace Joey.Cards;

// "Select an opponent's monster and use it as a Tribute in place of one of your own. You must skip your Battle Phase for
// the turn in which this card is activated."
// Native (RE/docs/evidence/c-soul-exchange.txt): availability 00582080 = Main Phase 1 only; candidate 00579C40 = an
// opponent's monster (either face), not shielded (0056C510); prompt dlg 0x96 (00592BB0); primary 0058E160 raises the skip-Battle-Phase flag
// (00579930(side, 0x12, 1)) and links the monster to the player (005747E0 mode 3) so the summon procedure can tribute it.
[CardId(1220)]
public sealed class SoulExchange : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.IsMainPhase1 && ctx.Board.Monsters.Any(monster => Lendable(ctx, monster));

    // The CPU's summon planner only tributes its own monsters: it never plays this card.
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = (ctx.ChooseMonster(monster => Lendable(ctx, monster), monster => monster.Attack) with
            { Prompt = "Designate which one of your opponent's monsters that you wish to offer as tribute." }).OnActivation(); // dlg 0x96
        yield return pick;
        if (pick.Chosen is not { } monster) yield break;
        // 0058E160 checks the monster with 00583510 (Big Shield Gardna) before anything else: then nothing is skipped.
        var shield = ctx.SpellShield(monster);
        yield return shield;
        if (shield.Cancelled) yield break;
        yield return ctx.SkipBattlePhase();
        yield return ctx.AllowTributeOf(monster);
    }

    private static bool Lendable(EffectContext ctx, FieldMonster monster) => monster.Side != ctx.Owner && !monster.Shielded;
}
