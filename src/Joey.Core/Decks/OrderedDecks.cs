namespace Joey.Core;

public sealed partial class DemoDuel
{
    /// <summary>Opening from decks whose order is already decided (for example the order a native replay
    /// reconstructs from its seed). Nothing is shuffled: the first five cards of each list are the opening
    /// hand and the rest is the deck, top first. Turn 1, Main, nothing drawn or summoned yet.</summary>
    public static DemoDuel FromOrderedDecks(IReadOnlyList<Card> side0, IReadOnlyList<Card> side1, int effectSeed = 1979)
    {
        if (side0.Count < 5 || side1.Count < 5)
            throw new ArgumentException("Ordered decks need at least five cards for the opening hand.");
        var duel = new DemoDuel { effectRandom = new Random(unchecked(effectSeed ^ 0x4D4A3220)) };
        for (int player = 0; player < 2; player++)
        {
            var order = player == 0 ? side0 : side1;
            duel.hands[player].AddRange(order.Take(5).Select(card => duel.NewOccurrence(card, player)));
            foreach (var card in order.Skip(5)) duel.decks[player].Enqueue(duel.NewOccurrence(card, player));
        }
        duel.CheckExodia(0);
        duel.CheckExodia(1);
        return duel;
    }

    /// <summary>Replaces the source of card-effect randomness (random discards, dice, coin, shuffles of effects). A replay
    /// uses it to feed the results the original recorded; nothing else may call it during a normal duel.</summary>
    public void UseEffectRandom(Random random) => effectRandom = random ?? throw new ArgumentNullException(nameof(random));
}
