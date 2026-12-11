namespace Joey.Cards;

// "Activate only when your opponent activates a Spell Card that targets 1 monster. Switch the target of the Spell Card
// to another appropriate monster."
// Native (RE/docs/evidence/c-fairys-hand-mirror*.txt): availability 00581540 answers a chain link of the opponent that is a
// Spell (type 0x16) on the single-target list 00567C90, with some monster on either side that 00582520 accepts (that
// Spell's own target check 0059DC50, not its current target). Target preparation 00595360 shows a human dlg 0x8A and the
// field pick; the CPU takes the first such monster on its own side, then the other side. Primary 00589C00 writes the
// new target into the Spell's link when that monster is still there.
[CardId(1073)]
public sealed class FairysHandMirror : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Side: var side, Card.IsSpell: true, OtherTargets.Count: > 0 } && side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } link) yield break;
        var pick = new ChooseMonster(ctx.Owner,
            monster => link.OtherTargets.Any(other => other.Side == monster.Side && other.Slot == monster.Slot),
            monster => (monster.Side == ctx.Owner ? 10 : 5) - monster.Slot)
        {
            IgnoresShield = true,
            Prompt = $"Designate a monster to switch places as target for '@2{link.Card.Name}@0'.",
        }.OnActivation();
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.RedirectPreviousLink(target);
    }
}
