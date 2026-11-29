namespace Joey.Core;

/// <summary>Curated 40-card alpha pool, resolved by resource ID so DAT variants cannot enter by name.</summary>
public static class AlphaDeck
{
    private static readonly (ushort Id, int Copies)[] Pool =
    [
        (77, 1), (25, 1), (40, 1), (90, 1),   // Axe Raider, Battle Ox, Celtic Guardian, Mystic Horseman
        (439, 1), (1, 1), (73, 1), (1050, 1), // 7 Colored Fish, Mystical Elf, Giant Soldier, Neo
        (1123, 1), (421, 1),                  // Mystic Tomato (A10 BattleRecruiter), Jinzo #7
        (500, 1), (590, 1), (427, 1), (101, 1), // FLIP: Bug, Jar, Faith, Mask
        (FlipEffectRules.FourStarredLadybugOfDoom, 1), (FlipEffectRules.Skelengel, 1),
        (Joey.Cards.DiceSpellEffects.GracefulDice, 1),
        (FusionRules.Polymerization, 1), (FusionRules.FusionGate, 1),
        (SpellTrapWipeRules.HarpiesFeatherDuster, 1),
        (SpellTrapTargetRules.MysticalSpaceTyphoon, 1),
        (300, 1), (1002, 2), (1056, 1),        // Sword, Trap Hole, Mirror Force
        (1447, 1), (1092, 1), (1090, 1), (1177, 1), // A10 card classes: Jar of Greed, Gift of the Mystical Elf, Time Seal, Windstorm of Etaqua
        (1098, 1), (1415, 1),                      // A10 attack responses: Enchanted Javelin, Mask of Weakness
        (1304, 1), (1140, 1),                      // A10 damage responses: Attack and Receive, Numinous Healer
        (1301, 1),                                 // A10 choice: Michizure
        (1325, 1), (969, 1),                       // A10 Set/summon events: Shadow of Eyes, Chain Destruction
        (1150, 1), (650, 1),                       // A10 main-phase choices: Ceasefire, Kunai with Chain
        (1147, 1), (1532, 1)                       // A10 Graveyard choices: Backup Soldier, Skull Lair
    ];

    public static IReadOnlyList<Card> Create(IReadOnlyList<Card> catalog)
    {
        var deck = new List<Card>(40);
        foreach (var (id, copies) in Pool)
        {
            var matching = catalog.Where(c => c.Id == id && c.Name.Length > 0).ToArray();
            if (matching.Length != 1)
                throw new InvalidDataException($"Alpha needs one catalog entry for resource ID {id} (found {matching.Length}).");
            var card = matching[0];
            bool supported = card.ClassCode switch
            {
                21 => SummonTrapRules.Supports(id) || AttackTrapRules.Supports(id) || DemoDuel.HasCardActivation(card),
                22 => LifePointSpellRules.Supports(id) || EquipmentRules.Supports(id) ||
                    SpellTrapWipeRules.Supports(id) || SpellTrapTargetRules.Supports(id) ||
                    DrawSpellRules.Effect(card) is not null || FusionRules.Supports(card) || id == FusionRules.FusionGate ||
                    id == Joey.Cards.DiceSpellEffects.GracefulDice,
                _ => card.IsMonster && card.Level is >= 1 and <= 4 && !NormalSummonRules.RequiresSpecialSummon(card)
            };
            if (!supported) throw new InvalidDataException("Unexpected properties for alpha resource " + id);
            deck.AddRange(Enumerable.Repeat(card, copies));
        }
        return deck.AsReadOnly();
    }

    public static IReadOnlyList<Card> CreateFusionDeck(IReadOnlyList<Card> catalog)
    {
        const ushort rabidHorseman = 91;
        var card = catalog.SingleOrDefault(card => card.Id == rabidHorseman);
        if (card is null || FusionRules.Recipe(card) is null)
            throw new InvalidDataException("Alpha needs Rabid Horseman in its Fusion Deck.");
        return Array.AsReadOnly(new[] { card });
    }
}
