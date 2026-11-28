using Joey.Core;

internal static class FlipMonsterChecks
{
    private static Card Monster(ushort id, int index, int attack = 1000, int defense = 600, int level = 4) =>
        new(index, id, id == 500 ? "Man-Eater Bug" : id == 590 ? "Morphing Jar" : $"Monster {id}",
            "", (1u << 20) | ((uint)level << 25) | ((uint)(attack / 10) << 9) | (uint)(defense / 10));
    private static Card?[] Slots(Card? first = null, Card? second = null) =>
        [first, second, null, null, null];
    private static string Snapshot(DemoDuel duel) => string.Join(";", duel.Turn,
        duel.Phase, duel.Winner, duel.IsDraw, duel.PendingFlipTarget,
        string.Join(",", duel.Life),
        string.Join(",", duel.HandFor(0).Select(c => c.Index)),
        string.Join(",", duel.HandFor(1).Select(c => c.Index)),
        string.Join(",", duel.Monsters.Cast<Card?>().Select(c => c?.Index)),
        string.Join(",", Enumerable.Range(0, 2).Select(p => duel.Graveyard(p).Count)));

    public static void Run(Action<bool, string> check)
    {
        RunLadybug(check);
        RunSkelengel(check);
        check(FlipEffectRules.Effect(500) == DemoFlipEffect.DestroyMonster &&
              FlipEffectRules.Effect(590) == DemoFlipEffect.ReplaceHands &&
              FlipEffectRules.Effect(1163) == DemoFlipEffect.ShuffleAndExcavate &&
              !FlipEffectRules.Supports(0),
              "FLIP: exact Man-Eater Bug and Morphing Jar resource IDs, not internal indices");

        var bug = Monster(500, 753, 450, 600);
        var jar = Monster(590, 972, 700, 600);
        var enemy = Monster(110, 114, 1300, 1000);

        // A face-down set cannot flip on its own summon turn.
        var flipSummon = DemoDuel.FromPartialObservation(0, [bug], Slots(), Slots(enemy), 8000);
        check(TurnFixture.SetFromHand(flipSummon, 0, out _) && flipSummon.MonsterFaceDown[0, 0] &&
              flipSummon.DefensePosition[0, 0] && !TurnFixture.ChangePosition(flipSummon, 0, out _) &&
              flipSummon.PendingFlipTarget is null,
              "FLIP: setting consumes normal summon and locks position on summon turn");
        flipSummon.NextTurn(); flipSummon.NextTurn();
        check(TurnFixture.ChangePosition(flipSummon, 0, out string prompt) &&
              !flipSummon.MonsterFaceDown[0, 0] && !flipSummon.DefensePosition[0, 0] &&
              flipSummon.PendingFlipTarget is { Owner: 0, SourceZone: 0, SourceCard.Id: 500 } &&
              prompt.Contains("choose", StringComparison.OrdinalIgnoreCase),
              "Man-Eater Bug: flip summon reveals and opens an explicit target selection");
        var pendingSnapshot = Snapshot(flipSummon);
        check(!TurnFixture.ChangePosition(flipSummon, 0, out _) && !flipSummon.BeginBattle(out _) &&
              !flipSummon.EndTurn(out _) && !flipSummon.Draw(out _) &&
              !flipSummon.CanSummonFromHand(0) && !flipSummon.Attack(0, 0, out _) &&
              Snapshot(flipSummon) == pendingSnapshot,
              "FLIP: no other action can bypass pending target resolution");
        check(!flipSummon.ResolveFlipTarget(-1, 0, out _) &&
              !flipSummon.ResolveFlipTarget(0, 4, out _) &&
              Snapshot(flipSummon) == pendingSnapshot,
              "FLIP: invalid or unoccupied target is rejected atomically");
        check(flipSummon.ResolveFlipTarget(1, 0, out string outcome) &&
              outcome.Contains("destroyed", StringComparison.OrdinalIgnoreCase) &&
              flipSummon.PendingFlipTarget is null &&
              flipSummon.Monsters[1, 0] is null &&
              flipSummon.Graveyard(1).Single() == enemy &&
              flipSummon.Monsters[0, 0] == bug && flipSummon.Life.SequenceEqual([8000, 8000]),
              "Man-Eater Bug: selecting opponent's monster destroys it without combat or LP change");
        check(!flipSummon.ResolveFlipTarget(1, 0, out _),
              "FLIP: one target resolves exactly once");

        var self = DemoDuel.FromPartialObservation(0, [bug], Slots(), Slots(), 8000);
        TurnFixture.SetFromHand(self, 0, out _); self.NextTurn(); self.NextTurn();
        check(TurnFixture.ChangePosition(self, 0, out _) && self.ResolveFlipTarget(0, 0, out _) &&
              self.Monsters[0, 0] is null && self.Graveyard(0).Single() == bug,
              "Man-Eater Bug: its mandatory selection may destroy its own monster");

        var defend = DemoDuel.FromPartialObservation(1, [], Slots(bug), Slots(enemy), 8000);
        defend.MonsterFaceDown[0, 0] = true; defend.DefensePosition[0, 0] = true;
        check(defend.BeginBattle(out _) && defend.Attack(0, 0, out _) &&
              defend.Monsters[0, 0] == bug && !defend.MonsterFaceDown[0, 0] &&
              defend.PendingFlipTarget is { Owner: 0 } &&
              defend.IsMarkedForBattleDestruction(0, 0) &&
              defend.Life.SequenceEqual([8000, 8000]) &&
              !defend.Attack(0, 0, out _),
              "Man-Eater Bug: after damage calculation it remains on the field until FLIP resolves");
        check(defend.ResolveFlipTarget(1, 0, out _) &&
              defend.Monsters[1, 0] is null && defend.Monsters[0, 0] is null &&
              defend.Graveyard(0).Single() == bug &&
              defend.Graveyard(1).Single() == enemy && defend.Life.SequenceEqual([8000, 8000]) &&
              !defend.Attack(0, 0, out _),
              "Man-Eater Bug: destroys attacker after damage calculation but still dies by battle");

        var third = Monster(111, 115, 900, 800);
        var continueBattle = DemoDuel.FromPartialObservation(1, [],
            Slots(bug, third), Slots(enemy), 8000);
        continueBattle.MonsterFaceDown[0, 0] = true;
        continueBattle.DefensePosition[0, 0] = true;
        check(continueBattle.BeginBattle(out _) && continueBattle.Attack(0, 0, out _) &&
              continueBattle.ResolveFlipTarget(0, 1, out _) &&
              continueBattle.Monsters[0, 1] is null &&
              continueBattle.Monsters[0, 0] is null &&
              continueBattle.Monsters[1, 0] == enemy &&
              continueBattle.Graveyard(0).Select(c => c.Id).OrderBy(x => x)
                  .SequenceEqual(new ushort[] { 111, 500 }.OrderBy(x => x)) &&
              continueBattle.Life.SequenceEqual([8000, 8000]),
              "Man-Eater Bug: after destroying a third monster, pending battle resumes vs DEF");

        // Closed synthetic decks give both sides an actual draw pile of 35 cards
        // after the initial five-card deal. Do not rely on card names or RNG order.
        Card[] deck0 = Enumerable.Range(0, 40).Select(i => Monster(50, 100 + i)).ToArray();
        Card[] deck1 = Enumerable.Range(0, 40).Select(i => Monster(51, 200 + i)).ToArray();
        var hands = DemoDuel.FromDecks(deck0, deck1, seed: 23);
        hands.Monsters[0, 0] = jar;
        hands.MonsterFaceDown[0, 0] = true;
        hands.DefensePosition[0, 0] = true;
        var original0 = hands.HandFor(0).Select(c => c.Index).ToHashSet();
        var original1 = hands.HandFor(1).Select(c => c.Index).ToHashSet();
        hands.NextTurn(); hands.NextTurn();
        List<DemoHandTransfer> transfers = [];
        hands.HandTransferred += transfers.Add;
        check(TurnFixture.ChangePosition(hands, 0, out _) && hands.PendingFlipTarget is null &&
              hands.Monsters[0, 0] == jar &&
              hands.HandFor(0).Count == 5 && hands.HandFor(1).Count == 5 &&
              hands.DeckCount(0) == 30 && hands.DeckCount(1) == 30 &&
              hands.Graveyard(0).Count == 5 && hands.Graveyard(1).Count == 5 &&
              !hands.HandFor(0).Any(c => original0.Contains(c.Index)) &&
              !hands.HandFor(1).Any(c => original1.Contains(c.Index)) &&
              !hands.GameOver,
              "Morphing Jar: flip summon discards both hands and draws five for each side");
        var expectedTransfers = Enumerable.Range(0, 2)
            .SelectMany(p => hands.Graveyard(p).Select(c => new DemoHandTransfer(p, 0, c, false)))
            .Concat(Enumerable.Range(0, 2)
                .SelectMany(p => hands.HandFor(p).Select((c, i) => new DemoHandTransfer(p, i, c, true))));
        check(transfers.SequenceEqual(expectedTransfers),
              "Morphing Jar: transfer events present each discard before any draw, in committed card order");

        var attackedJar = DemoDuel.FromDecks(deck0, deck1, seed: 37);
        attackedJar.Monsters[0, 0] = jar;
        attackedJar.DefensePosition[0, 0] = true;
        attackedJar.MonsterFaceDown[0, 0] = true;
        attackedJar.Monsters[1, 0] = enemy;
        attackedJar.NextTurn();
        var eventOrder = new List<string>();
        attackedJar.HandTransferred += _ => eventOrder.Add("transfer");
        attackedJar.MonsterDestroyed += _ => eventOrder.Add("destroy");
        check(attackedJar.BeginBattle(out _) && attackedJar.Attack(0, 0, out _) &&
              attackedJar.Graveyard(0).Count == 6 && attackedJar.Graveyard(1).Count == 5 &&
              attackedJar.DeckCount(0) == 30 && attackedJar.DeckCount(1) == 30 &&
              attackedJar.Monsters[0, 0] is null && attackedJar.Life[1] == 8000 &&
              attackedJar.HandFor(0).Count == 5 && attackedJar.HandFor(1).Count == 5,
              "Morphing Jar: being attacked triggers both draws before normal battle destruction");
        check(eventOrder.Count == 21 && eventOrder.Take(20).All(e => e == "transfer") && eventOrder[^1] == "destroy",
              "Morphing Jar: the last draw cue precedes battle destruction");

        var empty = DemoDuel.FromPartialObservation(0, [jar, third],
            Slots(jar), Slots(enemy), 8000);
        empty.MonsterFaceDown[0, 0] = true;
        empty.DefensePosition[0, 0] = true;
        check(TurnFixture.ChangePosition(empty, 0, out _) && empty.GameOver && empty.IsDraw &&
              empty.Winner is null && empty.HandFor(0).Count == 0 &&
              empty.Graveyard(0).Count == 2 &&
              !empty.Draw(out _) && !empty.EndTurn(out _),
              "Morphing Jar: both empty decks end the bounded sandbox in a draw");

        var penguin = Monster(601, 604, 750, 500);
        check(FlipEffectRules.Effect(601) == DemoFlipEffect.ReturnUpToTwo &&
              FlipEffectRules.Supports(601),
              "Penguin Soldier: the exact Joey resource ID has optional multi-target return");

        var penguinSummon = DemoDuel.FromPartialObservation(0, [penguin],
            Slots(), Slots(enemy), 8000);
        check(TurnFixture.SetFromHand(penguinSummon, 0, out _),
              "Penguin Soldier: set on opening turn");
        penguinSummon.NextTurn(); penguinSummon.NextTurn();
        check(TurnFixture.ChangePosition(penguinSummon, 0, out _) &&
              penguinSummon.PendingFlipTarget is { Effect: DemoFlipEffect.ReturnUpToTwo, Owner: 0 } &&
              penguinSummon.ResolveFlipTarget(0, 0, out _) &&
              penguinSummon.SelectedFlipTargets.Count == 1 &&
              penguinSummon.FinishFlipTargets(out _) &&
              penguinSummon.Monsters[0, 0] is null &&
              penguinSummon.HandFor(0).Single() == penguin &&
              penguinSummon.Graveyard(0).Count == 0,
              "Penguin Soldier: Flip Summon may return itself to owner's hand");

        var two = DemoDuel.FromPartialObservation(0, [penguin],
            Slots(), Slots(enemy), 8000);
        TurnFixture.SetFromHand(two, 0, out _); two.NextTurn(); two.NextTurn();
        check(TurnFixture.ChangePosition(two, 0, out _) &&
              two.ResolveFlipTarget(1, 0, out _) &&
              two.SelectedFlipTargets.Count == 1 &&
              !two.ResolveFlipTarget(1, 0, out _) &&
              two.SelectedFlipTargets.Count == 1 &&
              two.ResolveFlipTarget(0, 0, out _) &&
              two.PendingFlipTarget is null && two.SelectedFlipTargets.Count == 0 &&
              two.Monsters[0, 0] is null && two.Monsters[1, 0] is null &&
              two.HandFor(0).Single() == penguin &&
              two.HandFor(1).Single() == enemy,
              "Penguin Soldier: two distinct targets automatically return to their owners");

        var zero = DemoDuel.FromPartialObservation(0, [penguin],
            Slots(), Slots(enemy), 8000);
        TurnFixture.SetFromHand(zero, 0, out _); zero.NextTurn(); zero.NextTurn();
        check(TurnFixture.ChangePosition(zero, 0, out _) && zero.FinishFlipTargets(out _) &&
              zero.PendingFlipTarget is null && zero.Monsters[0, 0] == penguin &&
              zero.Monsters[1, 0] == enemy && zero.HandFor(0).Count == 0,
              "Penguin Soldier: optional effect may resolve with zero targets");

        // Attack deals damage and determines destruction BEFORE FLIP resolution.
        var destroyedPenguin = DemoDuel.FromPartialObservation(1, [],
            Slots(penguin), Slots(enemy), 8000);
        destroyedPenguin.MonsterFaceDown[0, 0] = true;
        destroyedPenguin.DefensePosition[0, 0] = true;
        check(destroyedPenguin.BeginBattle(out _) &&
              destroyedPenguin.Attack(0, 0, out _) &&
              destroyedPenguin.IsMarkedForBattleDestruction(0, 0) &&
              destroyedPenguin.Monsters[0, 0] == penguin &&
              destroyedPenguin.PendingFlipTarget is { Effect: DemoFlipEffect.ReturnUpToTwo } &&
              !destroyedPenguin.ResolveFlipTarget(0, 0, out _) &&
              destroyedPenguin.SelectedFlipTargets.Count == 0 &&
              destroyedPenguin.ResolveFlipTarget(1, 0, out _) &&
              destroyedPenguin.FinishFlipTargets(out _) &&
              destroyedPenguin.Monsters[0, 0] is null &&
              destroyedPenguin.Graveyard(0).Single() == penguin &&
              !destroyedPenguin.HandFor(0).Contains(penguin) &&
              destroyedPenguin.Monsters[1, 0] is null &&
              destroyedPenguin.HandFor(1).Single() == enemy,
              "Penguin Soldier: cannot target itself if destroyed by attacking monster");

        var survived = DemoDuel.FromPartialObservation(1, [],
            Slots(penguin), Slots(Monster(125, 126, 400, 200)), 8000);
        survived.MonsterFaceDown[0, 0] = true;
        survived.DefensePosition[0, 0] = true;
        check(survived.BeginBattle(out _) && survived.Attack(0, 0, out _) &&
              !survived.IsMarkedForBattleDestruction(0, 0) &&
              survived.Life[1] == 7900 &&
              survived.ResolveFlipTarget(0, 0, out _) &&
              survived.FinishFlipTargets(out _) &&
              survived.HandFor(0).Single() == penguin &&
              survived.Monsters[0, 0] is null &&
              survived.Life[1] == 7900,
              "Penguin Soldier: when it survives battle it can return itself after 100 battle damage");

        var revealedByEffect = DemoDuel.FromPartialObservation(0, [],
            Slots(penguin), Slots(), 8000);
        revealedByEffect.MonsterFaceDown[0, 0] = true;
        revealedByEffect.DefensePosition[0, 0] = true;
        check(revealedByEffect.RevealMonsterByEffect(0, 0, out _) &&
              revealedByEffect.PendingFlipTarget is { Effect: DemoFlipEffect.ReturnUpToTwo } &&
              revealedByEffect.DefensePosition[0, 0] &&
              revealedByEffect.FinishFlipTargets(out _) &&
              !revealedByEffect.RevealMonsterByEffect(0, 0, out _),
              "FLIP: external effect reveal triggers once without changing defense position");

        var noEffect = DemoDuel.FromPartialObservation(1, [],
            Slots(Monster(1164, 146)), Slots(enemy), 8000);
        noEffect.MonsterFaceDown[0, 0] = true;
        noEffect.DefensePosition[0, 0] = true;
        check(noEffect.BeginBattle(out _) && noEffect.Attack(0, 0, out _) &&
              noEffect.PendingFlipTarget is null && noEffect.Graveyard(0).Count == 1 &&
              noEffect.Life.SequenceEqual([8000, 8000]),
              "FLIP: unsupported monster does not inherit other FLIP effects");
    }

    private static void RunLadybug(Action<bool, string> check)
    {
        var ladybug = Monster(1338, 400, 800, 1200, level: 3);
        var four = Monster(100, 401, 1600);
        var five = Monster(102, 403, level: 5);
        var summon = DemoDuel.FromPartialObservation(1, [],
            [four, four, four, five, null], Slots(ladybug, four), 8000);
        summon.MonsterFaceDown[1, 0] = summon.DefensePosition[1, 0] = true;
        summon.MonsterFaceDown[0, 2] = summon.DefensePosition[0, 2] = true;
        summon.DefensePosition[0, 1] = true;
        check(TurnFixture.ChangePosition(summon, 0, out _) &&
              summon.LastMonsterWipe is { EffectResourceId: 1338, Caster: 1, DestroyedPlayer0: 2, DestroyedPlayer1: 0, DestroyedFaceDown: 0 } &&
              summon.Monsters[0, 0] is null && summon.Monsters[0, 1] is null &&
              summon.Monsters[0, 2] == four && summon.MonsterFaceDown[0, 2] &&
              summon.Monsters[0, 3] == five && summon.Monsters[1, 1] == four &&
              summon.PendingFlipTarget is null,
            "Ladybug FLIP Summon: destroys only opposing face-up Level 4 in either position");

        var battle = DemoDuel.FromPartialObservation(1, [],
            Slots(ladybug), Slots(four, five), 8000);
        battle.MonsterFaceDown[0, 0] = battle.DefensePosition[0, 0] = true;
        check(battle.BeginBattle(out _) && battle.Attack(0, 0, out _) &&
              battle.LastMonsterWipe is { Caster: 0, TotalDestroyed: 1 } &&
              battle.Graveyard(0).SequenceEqual([ladybug]) && battle.Graveyard(1).SequenceEqual([four]) &&
              battle.Monsters[1, 1] == five && battle.Life.SequenceEqual([8000, 8000]),
            "Ladybug: destroys the attacking Level 4 after damage, then leaves by battle once");

        var empty = DemoDuel.FromPartialObservation(0, [], Slots(ladybug), Slots(), 8000);
        empty.MonsterFaceDown[0, 0] = true;
        check(empty.RevealMonsterByEffect(0, 0, out _) &&
              empty.LastMonsterWipe is { TotalDestroyed: 0 } &&
              empty.PendingFlipTarget is null && empty.Monsters[0, 0] == ladybug,
            "Ladybug: external reveal with no matches resolves without a prompt");
    }

    private static void RunSkelengel(Action<bool, string> check)
    {
        var angel = Monster(539, 500, 900, 400, level: 2);
        var attacker = Monster(110, 114, 1300, 1000);
        var accept = DemoDuel.FromPartialObservation(1, [], Slots(angel), Slots(attacker), 8000,
            side0Deck: [attacker]);
        accept.MonsterFaceDown[0, 0] = accept.DefensePosition[0, 0] = true;
        check(accept.BeginBattle(out _) && accept.Attack(0, 0, out _) &&
              accept.PendingEffectDecision is { Owner: 0, Kind: EffectDecisionKind.DrawOneOnFlip } &&
              accept.IsMarkedForBattleDestruction(0, 0) && !accept.EndBattle(out _) &&
              accept.HandFor(0).Count == 0 && accept.HandFor(1).Count == 0,
            "Skelengel: owner gets optional draw before the end of Damage Step");
        long id = accept.PendingEffectDecision!.Id;
        check(!accept.ResolveEffectDecision(id + 1, EffectDecisionAnswer.Accept, out _) &&
              accept.ResolveEffectDecision(id, EffectDecisionAnswer.Accept, out _) &&
              accept.HandFor(0).SequenceEqual([attacker]) && accept.DeckCount(0) == 0 &&
              accept.Graveyard(0).SequenceEqual([angel]) && accept.PendingEffectDecision is null &&
              !accept.IsMarkedForBattleDestruction(0, 0) &&
              !accept.ResolveEffectDecision(id, EffectDecisionAnswer.Accept, out _),
            "Skelengel: accept consumes the decision exactly once, draws for the owner and completes battle");

        var decline = DemoDuel.FromPartialObservation(0, [], Slots(angel), Slots(), 8000,
            side0Deck: [attacker]);
        decline.MonsterFaceDown[0, 0] = true;
        check(decline.RevealMonsterByEffect(0, 0, out _) &&
              decline.PendingEffectDecision is { } offer &&
              decline.ResolveEffectDecision(offer.Id, EffectDecisionAnswer.Decline, out _) &&
              decline.DeckSnapshot(0).SequenceEqual([attacker]) && decline.Hand.Count == 0,
            "Skelengel: external reveal can be declined without changing the deck");

        var empty = DemoDuel.FromPartialObservation(0, [], Slots(angel), Slots(), 8000);
        empty.MonsterFaceDown[0, 0] = true;
        check(TurnFixture.ChangePosition(empty, 0, out _) &&
              empty.PendingEffectDecision is null && !empty.GameOver,
            "Skelengel: an empty deck suppresses the optional draw");

        var trap = new Card(611, 1425, "Torrential Tribute", "", 21u << 20);
        var response = DemoDuel.FromPartialObservation(0, [trap], Slots(), Slots(angel), 8000,
            side1Deck: [attacker]);
        response.MonsterFaceDown[1, 0] = response.DefensePosition[1, 0] = true;
        check(TurnFixture.SetFromHand(response, 0, out _), "Skelengel: set summon response fixture");
        response.NextTurn();
        check(TurnFixture.ChangePosition(response, 0, out _) && response.PendingSummonResponse is not null &&
              response.PendingEffectDecision is null && response.ActivateSummonTrap(0, 0, out _) &&
              response.Graveyard(1).SequenceEqual([angel]) &&
              response.PendingEffectDecision is { Owner: 1, Kind: EffectDecisionKind.DrawOneOnFlip } &&
              new CpuDuelController(1).Step(response) is { Status: CpuStepStatus.Acted, Action: CpuAction.Decision } &&
              response.HandFor(1).SequenceEqual([attacker]),
            "Skelengel: existing summon response resolves before the queued draw, including the CPU path");
    }
}
