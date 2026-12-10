using Joey.Core;

/// <summary>
/// 005921C0 (joey_pc.exe db8fe7b7…): the materials leave (state 100) before 005ADB10 asks the position (window 0xF7).
/// With no position in the intent, the queue sends the spell and materials, then pauses on a SummonPosition decision.
/// </summary>
internal static class FusionPositionChecks
{
    static Card Monster(ushort id, bool fusion = false) =>
        new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | (fusion ? 2u << 18 : 0) | (50u << 9));

    public static void Run(Action<bool, string> check)
    {
        foreach (var answer in new[] { EffectDecisionAnswer.Accept, EffectDecisionAnswer.Decline })
        {
            var spell = new Card(1003, 1003, "Polymerization", "", 22u << 20);
            Card baby = Monster(3), wizard = Monster(15), filler = Monster(25), thousand = Monster(68, fusion: true);
            var d = Duel.FromPartialObservation(0, [spell, baby, filler], [wizard, null, null, null, null],
                new Card?[5], 8000, side0FusionDeck: [thousand]);
            var q = d.CreatePrimitiveActionQueue();
            check(d.Submit(new BeginFusionSelectionIntent(DuelZone.Hand, 0), out _) &&
                  d.PendingFusionSummon is { Options.Count: 1 }, "Fusion position: fixture");
            var request = d.PendingFusionSummon!;
            check(d.Submit(new FusionSummonIntent(0, [.. request.Options[0].SuggestedMaterials
                .Select(m => new FusionMaterialRef(m.Zone, m.Index))], null), out string why),
                "Fusion position: admitted without a position (" + why + ")");
            for (int tick = 0; tick < 100 && q.IsBusy && q.PendingDecision is null; tick++) q.Tick();
            var ask = q.PendingDecision;
            check(ask is { Kind: EffectDecisionKind.SummonPosition, Owner: 0, DefenseFaceDown: false } &&
                  ask.Source.Id == thousand.Id && d.Graveyard(0).Count == 3 &&
                  Enumerable.Range(0, 5).All(z => d.Monsters[0, z] is null) && d.FusionDeck(0).Count == 1,
                "Fusion position: asked after the spell and both materials reach the Graveyard, before the summon");
            check(q.SubmitDecision(ask!.Id, answer), "Fusion position: answer admitted");
            for (int tick = 0; tick < 100 && q.IsBusy; tick++) q.Tick();
            bool defense = answer == EffectDecisionAnswer.Decline;
            check(!q.IsBusy && q.Fault is null && d.FusionDeck(0).Count == 0 &&
                  Enumerable.Range(0, 5).Count(z => d.Monsters[0, z]?.Id == thousand.Id &&
                      d.DefensePosition[0, z] == defense && !d.MonsterFaceDown[0, z]) == 1,
                $"Fusion position: {(defense ? "Defense summons it face-up in Defense" : "Attack summons it in Attack")}");
        }
    }
}
