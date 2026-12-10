namespace Joey.Cards;

// "Offer this card as a Tribute during your Standby Phase if face-up to destroy 2 face-up monsters with an ATK of
// 1000 or less."
// Native 0057F810: the owner's Standby Phase, face-up, may be Tributed, with 2 face-up monsters (either side, not
// itself) of ATK <= 1000 that can be targeted (0057A630); 005853B0 picks both, 0057CB50 Tributes it. Offered here as
// a yes/no question in the Standby Phase. The picks show dlg 0x69 and 0x6A first (00593CF0).
[CardId(416)]
public sealed class BlastJuggler : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfOnField is not { } self || !ctx.CanTribute) yield break;
        var candidates = ctx.Board.Monsters.Where(monster => Candidate(monster, self)).ToList();
        if (candidates.Count < 2) yield break;
        var use = ctx.Confirm() with { CpuAccepts = candidates.Count(monster => monster.Side == ctx.Opponent) >= 2 };
        yield return use;
        if (!use.Accepted) yield break;
        var first = ctx.ChooseMonster(monster => Candidate(monster, self), Prefer(ctx)) with
            { Prompt = "Designate a monster with an ATK of 1000 or below for destruction." };
        yield return first;
        var second = ctx.ChooseMonster(monster => Candidate(monster, self) && !Same(monster, first.Chosen), Prefer(ctx)) with
            { Prompt = "Select 1 more monster to be destroyed." };
        yield return second;
        yield return ctx.Tribute(self);
        if (first.Chosen is { } a) yield return ctx.Destroy(a);
        if (second.Chosen is { } b) yield return ctx.Destroy(b);
    }

    private static bool Candidate(FieldMonster monster, FieldMonster self) =>
        !monster.FaceDown && monster.Attack <= 1000 && !monster.Shielded && !Same(monster, self);

    private static bool Same(FieldMonster monster, FieldMonster? other) =>
        other is not null && monster.Side == other.Side && monster.Slot == other.Slot;

    private static Func<FieldMonster, int> Prefer(EffectContext ctx) =>
        monster => monster.Side == ctx.Opponent ? 1000 + monster.Attack : -monster.Attack;
}
