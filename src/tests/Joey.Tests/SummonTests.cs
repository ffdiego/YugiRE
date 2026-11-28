using Joey.Core;

static class SummonTests
{
    public static void OperatorTribute(IReadOnlyList<Card> cards, Action<bool, string> check)
    {
        var fusion = cards.Single(c => c.Id == 812);
        var cerebrus = cards.Single(c => c.Id == 528);
        var duel = new DemoDuel([cerebrus]); duel.NextTurn();
        duel.Life[1] = 400; duel.Monsters[1, 0] = fusion;
        check(TurnFixture.Summon(duel, 0, 1, 0, true, out _, [0]) && duel.Monsters[1, 0] == cerebrus &&
            duel.Graveyard(1).SequenceEqual([fusion]) && duel.Hand.Count == 0 && duel.Life[1] == 400,
            "Operator case: an existing Alligator's Sword Dragon can tribute for Flame Cerebrus without LP cost");
    }
    public static void Run(Action<bool, string> check)
    {
        Card Monster(int level, ushort id = 1) => new(id, id, "Level " + level, "", (1u << 20) | ((uint)level << 25));
        check(Enumerable.Range(1, 8).Select(level => DemoDuel.NormalTributes(Monster(level))).SequenceEqual(new[] { 0, 0, 0, 0, 1, 1, 2, 2 }),
            "Native normal tribute counts at level boundaries");
        check(!new Card(0, 0, "Unused", "", 0).IsMonster && Monster(4).IsMonster,
            "Native monster classification excludes zero class");
        var low = Monster(4);
        foreach (int level in new[] { 5, 6 })
        {
            var high = Monster(level, 2);
            var duel = new DemoDuel([high]); duel.Monsters[0, 0] = low;
            var tributeEvents = new List<DemoMonsterTribute>();
            var destructionEvents = new List<DemoMonsterDestruction>();
            duel.MonsterTributed += tributeEvents.Add;
            duel.MonsterDestroyed += destructionEvents.Add;
            check(!TurnFixture.Summon(duel, 0, 0, 1, true, out _) && duel.Hand.Count == 1 && duel.Monsters[0, 0] == low,
                $"Level {level} cannot bypass the one-tribute requirement");
            check(tributeEvents.Count == 0 && destructionEvents.Count == 0,
                $"Level {level}: rejected summon emits no tribute/destruction presentation");
            check(TurnFixture.Summon(duel, 0, 0, 0, true, out _, [0]) && duel.Monsters[0, 0] == high && duel.Hand.Count == 0 &&
                duel.Graveyard(0).SequenceEqual([low]), $"Level {level} pays one tribute and reuses its occupied zone");
            check(tributeEvents.SingleOrDefault() is { Player: 0, Zone: 0, Card: var paid }
                    && ReferenceEquals(paid, low) && destructionEvents.Count == 0,
                $"Level {level}: committed tribute emits one source snapshot, not a destruction event");
        }
        var boss = Monster(7, 3);
        var full = new DemoDuel([boss, boss]);
        var fullTributes = new List<DemoMonsterTribute>();
        var fullDestructions = new List<DemoMonsterDestruction>();
        full.MonsterTributed += fullTributes.Add;
        full.MonsterDestroyed += fullDestructions.Add;
        for (int zone = 0; zone < 5; zone++) full.Monsters[0, zone] = low;
        check(!TurnFixture.Summon(full, 0, 0, 0, true, out _, [0, 0]) && !TurnFixture.Summon(full, 0, 0, 0, true, out _, [-1, 0]) &&
            !TurnFixture.Summon(full, 0, 0, 0, true, out _, [0, 5]) && full.Hand.Count == 2 && full.Graveyard(0).Count == 0,
            "Invalid or repeated tribute slots never pay a partial cost");
        check(fullTributes.Count == 0 && fullDestructions.Count == 0,
            "Invalid tribute transactions never emit visual events");
        check(!TurnFixture.Summon(full, 0, 0, 4, true, out _, [0, 1]) && full.Monsters[0, 0] == low && full.Monsters[0, 1] == low,
            "Occupied destination outside tribute selection is rejected before payment");
        check(TurnFixture.Summon(full, 0, 0, 1, true, out _, [0, 1]) && full.Monsters[0, 0] == null && full.Monsters[0, 1] == boss &&
            full.Graveyard(0).Count == 2 && full.Hand.Count == 1 && full.Life.SequenceEqual(new[] { 8000, 8000 }),
            "Full field can pay two tributes without LP damage or requiring a preexisting vacancy");
        check(fullTributes.Select(e => e.Zone).SequenceEqual([0, 1]) &&
              fullTributes.All(e => ReferenceEquals(e.Card, low)) &&
              fullDestructions.Count == 0,
              "Two committed tributes produce two ordered visual events without explosions");
        check(!TurnFixture.Summon(full, 0, 0, 2, true, out _, [2, 3]) && full.Monsters[0, 2] == low && full.Graveyard(0).Count == 2,
            "Second normal summon is rejected before spending additional tributes");
        var wrong = new DemoDuel([boss]); wrong.Monsters[1, 0] = low; wrong.Monsters[1, 1] = low;
        check(!TurnFixture.Summon(wrong, 0, 0, 0, true, out _, [0, 1]) && !TurnFixture.Summon(wrong, 0, 1, 0, true, out _, [0, 1]) &&
            wrong.Monsters[1, 0] == low && wrong.Hand.Count == 1, "Opponent monsters cannot be used as ordinary demo tributes");
        var warrior = new Card(4, 4, "Warrior", "", (15u << 20) | (4u << 25));
        var sword = new Card(5, 300, "Legendary Sword", "", 22u << 20);
        var equipped = new DemoDuel([warrior, boss, sword]);
        TurnFixture.Summon(equipped, 0, 0, 0, true, out _); equipped.Equip(1, 0, 0, out _);
        equipped.NextTurn(); equipped.NextTurn();
        check(!TurnFixture.Summon(equipped, 0, 0, 0, true, out _, [0, 1]) && equipped.Graveyard(0).Count == 0 && equipped.EquipmentCards.Count == 1,
            "Missing second tribute does not remove an equipped monster or its equipment");
        equipped.Monsters[0, 1] = low;
        check(TurnFixture.Summon(equipped, 0, 0, 0, true, out _, [0, 1]) && equipped.Graveyard(0).Count == 3 && equipped.EquipmentCards.Count == 0,
            "Tribute payment also removes equipment attached to a released monster");
        foreach (uint category in new[] { 2u, 3u })
        {
            var special = Monster(8, 9) with { Properties = (1u << 20) | (8u << 25) | (category << 18) };
            var blocked = new DemoDuel([special]); blocked.Monsters[0, 0] = low; blocked.Monsters[0, 1] = low;
            check(!TurnFixture.Summon(blocked, 0, 0, 0, true, out _, [0, 1]) && blocked.Hand.Count == 1 && blocked.Graveyard(0).Count == 0,
                $"Category {category} cannot use a normal summon even with sufficient tributes");
        }
        var moth = Monster(6, 0x38) with { Properties = (1u << 20) | (6u << 25) | (1u << 18) };
        check(NormalSummonRules.RequiresSpecialSummon(moth) && !NormalSummonRules.RequiresSpecialSummon(Monster(6, 0x38)),
            "Native exceptional-ID gate applies within the nonzero monster category");
        check(NormalSummonRules.Category(new Card(0, 0x776, "Obelisk metadata", "", 0)) == 3 &&
            NormalSummonRules.Category(new Card(0, 0x777, "Slifer metadata", "", 0)) == 1 &&
            NormalSummonRules.Category(new Card(0, 1, "Spell", "", (21u << 20) | (3u << 18))) == 8,
            "Derived categories retain native Egyptian God and non-monster overrides");
        var fresh = new DemoDuel([low]);
        TurnFixture.Summon(fresh, 0, 0, 0, true, out _);
        check(!TurnFixture.ChangePosition(fresh, 0, out _) && !fresh.DefensePosition[0, 0], "Newly summoned monster cannot change position immediately");
        fresh.NextTurn(); fresh.NextTurn();
        check(TurnFixture.ChangePosition(fresh, 0, out _) && !TurnFixture.ChangePosition(fresh, 0, out _), "Position lock expires before the next own turn; once-per-turn limit remains");
        var attacker = new DemoDuel([low]); attacker.NextTurn(); TurnFixture.Summon(attacker, 0, 1, 0, true, out _);
        check(attacker.BeginBattle(out _) && attacker.Attack(0, -1, out _), "Summon-turn position lock does not create summoning sickness for attacks");
    }
}
