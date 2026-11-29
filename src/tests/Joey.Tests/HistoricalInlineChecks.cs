// Historical inline sandbox checks moved out of Program.cs; retired from
// compilation in C12 (they exercised removed direct resolvers). Baseline only.
internal static class HistoricalInlineChecks
{
    public static void Run(Action<bool, string> Check)
    {
        var weak = new Card(1, 1, "Weak", "", (1u << 20) | (4u << 25) | (100u << 9));
        var strong = new Card(2, 2, "Strong", "", (1u << 20) | (4u << 25) | (200u << 9));
        var sparks = new Card(3, 342, "Sparks", "", 21u << 20);
        var ookazi = new Card(4, 345, "Ookazi", "", 21u << 20);
        var demo = new DemoDuel([weak, strong, weak, strong, weak, sparks, ookazi]);
        Check(!TurnFixture.Summon(demo, 0, 0, 0, false, out _) && demo.Hand.Count == 5, "Reject incompatible zone without hand mutation");
        Check(!TurnFixture.Summon(demo, 0, 1, 0, true, out _), "Reject inactive side");
        Check(!TurnFixture.Summon(demo, 0, 0, 5, true, out _), "Reject invalid zone");
        Check(TurnFixture.Summon(demo, 1, 0, 0, true, out _) && demo.Hand.Count == 4, "Summon from hand");
        Check(!TurnFixture.Summon(demo, 0, 0, 1, true, out _), "Only one demo normal summon per turn");
        Check(!demo.BeginBattle(out _), "No first-turn battle");
        Check(demo.Draw(out _) && demo.Hand.Count == 5 && demo.DeckCount(0) == 3, "Draw conserves deck and hand cards");
        Check(!demo.Draw(out _), "No second draw same turn");
        Check(demo.Play(2, out _) && demo.Life[1] == 7800 && demo.Graveyard(0).Count == 1, "Sparks damages opponent and enters graveyard");
        Check(demo.Play(2, out _) && demo.Life[1] == 7000, "Ookazi damages opponent by 800");
        Check(!demo.Play(0, out _), "Unsupported effects leave cards in hand");
        demo.NextTurn();
        Check(demo.ActivePlayer == 1 && demo.Hand.Count == 5, "Turns expose the active local player's hand");
        Check(TurnFixture.Summon(demo, 0, 1, 0, true, out _) && demo.BeginBattle(out _), "Other player can summon and enter battle");
        Check(!demo.Attack(0, -1, out _), "Monsters block direct attack");
        Check(demo.Attack(0, 0, out _) && demo.Life[1] == 6000 && demo.Monsters[1, 0] == null && demo.Monsters[0, 0] == strong, "Weaker attacker destroyed and owner takes difference");
        demo.NextTurn();
        Check(demo.BeginBattle(out _) && demo.Attack(0, -1, out _) && demo.Life[1] == 4000, "Direct attack damages LP");
        Check(!demo.Attack(0, -1, out _), "Attacker cannot attack twice");
        Check(demo.EndBattle(out _) && demo.IsMainPhase2 && !demo.CanDraw &&
              !demo.CanBeginBattle && !demo.CanAttack(0) && !demo.EndBattle(out _),
              "Main Phase 2 follows Battle without reopening attacks or the normal draw");
        demo.NextTurn();
        Check(!demo.IsMainPhase2 && demo.CanDraw && demo.CanBeginBattle,
              "Next turn restores its own draw and Battle Phase eligibility");
        var equal = new DemoDuel([weak, weak, weak]);
        TurnFixture.Summon(equal, 0, 0, 0, true, out _); equal.NextTurn(); TurnFixture.Summon(equal, 0, 1, 0, true, out _); equal.BeginBattle(out _);
        Check(equal.Attack(0, 0, out _) && equal.Monsters[0, 0] == null && equal.Monsters[1, 0] == null && equal.Life[0] == 8000, "Equal attack destroys both without damage");
        var zero = new Card(20, 20, "Zero ATK test monster", "", (1u << 20) | (4u << 25));
        var zeroBattle = new DemoDuel([zero, zero, zero]);
        TurnFixture.Summon(zeroBattle, 0, 0, 0, true, out _); zeroBattle.NextTurn(); TurnFixture.Summon(zeroBattle, 0, 1, 0, true, out _); zeroBattle.BeginBattle(out _);
        Check(zeroBattle.Attack(0, 0, out _) && zeroBattle.Monsters[0, 0] != null && zeroBattle.Monsters[1, 0] != null && zeroBattle.Graveyard(0).Count == 0 && zeroBattle.Graveyard(1).Count == 0 && zeroBattle.Life[0] == 8000 && zeroBattle.Life[1] == 8000, "Native zero-ATK tie preserves both monsters and LP");
        Check(!zeroBattle.Attack(0, 0, out _), "Zero-damage attack still spends the attack allowance");
        var winning = new DemoDuel([strong, weak, weak, sparks, ookazi]);
        TurnFixture.Summon(winning, 0, 0, 0, true, out _); winning.NextTurn(); TurnFixture.Summon(winning, 0, 1, 0, true, out _); winning.NextTurn(); winning.BeginBattle(out _);
        // Change the defender fixture to exercise the winning-attacker branch explicitly.
        winning.Monsters[1, 0] = weak;
        Check(winning.Attack(0, 0, out _) && winning.Life[1] == 7000 && winning.Graveyard(1).Count == 1 && winning.Monsters[0, 0] == strong, "Stronger attacker destroys defender and damages opponent");
        var lethal = new DemoDuel([weak, strong, weak, ookazi]);
        lethal.Life[1] = 500;
        Check(lethal.Play(3, out _) && lethal.Life[1] == 0 && lethal.Winner == 0, "Spell damage saturates at zero and declares winner");
        int finalTurn = lethal.Turn; lethal.NextTurn();
        Check(lethal.Turn == finalTurn && !lethal.BeginBattle(out _), "Game over locks turn and battle progression");
        foreach (int defense in new[] { 500, 1000, 2000 })
        {
            var wall = new Card(7, 7, "Wall", "", (1u << 20) | (4u << 25) | (uint)(defense / 10));
            var defenseDuel = new DemoDuel([weak, wall, weak]);
            TurnFixture.Summon(defenseDuel, 0, 0, 0, true, out _); defenseDuel.NextTurn(); TurnFixture.Summon(defenseDuel, 1, 1, 0, true, out _);
            defenseDuel.NextTurn(); defenseDuel.NextTurn(); // Position changes become legal on its next own turn.
            Check(TurnFixture.ChangePosition(defenseDuel, 0, out _) && !TurnFixture.ChangePosition(defenseDuel, 0, out _), $"Defense {defense}: position changes once per turn");
            defenseDuel.BeginBattle(out _);
            Check(!defenseDuel.Attack(0, 0, out _) && !TurnFixture.ChangePosition(defenseDuel, 0, out _), $"Defense {defense}: cannot attack or change position during battle");
            defenseDuel.NextTurn(); defenseDuel.BeginBattle(out _);
            Check(defenseDuel.Attack(0, 0, out _) && defenseDuel.Monsters[0, 0] != null && (defenseDuel.Monsters[1, 0] == null) == (defense < 1000) && defenseDuel.Life[0] == (defense > 1000 ? 7000 : 8000) && defenseDuel.Life[1] == 8000, $"ATK 1000 against DEF {defense}: correct casualties and damage");
        var warrior = new Card(9, 9, "Warrior", "", (15u << 20) | (100u << 9) | 100u);
        var sword = new Card(10, 300, "Legendary Sword", "", 22u << 20);
        var equipped = new DemoDuel([warrior, strong, weak, sword]);
        Check(!equipped.Equip(3, 0, 0, out _) && equipped.Hand.Count == 4, "Cannot equip empty zone; preserve hand");
        TurnFixture.Summon(equipped, 0, 0, 0, true, out _);
        Check(equipped.Equip(2, 0, 0, out _) && equipped.AttackValue(0, 0) == 1300 && equipped.DefenseValue(0, 0) == 1300 && equipped.EquipmentCards.Count == 1, "Sword grants Warrior +300/+300 and occupies a spell zone");
        equipped.NextTurn(); TurnFixture.Summon(equipped, 1, 1, 0, true, out _);
        Check(!equipped.Equip(2, 1, 0, out _) && equipped.Hand.Count == 3, "Sword rejects non-Warrior");
        Check(equipped.Equip(2, 0, 0, out _) && equipped.AttackValue(0, 0) == 1600, "Sword can target enemy Warrior and bonuses stack");
        equipped.BeginBattle(out _); equipped.Attack(0, 0, out _);
        Check(equipped.Monsters[0, 0] == null && equipped.EquipmentCards.Count == 0 && equipped.Graveyard(0).Count == 2 && equipped.Graveyard(1).Count == 1, "Destroyed target cleans both owners' equipment to their graveyards");
        equipped.NextTurn(); TurnFixture.Summon(equipped, 0, 0, 0, true, out _);
        Check(equipped.AttackValue(0, 0) == 2000, "Reused monster slot does not inherit equipment bonus");
        var empty = new DemoDuel([]);
        Check(empty.Draw(out _) && empty.Winner == 1, "Drawing from empty deck ends demo");
        Check(!empty.Draw(out _) && !empty.Play(0, out _), "No actions after game over");
    }
}
