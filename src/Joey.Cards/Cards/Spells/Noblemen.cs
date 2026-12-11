namespace Joey.Cards;

// "Destroy 1 face-down Monster Card and remove it from play. If the monster destroyed has a Flip
// Effect, both players must remove all Monster Cards of the same name from their respective Decks
// and remove them from play. The Decks are then shuffled."
// Native 0058C080 (0x485): the card is picked on activation; the Flip check is table 00567620,
// here the card's FLIP effect. The CPU prefers the opponent's monsters.
[CardId(1157)]
public sealed class NoblemanOfCrossout : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(monster => monster.FaceDown);

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any(monster => monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.FaceDown,
            monster => monster.Side == ctx.Opponent ? 1 : -1).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        var shield = ctx.SpellShield(chosen); // 0058C080 state 0x80 → 00583510 (Big Shield Gardna)
        yield return shield;
        if (shield.Cancelled) yield break;
        yield return ctx.DestroyAndBanish(chosen);
        if (chosen.Card.HasFlipEffect)
            yield return ctx.BanishFromDecks(card => card.IsMonster && card.Name == chosen.Card.Name);
    }
}

// "Destroy 1 face-down Spell or Trap Card and remove it from play. If the card is a Trap Card, both
// players must remove all Trap Cards of the same name from their respective Decks and remove them
// from play. The Decks are then shuffled." Native 0058C080 (0x486).
[CardId(1158)]
public sealed class NoblemanOfExtermination : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(Eligible(ctx));

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.SpellTrapsOf(ctx.Opponent).Any(Eligible(ctx));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(Eligible(ctx), card => card.Side == ctx.Opponent ? 1 : -1).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        yield return ctx.DestroyAndBanish(chosen);
        if (chosen.Card.IsTrap)
            yield return ctx.BanishFromDecks(card => card.IsTrap && card.Name == chosen.Card.Name);
    }

    // Itself is face-up while it resolves, so only other Set cards qualify.
    private static Func<FieldSpellTrap, bool> Eligible(EffectContext ctx) =>
        card => card.FaceDown && (ctx.SelfSpellTrap is not { } self || (card.Side, card.Slot) != (self.Side, self.Slot));
}
