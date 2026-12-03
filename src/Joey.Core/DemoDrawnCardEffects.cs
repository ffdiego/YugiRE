using Joey.Cards;

namespace Joey.Core;

public sealed partial class DemoDuel
{
    // A card that acts the moment it is drawn (Parasite Paracide): its steps run as the effect of that card, for the player who drew it.
    internal void OfferDrawnCardEffect(int side, IActionCommandSink followups)
    {
        if (hands[side].Count == 0) return;
        int index = hands[side].Count - 1;
        var card = hands[side][index];
        if (!Overrides(card, nameof(CardBehavior.OnDrawn))) return;
        // Only a card the opponent put in this Deck acts: its owner drawing it again does nothing (jam replay 680, a Drill Bug draw).
        if (OriginalOwner(card) == side) return;
        var ctx = new EffectContext(CardEffects.Info(card), side, CardZone.Hand, DestroyedByBattle: false)
        {
            Board = Board(), SelfInHand = new ZoneCard(side, CardZone.Hand, index, CardEffects.Info(card)),
        };
        var steps = CardRegistry.For(card.Id).OnDrawn(ctx).GetEnumerator();
        followups.ScheduleContinuation(_ => StartMonsterEffect(card, side, steps));
    }
}
