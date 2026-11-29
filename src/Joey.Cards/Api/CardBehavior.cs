namespace Joey.Cards;

/// <summary>
/// Base of every card. Hooks return the steps of the card's effect, in the
/// order of its text; the default is no effect. Override only what the card does.
/// </summary>
public abstract class CardBehavior
{
    /// <summary>This card was just sent to its owner's Graveyard.</summary>
    public virtual IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx) => [];
}

/// <summary>A monster without an effect, and the base of effect monsters.</summary>
public class MonsterCard : CardBehavior;

/// <summary>A monster whose text has an effect.</summary>
public abstract class EffectMonster : MonsterCard;
