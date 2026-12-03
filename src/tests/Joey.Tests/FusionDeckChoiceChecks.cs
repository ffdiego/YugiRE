using Joey.Cards;
using Joey.Core;

// Engine feature: a card-effect choice from the Fusion Deck, then a Special Summon of the pick (Cyber-Stein, 419).
internal static class FusionDeckChoiceChecks
{
    private static Card Monster(ushort id, int attack = 1000) =>
        new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | ((uint)attack / 10 << 9));
    private static Card?[] Slots(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    public static void Run(Action<bool, string> check)
    {
        // 812 is a Fusion Monster of the sample deck.ydc; category 2 = Fusion in the property bits 18-19.
        var fusion = new Card(651, 812, "Fusion Monster", "", (1u << 20) | (2u << 18) | (4u << 25) | (250u << 9));
        var duel = DemoDuel.FromPartialObservation(0, [], Slots(Monster(419)), Slots(), 8000,
            side0Deck: [Monster(30)], side1Deck: [Monster(32)], side0FusionDeck: [fusion]);
        bool started = duel.TryQueueMonsterEffect(0, out string why, ActionOrigin.Test);
        for (int tick = 0; tick < 200 && duel.Actions.IsBusy; tick++) duel.Actions.Tick();
        if (started && duel.PendingCardSelection is { } request && duel.UsesZoneChoice(request))
        {
            duel.TrySubmitZoneChoice(request, [request.EligibleCards[0].SourceIndex], out _, ActionOrigin.Test);
            for (int tick = 0; tick < 200 && duel.Actions.IsBusy; tick++) duel.Actions.Tick();
        }
        check(started && duel.Life[0] == 3000 && duel.Monsters[0, 1]?.Id == 812 && !duel.Monsters[0, 1]!.Equals(null) &&
              duel.FusionDeck(0).Count == 0 && duel.Actions.Fault is null,
            $"Fusion Deck choice: Cyber-Stein pays 5000 Life Points and Special Summons the picked Fusion Monster ({why})");

        // Summoner of Illusions (1512): the FLIP offers another monster, summons a Fusion Monster, which dies in the End Phase.
        var flip = DemoDuel.FromPartialObservation(0, [], Slots(Monster(1512), Monster(24)), Slots(), 8000,
            side0Deck: [Monster(30), Monster(30)], side1Deck: [Monster(32), Monster(32)], side0FusionDeck: [fusion]);
        flip.MonsterFaceDown[0, 0] = true; flip.DefensePosition[0, 0] = true;
        bool flipped = TurnFixture.ChangePosition(flip, 0, out _);
        for (int tick = 0; tick < 400 && (flip.Actions.IsBusy || flip.PendingCardChoice is not null || flip.PendingCardSelection is not null); tick++)
        {
            if (flip.PendingCardChoice is { } pick)
                flip.TrySubmitCardChoice(pick, pick.Options.First(o => o.Monster?.Slot != 0).Target, out _, ActionOrigin.Test);
            else if (flip.PendingCardSelection is { } fusionRequest && flip.UsesZoneChoice(fusionRequest))
                flip.TrySubmitZoneChoice(fusionRequest, [fusionRequest.EligibleCards[0].SourceIndex], out _, ActionOrigin.Test);
            flip.Actions.Tick();
        }
        bool summoned = flip.Monsters[0, 1]?.Id == 812 && flip.Graveyard(0).Any(card => card.Id == 24);
        for (int round = 0; round < 5 && flip.Turn == 1; round++)
        {
            flip.TryQueueEndTurn(out _, ActionOrigin.Test);
            for (int tick = 0; tick < 200 && flip.Actions.IsBusy; tick++) flip.Actions.Tick();
        }
        check(flipped && summoned && flip.Turn == 2 && flip.Monsters[0, 1] is null && flip.Actions.Fault is null,
            "Fusion Deck choice: Summoner of Illusions tributes a monster, summons the Fusion Monster and it is destroyed at the end of the turn");
    }
}
