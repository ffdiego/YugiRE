namespace Joey.Cards;

/// <summary>A lasting status placed on one card instance by another.</summary>
public enum CardModifierKind { CannotAttack }

/// <summary>When a modifier stops applying, besides its source leaving the field.</summary>
public enum ModifierLifetime { WhileSourceOnField, WhileSourceFaceUp }

/// <summary>The event that lets the source choose its target.</summary>
public enum ModifierTrigger { Flip, NormalOrFlipSummon }

/// <summary>"Choose one monster; it gets <see cref="Kind"/> while the lifetime holds."</summary>
public sealed record TargetModifierEffect(ModifierTrigger Trigger, CardModifierKind Kind,
    ModifierLifetime Lifetime, bool OpponentOnly);

/// <summary>Card data from the local DAT text. The engine reads only these properties.</summary>
public static class TargetModifierEffects
{
    // "FLIP: As long as this card remains on the field, 1 designated monster cannot attack."
    private const ushort DarkEyesIllusionist = 729;
    // "When this monster is summoned (excluding Special Summon), select 1 of your opponent's
    // monsters. As long as this card remains face-up on the field, the selected monster cannot attack."
    private const ushort InvitationToADarkSleep = 1332;

    public static TargetModifierEffect? For(ushort resourceId) => resourceId switch
    {
        DarkEyesIllusionist => new(ModifierTrigger.Flip, CardModifierKind.CannotAttack,
            ModifierLifetime.WhileSourceOnField, OpponentOnly: false),
        InvitationToADarkSleep => new(ModifierTrigger.NormalOrFlipSummon, CardModifierKind.CannotAttack,
            ModifierLifetime.WhileSourceFaceUp, OpponentOnly: true),
        _ => null
    };
}
