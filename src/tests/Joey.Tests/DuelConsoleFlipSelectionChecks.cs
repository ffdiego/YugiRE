using System.Text.Json;
using Joey.Core;

internal static class DuelConsoleFlipSelectionChecks
{
    private static Card Monster(ushort id) => new(id,id,"Fixture","",(15u<<20)|(4u<<25)|(100u<<9)|80u);
    private static Card Spell(ushort id, int type=22) => new(id,id,"Fixture","",(uint)type<<20);
    private static Card?[] Slots(params Card[] cards) =>
        Enumerable.Range(0,5).Select(i=>i<cards.Length?cards[i]:null).ToArray();

    private sealed class Gate : IPresentationGate
    {
        public bool CanAdvance => true;
        public bool Release { get; set; } = true;
        public bool CanComplete(QueuedDuelCommand command, CommandResult result) =>
            command.Command is not (DestroyCommand or ReturnToHandCommand) || Release;
    }

    private static DuelScriptStep Run(DuelConsoleSession console, params string[] lines)
    {
        var script = new DuelConsoleScript(console, lines);
        for (int i=0;i<200;i++)
        {
            var step=script.Advance();
            if (step.Status is DuelScriptStatus.Completed or DuelScriptStatus.Failed or DuelScriptStatus.WaitingForDecision)
                return step;
            if (console.Queue.IsBusy) console.Queue.Tick();
        }
        throw new InvalidOperationException("FLIP script did not finish.");
    }

    private static void Drain(ActionQueue q)
    {
        for (int i=0;i<200 && q.IsBusy;i++) q.Tick();
        if (q.IsBusy) throw new InvalidOperationException("FLIP queue did not drain.");
    }

    public static void Run(Action<bool,string> check)
    {
        // Card-class FLIPs (A10): Man-Eater Bug destroys, Hane-Hane returns to the hand.
        foreach (int side in new[]{0,1})
        foreach (ushort id in new ushort[]{500,540})
        {
            int enemy=1-side;
            var own=Slots(Monster(id),Monster(24));
            var foe=Slots(Monster(25));
            var d=Duel.FromPartialObservation(side,[],side==0?own:foe,side==1?own:foe,8000);
            d.MonsterFaceDown[side,0]=d.DefensePosition[side,0]=true;
            var console=new DuelConsoleSession(d,new Gate());
            var waiting=Run(console,"flip 0","damage 200 1");
            check(waiting.Status==DuelScriptStatus.WaitingForDecision && waiting.Message.Contains("select-flip") &&
                d.Life[1]==8000 && console.HasPendingChoice,"A06 FLIP pauses before unrelated input");
            using (var trace=JsonDocument.Parse(console.Execute("trace").Message))
                check(!trace.RootElement.GetProperty("complete").GetBoolean(),"A06 unanswered FLIP trace incomplete");
            int count=console.Queue.Trace.Count;
            check(console.Execute("choices").Message.Contains($"{enemy} 0: 25") &&
                !console.Execute("damage 200 1").Success &&
                !console.Execute("select-flip 2 0").Success &&
                !console.Execute("select-flip decline").Success &&
                console.Queue.Trace.Count==count,"A06 read-only candidates and rejected inputs");
            check(d.TryCaptureCardTarget(enemy,DuelZone.Monster,0,out var target),"Track FLIP target");
            check(console.Execute($"select-flip {enemy} 0").Enqueued && d.Monsters[enemy,0] is not null,"A06 admission does not mutate");
            Drain(console.Queue);
            check(!console.HasPendingChoice && d.Monsters[side,1] is not null &&
                d.TryCaptureCardTarget(enemy,id==500?DuelZone.Graveyard:DuelZone.Hand,0,out var moved) &&
                moved.Occurrence==target.Occurrence,"A06 FLIP preserves physical identity and destination");
            check(Run(console,"damage 200 1","state").Status==DuelScriptStatus.Completed && d.Life[1]==7800,"A06 script resumes");
        }

        var optional=Duel.FromPartialObservation(0,[],Slots(Monster(601)),Slots(Monster(24)),8000);
        optional.MonsterFaceDown[0,0]=optional.DefensePosition[0,0]=true;
        var optionalConsole=new DuelConsoleSession(optional);
        // Penguin Soldier asks first (dlg 0x73): declining the question returns nothing.
        check(Run(optionalConsole,"flip 0").Status==DuelScriptStatus.WaitingForDecision &&
            optionalConsole.Queue.PendingDecision is { } penguinAsk &&
            Run(optionalConsole,$"decision {penguinAsk.Id} decline").Status==DuelScriptStatus.Completed &&
            optional.Monsters[1,0] is not null,"A06 optional FLIP may choose zero");

        foreach (ushort id in new ushort[]{585,1521})
        foreach (int side in new[]{0,1})
        {
            int enemy=1-side;
            var d=Duel.FromPartialObservation(enemy,[Spell(332),Spell(1056,21)],
                side==0?Slots(Monster(id)):Slots(),side==1?Slots(Monster(id)):Slots(),8000);
            var console=new DuelConsoleSession(d);
            check(TurnFixture.SetFromHand(d, 0,out _) && TurnFixture.SetFromHand(d, 0,out _),"A06 pair setup");
            TurnFixture.Advance(d);
            d.MonsterFaceDown[side,0]=d.DefensePosition[side,0]=true;
            check(Run(console,"flip 0").Status==DuelScriptStatus.WaitingForDecision &&
                console.Execute("choices").Message.Contains($"{enemy} field: hidden"),"A06 pair lists FIELD separately");
            int count=console.Queue.Trace.Count;
            // Card-class pair (A10): two successive Spell/Trap picks with select-flip.
            check(!console.Execute($"select-flip {enemy} st 3").Success &&
                !console.Execute("select-flip decline").Success &&
                console.Queue.Trace.Count==count,"A06 pair requires legal targets");
            check(Run(console,$"select-flip {enemy} field").Status==DuelScriptStatus.WaitingForDecision &&
                !console.Execute("choices").Message.Contains($"{enemy} field"),"A06 pair: the second pick excludes the first");
            check(Run(console,$"select-flip {enemy} st 0","state").Status==DuelScriptStatus.Completed &&
                !console.HasPendingChoice && d.FieldSpells[enemy] is null && d.Spells[enemy,0] is null &&
                (id==585?d.Graveyard(enemy):d.HandFor(enemy)).Select(c=>c.Id).Order().SequenceEqual(new ushort[]{332,1056}),
                "A06 pair uses queued FIELD and S/T movements");
        }
    }
}
