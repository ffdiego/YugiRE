using Joey.Core;

/// <summary>
/// Ritual spell primary callback 005999D0 (joey_pc.exe db8fe7b7…): the spell is spent, each offered monster is paid
/// at once (005995E0) among the cards 00599140 allows, and only then 005ADB10 asks the position.
/// </summary>
internal static class RitualOrderChecks
{
    static Card Monster(ushort id, int level, int category = 0) =>
        new(id, id, $"Monster {id}", "", (3u << 20) | ((uint)level << 25) | ((uint)category << 18));

    public static void Run(Action<bool, string> check)
    {
        // 00599570 / 00599140 rules: exact match, no superfluous card, completion still possible.
        check(Duel.RitualPickLegal(5, 5, Duel.RitualNoOffer, []) &&
              !Duel.RitualPickLegal(4, 5, 3, [5]) &&
              Duel.RitualPickLegal(3, 8, Duel.RitualNoOffer, [5, 4]) &&
              !Duel.RitualPickLegal(8, 5, 2, []) &&
              Duel.RitualPickLegal(1, 8, Duel.RitualNoOffer, [4, 3]) &&
              !Duel.RitualPickLegal(1, 8, Duel.RitualNoOffer, [4, 2]),
            "Ritual picks: 00599140 refuses superfluous or uncompletable offers");

        var spell = new Card(670, 670, "Ritual spell", "", 22u << 20);
        Card ritual = Monster(359, 8, 3), five = Monster(29, 5), four = Monster(28, 4), three = Monster(30, 3);
        var d = Duel.FromPartialObservation(0, [spell, ritual, five, four], [three, null, null, null, null],
            new Card?[5], 8000, equipmentContextResolved: true);
        var q = d.CreatePrimitiveActionQueue();
        string why = "no spell target";
        check(d.TryCaptureCardTarget(0, DuelZone.Hand, 0, out var spellTarget) &&
              d.Submit(new BeginRitualSummonIntent(spellTarget), out why),
            "Ritual order: admitted with no materials (" + why + ")");

        long answered = -1;
        PendingEffectDecision? Next()
        {
            for (int tick = 0; tick < 100 && q.IsBusy && (q.PendingDecision is null || q.PendingDecision.Id == answered);
                 tick++) q.Tick();
            answered = q.PendingDecision?.Id ?? -1;
            return q.PendingDecision;
        }

        var first = Next();
        check(first is { Kind: EffectDecisionKind.RitualTribute, RitualRequiredLevel: 8, RitualRemainingLevel: 8,
                  Choices.Count: 3 } && first.Source.Id == ritual.Id && d.Graveyard(0).Count == 1 &&
              d.Monsters[0, 0] == three,
            "Ritual order: the spell is spent before the first offer; the Ritual monster is not offered");
        var fieldThree = first!.Choices!.First(c => c.Zone == DuelZone.Monster);
        check(q.SubmitDecision(first.Id, EffectDecisionAnswer.Accept, fieldThree), "Ritual order: field offer admitted");

        var second = Next();
        check(second is { Kind: EffectDecisionKind.RitualTribute, RitualRemainingLevel: 5, Choices.Count: 1 } &&
              d.Monsters[0, 0] is null && d.Graveyard(0).Count == 2 &&
              d.TryResolveCardTarget(second.Choices![0], out _, out var only) && only == five,
            "Ritual order: the offer is paid at once; a 4 would leave 1 star that no card can match without excess");
        check(q.SubmitDecision(second!.Id, EffectDecisionAnswer.Accept, second.Choices![0]),
            "Ritual order: hand offer admitted");

        var position = Next();
        check(position is { Kind: EffectDecisionKind.SummonPosition } && position.Source.Id == ritual.Id &&
              d.Graveyard(0).Count == 3 && d.Hand.Contains(ritual) && d.Hand.Contains(four),
            "Ritual order: the position is asked after the last offer, before the summon");
        check(q.SubmitDecision(position!.Id, EffectDecisionAnswer.Decline), "Ritual order: position admitted");
        for (int tick = 0; tick < 100 && q.IsBusy; tick++) q.Tick();
        check(!q.IsBusy && q.Fault is null && d.Monsters[0, 0] == ritual && d.DefensePosition[0, 0] &&
              !d.MonsterFaceDown[0, 0] && !d.Hand.Contains(ritual),
            "Ritual order: the Ritual monster arrives face-up in Defense on the first free zone");
    }
}
