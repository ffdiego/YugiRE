namespace Joey.Core;

/// <summary>Collects the command plan for one effect in emission order.
/// The caller submits the plan to the action queue or returns it from a continuation.</summary>
internal sealed class CommandPlan
{
    private readonly List<DuelCommand> commands = [];

    public IReadOnlyList<DuelCommand> Commands => commands;

    public void SendToGraveyard(CardTarget source) =>
        commands.Add(new SendToGraveyardCommand(source.Side, source));

    public void Destroy(CardTarget target, IReadOnlyList<DuelCommand>? consequences = null)
    {
        commands.Add(new DestroyCommand(target.Side, target));
        if (consequences is not null) commands.AddRange(consequences);
    }

    public void Draw(int side, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (int i = 0; i < count; i++)
            commands.Add(new DrawCommand(side));
        if (count > 0) commands.Add(new CardsDrawnCommand(side, count));
    }

    public void ChangeLifePoints(int side, int delta, bool deferDuelResult = false, bool paid = false, bool unlogged = false)
    {
        if (delta > 0)
            commands.Add(new HealCommand(side, delta));
        else if (delta < 0)
            commands.Add(new DamageCommand(side, checked(-delta)) { DeferDuelResult = deferDuelResult, Paid = paid, Unlogged = unlogged });
    }
}
