using Joey.Cards;

namespace Joey.Core;

// Soul Exchange (1220): native primary 0058E160 sets the activator's skip-Battle-Phase flag (00579930(side, 0x12, 1)) and
// links the chosen opponent's monster to the player with 005747E0 mode 3, which lets the summon procedure offer it as a
// Tribute. The link is read as lasting for the turn (hypothesis: its clearing routine was not read).
public sealed partial class Duel
{
    internal CommandResult AllowTribute(AllowTributeCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out _, out var monster) || command.Target.Side == command.Side)
            return new(CommandOutcome.Skipped, "The opponent's monster left the field.");
        SetModifier(monster, new TributableByModifier(command.Side, Turn));
        return new(CommandOutcome.Applied);
    }

    /// <summary>The opponent's Monster Card Zone whose monster <paramref name="side"/> may tribute this turn (Soul Exchange).</summary>
    public int? LentTributeSlot(int side)
    {
        if (side is not (0 or 1)) return null;
        int opponent = 1 - side;
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[opponent, slot] is Card card && Modifier<TributableByModifier>(card) is { } lent &&
                lent.Side == side && lent.Turn == Turn && CanTributeForSummon(opponent, slot))
                return slot;
        return null;
    }
}
