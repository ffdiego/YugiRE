using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;
using System.Text;

static partial class Game
{
    static string?[] helpResources = new string?[NativeHelpResources.Count];
    // The last rejected click: its message and the occurrence it concerns.
    static (NativeHelpKey Key, CardTarget Target)? liveHelpRequest;
    static NativeHelpTimeline liveHelp = new();

    static void ConfigureLiveHelp(Archive archive)
    {
        helpResources = new string?[NativeHelpResources.Count];
        try
        {
            var manifest = Encoding.Latin1.GetString(archive.Read(NativeHelpResources.Manifest));
            helpResources = NativeHelpResources.ResolveAll(manifest, archive.Entries.Select(entry => entry.Name));
            for (int key = 0; key < helpResources.Length; key++)
                if (helpResources[key] is null) Console.Error.WriteLine($"[help] missing message {key}");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException)
        {
            Console.Error.WriteLine("[help] " + ex.Message);
        }
    }

    static void ResetLiveHelp()
    {
        liveHelp = new();
        liveHelpRequest = null;
    }

    static NativeHelpKey? HelpKey(RefusalReason reason) => reason switch
    {
        RefusalReason.TributeRequired => NativeHelpKey.TributeRequired,
        RefusalReason.SetThisTurn => NativeHelpKey.SetThisTurn,
        RefusalReason.NormalSummonUsed => NativeHelpKey.NormalSummonUsed,
        RefusalReason.PositionAlreadyChanged => NativeHelpKey.PositionAlreadyChanged,
        RefusalReason.ActivationConditionsNotMet => NativeHelpKey.ActivationConditionsNotMet,
        RefusalReason.NormalSpellInBattlePhase => NativeHelpKey.NormalSpellInBattlePhase,
        RefusalReason.SummonInBattlePhase => NativeHelpKey.SummonInBattlePhase,
        RefusalReason.PositionChangeInBattlePhase => NativeHelpKey.PositionChangeInBattlePhase,
        RefusalReason.AlreadyAttacked => NativeHelpKey.AlreadyAttacked,
        RefusalReason.MonsterZoneFull => NativeHelpKey.MonsterZoneFull,
        RefusalReason.SpellTrapZoneFull => NativeHelpKey.SpellTrapZoneFull,
        RefusalReason.PositionBlockedByEffect => NativeHelpKey.PositionBlockedByEffect,
        RefusalReason.AttackBlockedByEffect => NativeHelpKey.AttackBlockedByEffect,
        RefusalReason.ActivationBlockedByEffect => NativeHelpKey.ActivationBlockedByEffect,
        RefusalReason.NotActivationTiming => NativeHelpKey.NotActivationTiming,
        RefusalReason.NotEnoughLifePoints => NativeHelpKey.NotEnoughLifePoints,
        RefusalReason.SummonBlockedByEffect => NativeHelpKey.SummonBlockedByEffect,
        _ => null,
    };

    // Native key 0 was observed on a click, not mere hover (V29.5); every message here is
    // requested the same way: a click that admits no action records the occurrence.
    static void RequestHelp(DuelZone zone, int index)
    {
        if (!duel.TryCaptureCardTarget(ViewPlayer, zone, index, out var target) ||
            HelpKey(duel.Refusal(target, out _)) is not { } key || helpResources[(int)key] is null) return;
        liveHelpRequest = (key, target);
    }

    // A click that started nothing: no command, choice or selection followed it.
    static bool ClickStartedNothing() =>
        queuedDuel?.IsBusy != true && fissureSelection is null && queuedSpellTrapSelection is null &&
        queuedEquipChoice is null && ritualBoardChoice is null && duel.PendingCardChoice is null &&
        duel.PendingFusionSummon is null;

    // The request stays while the pointer is on the same occurrence and the reason persists.
    static (NativeHelpTarget Target, CardPoint Center, NativeHelpKey Key)? RequestedHelpFocus(bool allowHelp, bool handHovered)
    {
        if (!allowHelp || liveHelpRequest is not { } request) return null;
        var target = request.Target;
        (NativeHelpTarget, CardPoint, NativeHelpKey)? focus = null;
        if (target.Zone == DuelZone.Hand)
        {
            if (handHovered && hoverHand >= 0 &&
                duel.TryCaptureCardTarget(ViewPlayer, DuelZone.Hand, hoverHand, out var current) && current == target)
                // Region 11 and slot in bits 6..13; identity excludes high flags.
                focus = (new NativeHelpTarget((ushort)((hoverHand << 6) | (11 << 1) | ViewPlayer)),
                    DuelCardLayout.FrameCenter(ToCardBounds(HandBounds(hoverHand))), request.Key);
        }
        else if (!handHovered && duel.Refusal(target, out int slot) is var _ && slot >= 0)
        {
            bool spell = target.Zone == DuelZone.SpellTrap;
            if (Hit(ZoneBounds(target.Side, slot, spell)))
                focus = (new NativeHelpTarget((ushort)(((spell ? slot + 5 : slot) << 1) | target.Side)),
                    DuelCardLayout.Center(spell ? DuelCardZone.Spell : DuelCardZone.Monster, target.Side == ViewPlayer, slot),
                    request.Key);
        }
        if (focus is null || HelpKey(duel.Refusal(target, out _)) != request.Key)
        {
            liveHelpRequest = null;
            return null;
        }
        return focus;
    }

    // Only an occupied field card rejected by an existing target selector
    // may request key 9. This adapter never asks Core to resolve an effect
    // or computes legality from hidden card identity.
    static (NativeHelpTarget Target, CardPoint Center)? InvalidHelpFocus()
    {
        bool monsterChoice = fissureSelection is not null || queuedEquipChoice is not null;
        bool spellChoice = queuedSpellTrapSelection is not null;
        if (!monsterChoice && !spellChoice) return null;

        for (int side = 0; side < 2; side++)
        {
            bool near = side == ViewPlayer;
            if (Hit(FieldZoneBounds(side)) &&
                duel.TryCaptureCardTarget(side, DuelZone.FieldSpell, 0, out _))
            {
                if (spellChoice && IsQueuedSpellTrapTarget(side, SpellTrapTargetRules.FieldZone))
                    return null;
                return (new NativeHelpTarget((ushort)((10 << 1) | side)),
                    DuelCardLayout.Center(DuelCardZone.Field, near, 0));
            }

            for (int slot = 0; slot < 5; slot++)
            {
                if (Hit(ZoneBounds(side, slot, false)) &&
                    duel.TryCaptureCardTarget(side, DuelZone.Monster, slot, out _))
                {
                    if (IsFissureTarget(side, slot) || IsQueuedEquipTarget(side, slot))
                        return null;
                    return (new NativeHelpTarget((ushort)((slot << 1) | side)),
                        DuelCardLayout.Center(DuelCardZone.Monster, near, slot));
                }

                if (Hit(ZoneBounds(side, slot, true)) &&
                    duel.TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out _))
                {
                    if (spellChoice && IsQueuedSpellTrapTarget(side, slot))
                        return null;
                    return (new NativeHelpTarget((ushort)(((slot + 5) << 1) | side)),
                        DuelCardLayout.Center(DuelCardZone.Spell, near, slot));
                }
            }
        }
        return null;
    }

    static void DrawLiveHelp(int updates, bool allowHelp, bool handHovered)
    {
        var requested = RequestedHelpFocus(allowHelp, handHovered);
        var invalid = requested is null && allowHelp && !handHovered ? InvalidHelpFocus() : null;
        (NativeHelpTarget Target, CardPoint Center)? focus = requested is { } r ? (r.Target, r.Center) : invalid;
        int key = requested is { } shown ? (int)shown.Key : invalid.HasValue ? (int)NativeHelpKey.InvalidTarget : -1;
        // The App selector supplies the equivalent selection/focus facts.
        // Native virtual +2C / group 6 parity has not been established.
        if (!presentation.Style.PlayAnimations) updates = 6;
        for (int i = 0; i < updates; i++)
            liveHelp.AdvanceUpdate(key, focus?.Target ?? default, ViewPlayer,
                focus.HasValue, false, false, focus.HasValue);

        // Never display an old message on a different target, even on
        // host frames that have not consumed a native-style update.
        if (focus is not { } current || !liveHelp.Visible || liveHelp.MessageKey != key ||
            liveHelp.Target.Identity != current.Target.Identity) return;

        if (helpResources[key] is not { } resource) return;
        try
        {
            var texture = graphics.Texture(resource);
            if (texture.Height != NativeHelpResources.Height)
                throw new InvalidDataException("Unexpected contextual help dimensions.");
            int miniHeight = graphics.Texture(DatGraphics.MiniCardBack).Height;
            // HandPresentation projects the native 290px large card at half size.
            int handHeight = HandPresentation.CardHeight * 2;
            if (liveHelp.Sample(current.Center.X, current.Center.Y, handHeight,
                miniHeight, texture.Width, texture.Height, effectCosine) is not { } bounds ||
                bounds.Height <= 0) return;

            // Native +4C geometry, existing YGA texture policy and Raylib
            // point sampling; compositor/pixel parity remains provisional.
            Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height),
                ToRectangle(bounds), Vector2.Zero, 0, Color.White);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            helpResources[key] = null;
            ResetLiveHelp();
            Console.Error.WriteLine("[help] disabled unsupported message: " + ex.Message);
        }
    }
}
