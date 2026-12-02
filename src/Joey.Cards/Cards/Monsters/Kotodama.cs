namespace Joey.Cards;

// "As long as this card remains face-up on the field, monsters of the same name cannot exist on the field
// at the same time (face-down cards not included). If a card of the same name is summoned in a later turn,
// that card is destroyed. If 2 cards of the same name are played at the same time, both cards are
// destroyed."
// Each summon (Normal, Flip or Special) is checked against the face-up monsters of both sides: the new one
// is destroyed, and so are the duplicates summoned in that same turn.
[CardId(1124)]
public sealed class Kotodama : EffectMonster
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.MonsterSummoned || e.Monster is not { FaceDown: false } summoned) yield break;
        var twins = ctx.Board.Monsters.Where(monster => !monster.FaceDown && monster.Card.Name == summoned.Card.Name &&
            !(monster.Side == summoned.Side && monster.Slot == summoned.Slot)).ToArray();
        if (twins.Length == 0) yield break;
        yield return ctx.Destroy(summoned);
        foreach (var twin in twins.Where(twin => twin.SummonedTurn == summoned.SummonedTurn)) yield return ctx.Destroy(twin);
    }
}
