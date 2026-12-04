namespace Joey.Cards;

// Normal Traps that answer the activation of one named Spell by the opponent (a chain link, like the
// Counter Traps in SpellNegation.cs).
public abstract class NamedSpellAnswer(string spell) : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.PreviousLink is { Card.IsSpell: true } link && link.Side == ctx.Opponent && link.Card.Name == spell;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.PreviousLink is not { } link) yield break;
        foreach (var step in Answer(ctx)) yield return step;
        yield return ctx.NegateActivation(link);
    }

    /// <summary>What happens instead of the Spell, before it is negated.</summary>
    protected virtual IEnumerable<EffectStep> Answer(EffectContext ctx) => [];
}

// "You can activate this card when your opponent activates "Monster Reborn". Negate the effect of
// "Monster Reborn"."
[CardId(1021)] public sealed class CallOfTheGrave() : NamedSpellAnswer("Monster Reborn");

// "When your opponent activates "Raigeki", all of your opponent's monsters are destroyed in place of
// your own."
[CardId(1022)]
public sealed class AntiRaigeki() : NamedSpellAnswer("Raigeki")
{
    protected override IEnumerable<EffectStep> Answer(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Select(ctx.Destroy);
}

// "When your opponent plays "Dark Hole", the monsters on your side of the field are not destroyed."
// Dark Hole still destroys its player's monsters: they are destroyed here and Dark Hole is negated, which
// leaves the same field (the destruction is credited to White Hole, not to Dark Hole).
[CardId(1019)]
public sealed class WhiteHole() : NamedSpellAnswer("Dark Hole")
{
    protected override IEnumerable<EffectStep> Answer(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Select(ctx.Destroy);
}
