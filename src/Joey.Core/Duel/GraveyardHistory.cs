using Joey.Cards;

namespace Joey.Core;

/// <summary>Put a Graveyard card on the top or at the bottom of its owner's Deck (no shuffle).</summary>
internal sealed record PutInDeckCommand(int Side, CardTarget Source, bool OnTop) : DuelCommand(Side);

public sealed partial class DemoDuel
{
    // The turn each occurrence was last destroyed in battle and sent to the Graveyard.
    private readonly Dictionary<Card, int> battleDestroyedTurn = new(ReferenceEqualityComparer.Instance);

    /// <summary>The Graveyard card was destroyed in battle during this turn.</summary>
    internal bool DestroyedInBattleThisTurn(Card card) =>
        battleDestroyedTurn.TryGetValue(card, out int turn) && turn == Turn;

    // The turn each occurrence was last sent to its owner's Graveyard by a card effect of the opponent.
    private readonly Dictionary<Card, int> sentByOpponentEffectTurn = new(ReferenceEqualityComparer.Instance);

    internal bool SentByOpponentEffectThisTurn(Card card) =>
        sentByOpponentEffectTurn.TryGetValue(card, out int turn) && turn == Turn;

    private int SpellsSentByOpponentEffectThisTurnCount(int side) =>
        graves[side].Count(card => card.ClassCode is 21 or 22 && SentByOpponentEffectThisTurn(card));

    private int DestroyedInBattleThisTurnCount(int side) => graves[side].Count(DestroyedInBattleThisTurn);

    private IReadOnlyList<DuelCommand> PlanPutInDeck(PutInDeck step) =>
        step.Card.Zone == CardZone.Graveyard &&
        TryCaptureCardTarget(step.Card.Side, DuelZone.Graveyard, step.Card.Index, out var source)
            ? [new PutInDeckCommand(step.Card.Side, source, step.OnTop)] : [];

    private CommandResult PutInDeck(PutInDeckCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int index, out var card))
            return new(CommandOutcome.Skipped, "The card is no longer in the Graveyard.");
        graves[command.Source.Side].RemoveAt(index);
        int owner = OwnerOr(card, command.Source.Side);
        if (command.OnTop)
        {
            var rest = decks[owner].ToArray();
            decks[owner].Clear();
            decks[owner].Enqueue(card);
            foreach (var other in rest) decks[owner].Enqueue(other);
        }
        else decks[owner].Enqueue(card);
        return new(CommandOutcome.Applied);
    }
}
