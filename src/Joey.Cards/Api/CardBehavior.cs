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
public abstract class EffectMonster : MonsterCard
{
    /// <summary>This card was just summoned (Normal, Flip or Special; see <c>e.SpecialSummon</c>).</summary>
    public virtual IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e) => [];
}

/// <summary>
/// A monster with a "FLIP:" effect. <see cref="OnFlip"/> runs when it is flipped face-up
/// by a Flip Summon (after the summon response window) or by being attacked (after damage).
/// </summary>
public abstract class FlipMonster : EffectMonster
{
    public abstract IEnumerable<EffectStep> OnFlip(EffectContext ctx);

    /// <summary>CPU hint: is flipping this card worth it now? (ctx.Self is in hand or Set.)</summary>
    public virtual bool CpuWantsToFlip(EffectContext ctx) => true;
}

/// <summary>
/// A Normal Trap: Set first, then activated; it goes to the Graveyard and its
/// steps run. Sandbox timing: the owner's Main Phase, from a later turn than the Set.
/// </summary>
public abstract class TrapCard : CardBehavior
{
    public override bool CanActivate(EffectContext ctx) => true;
}

/// <summary>
/// A Trap that is activated only in response to an opponent's attack
/// declaration. After its steps, the attack continues and battle is calculated
/// with the values current at that point.
/// </summary>
public abstract class AttackResponseTrap : TrapCard
{
    public sealed override bool CanActivate(EffectContext ctx) => false;

    public abstract IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack);
}

/// <summary>
/// A Trap activated in response to a duel event (the native "activate a card?"
/// prompt). The engine asks its owner after the event; on yes the card is paid
/// and its steps run.
/// </summary>
public abstract class EventResponseTrap : TrapCard
{
    public sealed override bool CanActivate(EffectContext ctx) => false;

    public abstract bool RespondsTo(EffectContext ctx, DuelEventView e);

    public abstract IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e);
}
