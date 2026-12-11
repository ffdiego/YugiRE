namespace Joey.Core;

// Dimensionhole (1319): native primary 0058F2D0 moves the chosen own monster with 00579790 → 005747E0 (destination 0x0B,
// mode 0x23 carrying its face and position bits). The return routine was not found in the decompilation cache, so the
// return is the card text read conservatively: at the controller's next Standby Phase, to the same zone and position,
// without counting as a summon; the zone stays in use meanwhile. No return presentation is known: the card reappears from
// the board state (pending visual).
public sealed partial class Duel
{
    private readonly List<(int Side, int Slot, Card Card, bool Defense, bool FaceDown, int DueTurn)> heldMonsters = [];

    internal void HoldMonster(int side, int slot, Card card, bool defense, bool faceDown) =>
        heldMonsters.Add((side, slot, card, defense, faceDown, Turn + 1));

    private CommandResult ReturnHeldMonster(ReturnHeldMonsterCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn)
            return new(CommandOutcome.Rejected, "The held monster's return is no longer due for this turn.");
        int index = heldMonsters.FindIndex(held => held.Side == command.Side && held.DueTurn <= Turn);
        if (index < 0) return new(CommandOutcome.Skipped, "No held monster is due.");
        var (side, slot, card, defense, faceDown, _) = heldMonsters[index];
        heldMonsters.RemoveAt(index);
        if (heldMonsters.Any(held => held.Side == command.Side && held.DueTurn <= Turn))
            followups.Enqueue(new ReturnHeldMonsterCommand(command.Side, command.ExpectedTurn));
        int owner = OwnerOr(card, side);
        int at = banished[owner].FindIndex(c => ReferenceEquals(c, card));
        if (at < 0 || Monsters[side, slot] is not null)
            return new(CommandOutcome.Skipped, "The removed monster is no longer removed from play.");
        banished[owner].RemoveAt(at);
        Monsters[side, slot] = card;
        DefensePosition[side, slot] = defense;
        MonsterFaceDown[side, slot] = faceDown;
        MonsterWasFlipped[side, slot] = false;
        MonsterSummonTurn[side, slot] = 0;
        return new(CommandOutcome.Applied);
    }
}
