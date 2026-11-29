namespace Joey.Cards;

/// <summary>
/// Base of every card. Hooks return the steps of the card's effect, in the
/// order of its text; the default is no effect. Override only what the card does.
/// </summary>
public abstract class CardBehavior
{
    /// <summary>This card was just sent to its owner's Graveyard.</summary>
    public virtual IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx) => [];

    /// <summary>Whether the card may be activated now (its own condition, not timing).</summary>
    public virtual bool CanActivate(EffectContext ctx) => false;

    /// <summary>Steps performed after the card is activated and paid for.</summary>
    public virtual IEnumerable<EffectStep> OnActivate(EffectContext ctx) => [];
}

/// <summary>A monster without an effect, and the base of effect monsters.</summary>
public class MonsterCard : CardBehavior;

/// <summary>A monster whose text has an effect.</summary>
public abstract class EffectMonster : MonsterCard;

/// <summary>
/// A Normal Trap: Set first, then activated; it goes to the Graveyard and its
/// steps run. Sandbox timing: the owner's Main Phase, from a later turn than the Set.
/// </summary>
public abstract class TrapCard : CardBehavior
{
    public override bool CanActivate(EffectContext ctx) => true;
}
