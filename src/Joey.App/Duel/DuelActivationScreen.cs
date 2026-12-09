using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;
using System.Numerics;

static partial class Game
{
    enum ActivationStage { Travel, Reveal, Glow }

    static readonly PresentationSequence<ActivationStage> activation = new();
    static readonly PresentationTickClock activationClock = new();
    static int[] effectCosine = NativeCosineCapture.GenerateTable();
    static string effectCosineSource = "native-equivalent-generated";
    static Card? activationCard;
    static CardBounds activationBounds, activationOrigin;
    static int activationCategory;
    static bool activationNearSide;
    static bool activationReactionPending;
    static bool ActivationBusy => activation.Current is not null;

    static CardBounds ToCardBounds(Rectangle rect) =>
        new((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);

    static void BeginCardActivation(Card card, Rectangle zone, Rectangle? origin = null, bool nearSide = true,
        bool revealFromField = false)
    {
        activationNearSide = nearSide;
        ShowActivatedDetail(card);
        BeginActivation(ToCardBounds(zone), 0, card, origin, revealFromField);
    }

    static void BeginSpellActivation(int centerX, int centerY, int category)
    {
        const int width = 66, height = 88;
        BeginActivation(new(centerX - width / 2, centerY - height / 2, width, height), category);
    }

    static void BeginActivation(CardBounds zone, int category, Card? card = null, Rectangle? origin = null,
        bool revealFromField = false)
    {
        StopSpellActivation();
        if (!presentation.Style.PlayAnimations) return;
        activationCard = card;
        activationBounds = zone;
        activationCategory = category;
        if (origin is { } from)
        {
            activationOrigin = ToCardBounds(from);
            activation.Enqueue(ActivationStage.Travel, NativePlacementTravel.DescriptorCommitUpdates);
        }
        else if (revealFromField && card is not null)
            activation.Enqueue(ActivationStage.Reveal, NativePlacementTravel.DescriptorCommitUpdates);
        activation.Enqueue(ActivationStage.Glow, NativeActivationTimeline.QueueUpdates);
    }

    static void StopSpellActivation()
    {
        activation.Clear();
        activationClock.Reset();
        activationCard = null;
        activationReactionPending = false;
    }

    static void AdvanceSpellActivation(TimeSpan elapsed)
    {
        if (!ActivationBusy) return;
        if (activationClock.Advance(elapsed,presentation.Style)==0 ||
            activation.Current is not { } step) return;
        if (step.Kind == ActivationStage.Glow && activationReactionPending)
        {
            activationReactionPending = false;
            BeginPlayerActivationReaction();
            return;
        }
        // One observable Update per Draw. In CF the move cue precedes the
        // first travel update; 72 requests magic_active on its first Update.
        // Do not cross stages in one catch-up batch or consume their cues.
        if (activation.ElapsedUpdates==0)
            PlayDuelSound(step.Kind switch
            {
                ActivationStage.Travel => DuelSoundCue.CardMove,
                ActivationStage.Reveal => DuelSoundCue.CardOpen,
                _ => DuelSoundCue.Activation
            });
        activation.Advance(1);
        if (!ActivationBusy) activationCard = null;
    }

    static bool ActivationInFlight(Rectangle zone) =>
        activationCard is not null && ActivationBusy &&
        (liveActivationReaction is null || playerActivationReaction) &&
        activationBounds == ToCardBounds(zone);

    static void DrawSpellActivation()
    {
        if (activation.Current is not { } step ||
            liveActivationReaction is not null && !playerActivationReaction) return;

        var scratch = activationBounds;
        if (activationCard is { } card)
        {
            // A spent spell can already be in the graveyard. This is only its visual copy.
            var portrait = DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(scratch));
            if (step.Kind == ActivationStage.Travel)
            {
                // CF uses the same 00418B60 interpolation as hand placement.
                var pose=NativePlacementTravel.Sample(activationOrigin,portrait,activationNearSide,
                    false,false,NativePlacementTravel.MotionSampleUpdate(activation.ElapsedUpdates),effectCosine);
                DrawPlacementTravelCard(card,pose);
            }
            else if (step.Kind == ActivationStage.Reveal)
            {
                var pose=NativePlacementTravel.SampleFieldReveal(portrait,activationNearSide,
                    NativePlacementTravel.MotionSampleUpdate(activation.ElapsedUpdates),effectCosine);
                DrawPlacementTravelCard(card,pose);
            }
            else DrawDuelCard(card, DuelCardLayout.InTransit(portrait, activationNearSide, false, false));
        }
        if (step.Kind != ActivationStage.Glow || activationReactionPending ||
            playerActivationReaction) return;

        // The effect ends after 17 samples; 72 keeps the queue for 3 more updates.
        int counter = activation.ElapsedUpdates * NativeActivationTimeline.UpdateIncrement;
        if (counter >= NativeActivationTimeline.ActiveUntilExclusive) return;
        var frame = NativeActivationFrame.FromCounter(counter, activationCategory, effectCosine);
        DrawActivationSprite(frame.Lower);
        // 00450260 fills a card-sized scratch with 0xFFFFFF; 004505D0 draws it centred
        // with intensity cos >> 9. Linear alpha here; the native blend is not verified.
        var scratchCard = DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(scratch));
        Raylib.DrawRectangle(scratchCard.X, scratchCard.Y, scratchCard.Width, scratchCard.Height,
            new Color(255, 255, 255, Math.Clamp(frame.Scratch.Opacity, 0, 255)));
        DrawActivationSprite(frame.Upper);
    }

    static void DrawActivationSprite(NativeActivationPass pass)
    {
        if (pass.Opacity <= 0 || pass.ScaleFixed16 <= 0) return;
        var texture = graphics.Texture(ActivationSpriteNames.At(pass.ResourceIndex));
        float scale = pass.ScaleFixed16 / 65536.0f;
        float width = texture.Width * scale, height = texture.Height * scale;
        Raylib.DrawTexturePro(texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(activationBounds.X + activationBounds.Width / 2f,
                activationBounds.Y + activationBounds.Height / 2f, width, height),
            new Vector2(width / 2, height / 2),
            pass.RotationIndex * (360.0f / 512.0f),
            new Color(255, 255, 255, Math.Clamp(pass.Opacity, 0, 255)));
        // Raylib's alpha blend differs from the original CPU raster's two
        // integer divisions and color-key semantics. Visual parity unverified.
    }
}
