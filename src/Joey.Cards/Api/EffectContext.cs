namespace Joey.Cards;

/// <summary>What a card effect knows when it triggers, plus helpers that build steps.</summary>
public sealed record EffectContext(CardInfo Self, int Owner, CardZone From, bool DestroyedByBattle)
{
    public EffectStep SearchDeckToHand(Func<CardInfo, bool> filter) => new SearchDeckToHand(filter);
}
