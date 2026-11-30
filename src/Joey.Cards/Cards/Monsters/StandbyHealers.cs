namespace Joey.Cards;

// "...you gain N Life Points during each of your Standby Phases" while face-up (in the given position).
public abstract class StandbyHealer(int amount, bool? defense) : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Owner && ctx.SelfOnField is { } self &&
            (defense is null || self.InDefensePosition == defense))
            yield return ctx.GainLifePoints(ctx.Owner, amount);
    }
}

// "As long as this card remains on your side of the field in face-up Attack Position, increase
// your Life Points by 1000 points during each of your Standby Phases."
[CardId(1437)]
public sealed class SpiritOfTheBreeze() : StandbyHealer(1000, defense: false);

// "As long as this card remains on your side of the field in face-up Defense Position, increase
// your Life Points by 1000 points during each of your Standby Phases."
[CardId(1438)]
public sealed class DancingFairy() : StandbyHealer(1000, defense: true);

// "As long as this card remains face-up on your side of the field, increase your Life Points by
// 800 points during each of your Standby Phases."
[CardId(1441)]
public sealed class CureMermaid() : StandbyHealer(800, defense: null);

// "As long as this card exists in your Graveyard, increase your Life Points by 200 points
// during each of your Standby Phases."
[CardId(1446)]
public sealed class MarieTheFallenOne : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhaseInGraveyard(EffectContext ctx, ZoneCard self) =>
        [ctx.GainLifePoints(ctx.Owner, 200)];
}
