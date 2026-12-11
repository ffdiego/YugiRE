using System.Reflection;
using System.Text;
using Joey.Core;

namespace Joey.Online;

/// <summary>
/// A readable account of one match, for people: what each side chose and what the queue did, with card names
/// written without spaces (<c>Pot of Greed</c> → <c>PotOfGreed</c>). Lines look like
/// <c>T3 [P0 Joey] activated PotOfGreed</c>. Only the duel-level commands are written; the queue's internal
/// steps (continuations, response windows) are left out. Call <see cref="Choice"/> before an intent is
/// submitted (it reads the pending prompt) and <see cref="Executed"/> after every queue tick, so a drawn card is
/// still the last card of the hand when it is written.
/// </summary>
public sealed class MatchLog
{
    private readonly Duel duel;
    private readonly ActionQueue queue;
    private readonly string[] names;
    private readonly Action<string> write;
    private int traceSeen;

    public MatchLog(Duel duel, ActionQueue queue, IReadOnlyList<string> names, Action<string> write)
    {
        this.duel = duel;
        this.queue = queue;
        this.names = [.. names];
        this.write = write;
        traceSeen = queue.Trace.Count;
    }

    /// <summary>A card name without spaces or punctuation, each word capitalised.</summary>
    public static string CardName(string name)
    {
        var text = new StringBuilder(name.Length);
        bool upper = true;
        foreach (char c in name)
        {
            if (char.IsLetterOrDigit(c))
            {
                text.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }
            else if (c is not ('\'' or '’')) upper = true;
        }
        return text.Length == 0 ? "?" : text.ToString();
    }

    public void Line(string text) => write(text);

    private string Who(int side) => side is 0 or 1 ? $"[P{side} {names[side]}]" : "[?]";

    public void Say(int side, string text) => write($"T{duel.Turn} {Who(side)} {text}");

    private string Name(Card? card) => card is null ? "?" : CardName(card.Name);

    private string Name(CardTarget? target) => target is { } t ? Name(duel.CardOfOccurrence(t.Occurrence)) : "nothing";

    /// <summary>What the acting side answers to the pending prompt with <paramref name="intent"/> (null if the
    /// intent answers none). Read it before submitting, then <see cref="Say"/> it once the server admits the move.</summary>
    public string? Choice(DuelIntent intent)
    {
        var decision = queue.PendingDecision;
        var choice = duel.PendingCardChoice;
        var selection = duel.PendingCardSelection;
        string? text = intent switch
        {
            DecisionIntent d when decision is { Kind: EffectDecisionKind.ChooseOption } =>
                $"chose option {(d.Option ?? decision.DefaultOption) + 1} for {Name(decision.Source)}",
            DecisionIntent d when decision is not null =>
                $"chose \"{(d.Answer == EffectDecisionAnswer.Accept ? "Yes" : "No")}\" for {Name(decision.Source)} " +
                $"({decision.Kind})" + (d.Choice is { } picked && Name(picked) != Name(decision.Source) ? $", picking {Name(picked)}" : ""),
            CardChoiceIntent c when choice is not null => $"chose {Name(c.Target)} for {Name(choice.Source)}",
            CardChoiceAtIntent c when choice is not null => $"chose {FieldName(c.Side, c.Slot, false)} for {Name(choice.Source)}",
            SpellTrapChoiceIntent c when choice is not null => $"chose {FieldName(c.Side, c.Slot, true)} for {Name(choice.Source)}",
            DeclineCardChoiceIntent when choice is not null => $"declined the choice of {Name(choice.Source)}",
            HandSelectionIntent h when selection is not null => h.SourceIndex is int index
                ? $"selected {Name(selection.EligibleCards.FirstOrDefault(c => c.SourceIndex == index)?.Card)}"
                : "selected nothing",
            ZoneChoiceIntent z when selection is not null => "selected " + string.Join(", ", z.SourceIndices.Select(index =>
                Name(selection.EligibleCards.FirstOrDefault(c => c.SourceIndex == index)?.Card))),
            DeckSearchIntent s => $"searched {Name(s.Target)}",
            _ => null,
        };
        return text;
    }

    private string FieldName(int side, int slot, bool spellTrap)
    {
        if (side is not (0 or 1) || slot is < 0 or > 4) return "?";
        return Name(spellTrap ? duel.Spells[side, slot] : duel.Monsters[side, slot]);
    }

    /// <summary>Write the commands the queue executed since the last call.</summary>
    public void Executed()
    {
        var trace = queue.Trace;
        for (; traceSeen < trace.Count; traceSeen++)
        {
            var entry = trace[traceSeen];
            if (entry.Stage != ActionTraceStage.Executed || entry.Result?.Outcome != CommandOutcome.Applied) continue;
            if (Describe(entry.Entry.Command) is { } text) Say(entry.Entry.Command.Side, text);
        }
    }

    private string? Describe(DuelCommand command)
    {
        string type = command.GetType().Name;
        string Card(string property) => command.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(command) is CardTarget target ? Name(target) : "?";
        T? Value<T>(string property) => command.GetType().GetProperty(property)?.GetValue(command) is T value ? value : default;
        return type switch
        {
            "DrawCommand" or "TurnDrawCommand" => duel.HandFor(command.Side) is { Count: > 0 } hand ? $"drew {Name(hand[^1])}" : "drew nothing",
            "SummonCommand" => $"summoned {Card("Source")}",
            "SetCommand" => $"set {Card("Source")}",
            "SpecialSummonCommand" => $"special summoned {Card("Source")}",
            "TokenSummonCommand" => "summoned a token",
            "FlipCommand" => $"flipped {Card("Target")}",
            "ChangePositionCommand" => $"changed {Card("Target")} to {(Value<bool>("Defense") ? "Defense" : "Attack")}",
            "DestroyCommand" => $"{Card("Target")} destroyed",
            "FinishBattleRemovalCommand" => $"{Card("Target")} destroyed in battle",
            "RevealBattleDefenderCommand" => $"{Card("Defender")} revealed",
            "RevealResponseActivationCommand" => $"activated {Card("Source")}",
            "SendToGraveyardCommand" => $"{Card("Target")} sent to the Graveyard",
            "BanishCommand" => $"{Card("Target")} banished",
            "DiscardCommand" or "EndTurnDiscardCommand" => $"discarded {Card("Target")}",
            "TributeCommand" => $"tributed {Card("Target")}",
            "ReturnToHandCommand" => $"{Card("Target")} returned to the hand",
            "ReturnToDeckCommand" => $"{Card("Target")} returned to the deck",
            "PutInDeckCommand" => $"{Card("Source")} put in the deck",
            "MoveToHandCommand" => $"added {Card("Source")} to the hand",
            "EquipCommand" => $"equipped {Card("Source")} to {Card("Target")}",
            "TransferMonsterControlCommand" => $"took control of {Card("Source")}",
            "DeclareDirectAttackCommand" => $"{Card("Attacker")} attacks directly",
            "DeclareTargetedAttackCommand" => $"{Card("Attacker")} attacks {Card("Defender")}",
            "DamageCommand" when Value<int>("Amount") > 0 => $"took {Value<int>("Amount")} damage (LP {duel.Life[command.Side]})",
            "HealCommand" when Value<int>("Amount") > 0 => $"gained {Value<int>("Amount")} LP (LP {duel.Life[command.Side]})",
            "ChangeBattlePhaseCommand" => Value<bool>("EnterBattle") ? "entered the Battle Phase" : "left the Battle Phase",
            "EndTurnCommand" => "ended the turn",
            "ShuffleDeckCommand" => "shuffled the deck",
            "ShowCardEffectCommand" => $"{Card("Source")} effect",
            _ when type.StartsWith("Activate", StringComparison.Ordinal) &&
                   command.GetType().GetProperty("Source") is not null =>
                command.GetType().GetProperty("Target")?.GetValue(command) is CardTarget
                    ? $"activated {Card("Source")} on {Card("Target")}"
                    : $"activated {Card("Source")}",
            _ => null,
        };
    }
}
