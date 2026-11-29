using Joey.Core;
using Joey.Lab;
using System.Text.Json;

internal static class QueuedDirectAttackChecks
{
    private sealed class Gate : IPresentationGate
    {
        public bool Release {get;set;}
        public bool CanAdvance=>true;
        public bool CanComplete(QueuedDuelCommand command,CommandResult result)=>Release;
    }
    private static Card Monster(int attack,ushort id=24)=>new(id,id,"Fixture","",(3u<<20)|(4u<<25)|((uint)(attack/10)<<9));
    private static Card?[] Slots(Card? c=null)=>[null,null,c,null,null];
    private static void CheckQueuedAttackResponses(Action<bool, string> check)
    {
        const ushort MagicCylinder = 1214, NegateAttack = 960;
        var attacker = Monster(1400);
        foreach (ushort id in new[] { MagicCylinder, NegateAttack })
        foreach (int responder in new[] { 0, 1 })
        foreach (bool pass in new[] { false, true })
        {
            var trap = new Card(id, id, "Attack Trap", "", 21u << 20);
            bool endsBattle = !pass && id == NegateAttack;
            int side = 1 - responder;
            var duel = DemoDuel.FromPartialObservation(responder, [trap, trap],
                side == 0 ? Slots(attacker) : Slots(), side == 1 ? Slots(attacker) : Slots(), 8000);
            var gate = new Gate { Release = true };
            var console = new DuelConsoleSession(duel, gate);
            var queue = console.Queue;
            check(TurnFixture.SetFromHand(duel, 0, out _) && TurnFixture.SetFromHand(duel, 0, out _) &&
                TurnFixture.End(duel, out _) && TurnFixture.Battle(duel, true, out _), "Queued Trap fixture");
            gate.Release = false;
            check(console.Execute("attack 2 direct").Enqueued &&
                duel.DescribeActionPresentation(queue.Trace.Last().Entry.Command) is null,
                "A possible response suppresses the attack cue until the attack resolves");
            queue.Tick();
            check(queue.Active?.Command is DeclareDirectAttackCommand &&
                AttackWindowFixture.Question(queue) is null && duel.Life.SequenceEqual([8000, 8000]),
                "Declaration gate precedes the response window");

            gate.Release = true;
            AttackWindowFixture.RunToQuestion(queue);
            var question = AttackWindowFixture.Question(queue);
            check(console.HasPendingChoice && question is { Choices.Count: 2,
                    Prompt.Event: ActivationPromptEvent.BattleDeclared } && question.Owner == responder &&
                console.Execute("choices").Message.Contains(id.ToString()) &&
                !console.Execute("battle end").Success &&
                !duel.TryQueueAttack(2, -1, out _) &&
                !console.Execute($"decision {question.Id} accept {side} 0").Success,
                "One question lists both Set copies and rejects a new declaration and a wrong-owner pick");

            check(question is not null && console.Execute(pass ? $"decision {question.Id} decline"
                    : $"decision {question.Id} accept {responder} 0").Success,
                "The responder answers through the queue decision");
            gate.Release = false;
            for (int tick = 0; tick < 5 && queue.Active is null; tick++) queue.Tick();
            var preview = queue.Active is { } shown ? duel.DescribeActionPresentation(shown.Command) : null;
            check(pass ? preview is { Kind: ActionPresentationKind.DirectAttack, DeclarationOrigin: ActionOrigin.Console }
                    : preview?.Kind == ActionPresentationKind.Activate,
                "A pass shows the declared attack; an activation shows the picked card turning face-up");
            check(duel.Life.SequenceEqual([8000, 8000]) && duel.Spells[responder, 0] == trap,
                "The presentation gate precedes spend and damage");
            gate.Release = true;
            if (!pass)
            {
                AttackWindowFixture.RunToQuestion(queue);
                check(AttackWindowFixture.Question(queue) is { Owner: var chainer, Choices.Count: 1,
                        Prompt: { Event: ActivationPromptEvent.ChainLink, ChainedTo: { } linked } } && chainer == responder &&
                    linked == trap && AttackWindowFixture.Pass(queue),
                    "The other copy is offered as a chain to the first; declining resolves the chain");
            }
            Drain(queue);
            var calculations = ActionTraceProjection.ReadExecuted(queue.Trace)
                .Where(row => row.BattleCalculation is not null).ToArray();
            check(pass
                ? calculations.Length == 1 && calculations[0].Command == "ContinueAttackCommand" &&
                  calculations[0].BattleCalculation is { Defender: null, RequestedDirectDamage: 1400,
                      Attacker: { Slot: 2, Attack: 1400 } }
                : calculations.Length == 0, "A09 records continued direct attacks, not cancelled attacks");
            int expectedDamage = endsBattle ? 0 : 1400;
            check(duel.Life[pass ? responder : side] == 8000 - expectedDamage &&
                duel.Life[pass ? side : responder] == 8000 &&
                duel.Phase == (endsBattle ? DemoPhase.Main : DemoPhase.Battle) &&
                duel.Monsters[side, 2] == attacker && duel.Spells[responder, 1] == trap &&
                (pass ? duel.Spells[responder, 0] == trap
                    : duel.Spells[responder, 0] is null && duel.Graveyard(responder).SequenceEqual([trap])) &&
                queue.Trace.Count(entry => entry.Stage == ActionTraceStage.Completed &&
                    entry.Entry.Command is ChangeBattlePhaseCommand { EnterBattle: false } &&
                    entry.Result?.Outcome == CommandOutcome.Applied) == (endsBattle ? 1 : 0) &&
                !duel.TryQueueDirectAttack(2, out _) && !duel.TryQueueBattlePhaseChange(true, out _) &&
                !console.HasPendingChoice,
                "Pass resumes the same attack, Cylinder reflects once and Negate Attack ends battle without damage");
        }
    }

    private static void Drain(ActionQueue queue)
    {
        for (int i = 0; i < 40 && queue.IsBusy; i++) queue.Tick();
        if (queue.IsBusy) throw new InvalidOperationException("Attack response queue did not drain.");
    }

    private static void CheckSetBackRow(Action<bool, string> check)
    {
        var setSpell = new Card(1010, 1010, "Pot of Greed", "", 22u << 20);
        var setTrap = new Card(1002, 1002, "Trap Hole", "", 21u << 20);
        var attackingSideTrap = new Card(1214, 1214, "Magic Cylinder", "", 21u << 20);
        foreach (int side in new[] { 0, 1 })
        {
            int responder = 1 - side;
            var attacker = Monster(1400);
            var duel = DemoDuel.FromPartialObservation(responder, [setSpell, setTrap],
                side == 0 ? Slots(attacker) : Slots(), side == 1 ? Slots(attacker) : Slots(), 8000,
                side0Deck: side == 0 ? [attackingSideTrap] : [],
                side1Deck: side == 1 ? [attackingSideTrap] : []);
            var queue = duel.Actions;
            check(TurnFixture.SetFromHand(duel, 0, out _) && TurnFixture.SetFromHand(duel, 0, out _) && TurnFixture.End(duel, out _) &&
                duel.TryQueueTurnDraw(out _, ActionOrigin.Test), "Both sides prepare back-row cards");
            Drain(queue);
            check(TurnFixture.SetFromHand(duel, 0, out _) && TurnFixture.Battle(duel, true, out _), "Both sides set back-row cards");
            int baseline = queue.Trace.Count;
            duel.SpellFaceDown[responder, 0] = false;
            check(duel.UnsupportedBattleBlocker(side, 2, null) is null && queue.Trace.Count == baseline,
                "A06 a face-up Spell/Trap no longer blocks the queued battle");
            duel.SpellFaceDown[responder, 0] = true;
            check(duel.TryQueueDirectAttack(2, out _), "Direct attack admits both sides' Set cards");
            Drain(queue);
            check(duel.Life[responder] == 6600 && AttackWindowFixture.Question(queue) is null &&
                duel.Spells[side, 0] == attackingSideTrap && duel.SpellFaceDown[side, 0] &&
                duel.Spells[responder, 0] == setSpell && duel.SpellFaceDown[responder, 0] &&
                duel.Spells[responder, 1] == setTrap && duel.SpellFaceDown[responder, 1],
                "Set cards keep their identity and only eligible opposing Traps can respond");
        }
    }

    private static void CheckFieldSpellDamage(Action<bool, string> check)
    {
        var yami = new Card(334, 334, "Yami", "", 22u << 20);
        foreach (int side in new[] { 0, 1 })
        {
            int responder = 1 - side;
            var attacker = Monster(1400);
            var duel = DemoDuel.FromPartialObservation(responder, [yami],
                side == 0 ? Slots(attacker) : Slots(), side == 1 ? Slots(attacker) : Slots(), 8000);
            var console = new DuelConsoleSession(duel);
            var queue = console.Queue;
            check(console.Execute("activate hand 0").Enqueued, "Active field fixture admits Yami");
            Drain(queue);
            check(duel.TryCaptureCardTarget(responder, DuelZone.FieldSpell, 0, out var fieldTarget),
                "Yami has a tracked occurrence in the Field Zone");
            check(TurnFixture.End(duel, out _) && TurnFixture.Battle(duel, true, out _) && duel.AttackValue(side, 2) == 1600,
                "Opposing Yami boosts the Fiend before the direct attack");
            check(duel.TryQueueDirectAttack(2, out _) && duel.Life[responder] == 8000,
                "Field Spell does not prevent read-only attack admission");
            Drain(queue);
            check(duel.Life[responder] == 6400 && duel.ActiveFieldSpell == yami &&
                duel.TryCaptureCardTarget(responder, DuelZone.FieldSpell, 0, out var currentField) &&
                currentField == fieldTarget && AttackWindowFixture.Question(queue) is null,
                "Direct attack uses live field-modified ATK and preserves the Field Spell");
        }
    }

    private static void CheckEquippedDirectAttack(Action<bool, string> check)
    {
        var magePower = new Card(DynamicEquipmentRules.MagePower, DynamicEquipmentRules.MagePower,
            "Mage Power", "", 22u << 20);
        const ushort MagicCylinder = 1214, MirrorForce = 1056;
        foreach (int side in new[] { 0, 1 })
        foreach (ushort response in new ushort[] { 0, MagicCylinder, MirrorForce })
        {
            int responder = 1 - side;
            bool pass = response == 0;
            bool wipe = response == MirrorForce;
            ushort trapId = pass ? MagicCylinder : response;
            var trap = new Card(trapId, trapId, "Attack Trap", "", 21u << 20);
            var attacker = Monster(1400);
            var duel = DemoDuel.FromPartialObservation(responder, [magePower, trap],
                side == 0 ? Slots(attacker) : Slots(), side == 1 ? Slots(attacker) : Slots(), 8000,
                equipmentContextResolved: true);
            var console = new DuelConsoleSession(duel);
            var queue = console.Queue;
            check(duel.TryQueueEquipment(DuelZone.Hand, 0, side, 2, out _),
                "Mage Power can equip the opposing monster");
            Drain(queue);
            check(TurnFixture.SetFromHand(duel, 0, out _) && TurnFixture.End(duel, out _) && TurnFixture.Battle(duel, true, out _) &&
                duel.AttackValue(side, 2) == 2400 && duel.TryQueueDirectAttack(2, out _),
                "Equipped direct attack admits the current ATK and the Set response");
            AttackWindowFixture.RunToQuestion(queue);
            check(AttackWindowFixture.Question(queue) is { Choices: [{ Zone: DuelZone.SpellTrap }] } question &&
                duel.TryCaptureCardTarget(responder, DuelZone.SpellTrap, 1, out var setTrap) && question.Choices[0] == setTrap &&
                console.Execute(pass ? $"decision {question.Id} decline" : $"decision {question.Id} accept {responder} 1").Success,
                "The linked Equip does not appear as an attack response");
            Drain(queue);

            check(duel.Life[side] == (response == MagicCylinder ? 5600 : 8000) &&
                duel.Life[responder] == (pass ? 5600 : 8000) &&
                (wipe ? duel.Graveyard(side).SequenceEqual([attacker]) &&
                    duel.Graveyard(responder).SequenceEqual([magePower, trap]) && // the link leaves after resolving
                    duel.EquipmentCards.Count == 0 && duel.Spells[responder, 0] is null :
                    duel.Monsters[side, 2] == attacker && duel.Spells[responder, 0] == magePower &&
                    duel.EquipmentCards.Count == 1),
                "Direct damage and Cylinder use equipped ATK; Mirror Force cleans up the original link");
        }
    }

    public static void Run(Action<bool,string> check)
    {
        CheckQueuedAttackResponses(check);
        CheckSetBackRow(check);
        CheckFieldSpellDamage(check);
        CheckEquippedDirectAttack(check);
        var d=DemoDuel.FromPartialObservation(1,[],Slots(),Slots(Monster(1400)),8000);
        var gate=new Gate();var q=d.CreatePrimitiveActionQueue(gate);
        check(!d.TryQueueDirectAttack(2,out _),"A05.7 Main Phase rejects attack");
        gate.Release=true;
        check(TurnFixture.Battle(d, true, out _), "A05.7 queued phase entry");
        gate.Release=false;
        int baseline=q.Trace.Count;
        check(d.TryQueueDirectAttack(2,out _),"A05.7 Battle attack admitted");
        check(d.Life[0]==8000,"A05.7 admission read only");
        q.Tick();q.Tick();
        check(d.Life[0]==8000 && q.Active?.Command is DeclareDirectAttackCommand && q.PendingCount==1,
            "A05.7 declaration waits at gate before damage");
        gate.Release=true;
        q.Tick();gate.Release=false;q.Tick();
        check(d.Life[0]==6600 && q.Active?.Command is DamageCommand,"A05.7 one separate damage mutation");
        q.Tick();check(d.Life[0]==6600,"A05.7 no repeated damage while stalled");
        gate.Release=true;q.Tick();
        var rows=ActionTraceProjection.ReadExecuted(q.Trace.Skip(baseline));
        check(!q.IsBusy && rows.Count==2 && rows[0].Args!.SequenceEqual(new ushort[]{0x8034,2,1,0}) &&
            rows[1].Args!.SequenceEqual(new ushort[]{0x43,1400,0,1}) &&
            !d.TryQueueDirectAttack(2,out _),"A05.7 declaration/damage and once-per-turn");
        foreach(var enemy in new[]{false,true})
        {
            var blocked=DemoDuel.FromPartialObservation(1,[],Slots(enemy?Monster(1000):null),
                Slots(Monster(1000,BattleDamageEffectRules.DrillBug)),8000, checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
            var bq=blocked.CreatePrimitiveActionQueue();
            // A06 denylist: an effect monster attacks; an unqueued after-damage effect just does not occur.
            check(blocked.TryQueueDirectAttack(2,out _) != enemy && (enemy ? bq.Trace.Count==0 : bq.IsBusy),
                "A05.7 opposing monster blocks the direct attack; the effect monster itself does not");
        }
        var stale=DemoDuel.FromPartialObservation(1,[],Slots(),Slots(Monster(1000)),8000, checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
        var sq=stale.CreatePrimitiveActionQueue();
        check(stale.TryQueueDirectAttack(2,out _),"A05.7 stale admitted");
        stale.Monsters[1,2]=null; // fixture-only invalidation
        sq.Tick();
        check(stale.Life[0]==8000 && sq.Trace.Last().Result?.Outcome==CommandOutcome.Skipped &&
            ActionTraceProjection.ReadExecuted(sq.Trace).Single().Mapping=="non_applied","A05.7 stale attack not projected");
        var zero=DemoDuel.FromPartialObservation(1,[],Slots(),Slots(Monster(0)),8000, checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
        var zq=zero.CreatePrimitiveActionQueue();
        check(zero.TryQueueDirectAttack(2,out _),"A05.7 zero ATK declaration");
        zq.Tick();
        check(!zq.IsBusy && zero.Life[0]==8000 && ActionTraceProjection.ReadExecuted(zq.Trace).Count==1,
            "A05.7 zero damage emits no LP command");
        var lethal=DemoDuel.FromPartialObservation(1,[],Slots(),Slots(Monster(1400)),8000, checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
        lethal.Life[0]=1000;var lq=lethal.CreatePrimitiveActionQueue();
        lethal.TryQueueDirectAttack(2,out _);lq.Tick();lq.Tick();
        check(lethal.Winner==1 && lethal.Life[0]==0 && !lq.IsBusy,"A05.7 lethal attack completes");
        using var output=new StringWriter();using var error=new StringWriter();
        check(ActionTraceExport.RunBattlePilot([],output,error)==0,"A05.7 battle pilot CLI");
        using var json=JsonDocument.Parse(output.ToString());
        var mapped=json.RootElement.GetProperty("rows").EnumerateArray().Where(x=>x.GetProperty("mapping").GetString()=="mapped")
            .Select(x=>x.GetProperty("args")[0].GetInt32()).ToArray();
        check(mapped.SequenceEqual([0x8061,0x80CE,0x8034,0x43]),"A05.7 draw summon attack damage order");
    }
}
