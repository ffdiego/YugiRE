using System.Numerics;
using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    /// <summary>The native type-9 window (<see cref="NativeRitualDialog"/>) of one human Ritual Summon.</summary>
    sealed class RitualDialogView(int required)
    {
        public NativeRitualDialog Model { get; } = new();
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
        public int Required { get; } = required;
        public int Remaining { get; set; } = required;
        public long AnsweredDecision { get; set; } = -1;
    }

    static RitualDialogView? ritualDialog;
    static IReadOnlyList<(string Name, int Value)>? ritualDialogEntries;

    static PendingEffectDecision? HumanRitualDecision =>
        queuedDuel?.PendingDecision is { Kind: EffectDecisionKind.RitualTribute } request && request.Owner == ViewPlayer &&
        OnlineInputOpen && (HotSeat || request.Owner == HumanSide) ? request : null;

    /// <summary>True when the faithful mode can show the native ritual window (DAT dialog resources present).</summary>
    static bool NativeRitualWindowAvailable() =>
        LoadDialogResources() && LoadDialogTable() is not null && LoadRitualDialogEntries();

    static bool LoadRitualDialogEntries()
    {
        if (ritualDialogEntries is not null) return true;
        try
        {
            ritualDialogEntries = NativeDialogManifest.Parse(graphics.ReadText(DialogPrefix + "ritualdlg.txt"));
            return ritualDialogEntries.Count >= 2;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException or InvalidOperationException)
        {
            Console.Error.WriteLine("[dialog] no ritualdlg.txt: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Runs every duel frame. The window opens on the Core's first RitualTribute decision and stays while the
    /// stars are paid: each legal click on the own field or hand is admitted at once (005995E0), and the window
    /// closes itself once nothing is owed (00441AD0).
    /// </summary>
    static void AdvanceAndDrawRitualDialog(TimeSpan elapsed)
    {
        var request = HumanRitualDecision;
        if (ritualDialog is null)
        {
            if (request is null || !NativeRitualWindowAvailable()) return;
            ritualDialog = new RitualDialogView(request.RitualRequiredLevel);
        }
        var view = ritualDialog;
        var model = view.Model;
        if (request is not null && request.Id != view.AnsweredDecision) view.Remaining = request.RitualRemainingLevel;
        // The Core gave up (no completion left) or moved on: nothing more is owed in this window.
        else if (request is null && queuedDuel is { IsBusy: false }) view.Remaining = 0;

        var baseTexture = DialogTexture(dialogFrameEntries![0].Name);
        string text = LoadDialogTable()![NativeRitualDialog.DialogTextId];
        var (textWidth, textHeight) = MeasureDialogText(text, DialogTextWrapWidth(baseTexture.Width));
        int frameHeight = NativeRitualDialog.FrameHeight(textHeight + NativeDialogText.BlockPadding);

        bool active = model.Settled && view.Remaining > 0;
        // The window body is draggable (0043E140); a click elsewhere is a pick read by 005995E0.
        if (!ContinueWindowDrag(view.Drag, active, baseTexture.Width, frameHeight))
        {
            if (active && request is not null && request.Id != view.AnsweredDecision) ReadRitualPick(view, request);
            BeginWindowDrag(view.Drag, active, baseTexture.Width, frameHeight, onControl: false);
        }

        int updates = presentation.Style.PlayAnimations ? view.Clock.Advance(elapsed, presentation.Style) : 64;
        for (int i = 0; i < updates && !model.Closed; i++) model.Update(view.Remaining);
        if (model.Closed)
        {
            ritualDialog = null;
            return;
        }

        using (new WindowSpace(view.Drag, draw: true))
            DrawRitualDialog(view, text, baseTexture, frameHeight, textWidth);
    }

    static void ReadRitualPick(RitualDialogView view, PendingEffectDecision request)
    {
        if (!PointerPressed(MouseButton.Left) || debugOverlay.CapturesPointerPress) return;
        foreach (var choice in request.Choices ?? [])
        {
            if (ResponseOptionBounds(choice) is not { } bounds || !Hit(bounds) ||
                RitualChoiceCard(choice) is not { } card) continue;
            if (!duel.Submit(new DecisionIntent(request.Id, EffectDecisionAnswer.Accept, choice), out message)) return;
            view.AnsweredDecision = request.Id;
            view.Remaining = Math.Max(0, view.Remaining - card.Level);
            return;
        }
    }

    static Card? RitualChoiceCard(CardTarget choice)
    {
        int count = choice.Zone == DuelZone.Hand ? duel.HandFor(choice.Side).Count : 5;
        for (int index = 0; index < count; index++)
            if (duel.TryCaptureCardTarget(choice.Side, choice.Zone, index, out var current) && current == choice)
                return choice.Zone == DuelZone.Hand ? duel.HandFor(choice.Side)[index] : duel.Monsters[choice.Side, index];
        return null;
    }

    static void DrawRitualDialog(RitualDialogView view, string text, Texture2D baseTexture, int frameHeight, int textWidth)
    {
        var model = view.Model;
        int centerY = NativeYesNoDialog.CenterY + NativeYesNoDialog.VerticalOffset(model.Counter, effectCosine);
        var bottomTexture = DialogTexture(dialogFrameEntries![1].Name);
        var rect = NativeYesNoDialog.BaseRect(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[0].Value);
        Raylib.DrawTextureRec(baseTexture, new Rectangle(0, 0, rect.Width, Math.Min(rect.Height, baseTexture.Height)),
            new Vector2(rect.X, rect.Y), Color.White);
        var (bx, by) = NativeYesNoDialog.BottomOrigin(centerY, frameHeight, baseTexture.Width, dialogFrameEntries[1].Value);
        Raylib.DrawTexture(bottomTexture, bx, by, Color.White);
        if (!model.Settled) return;

        var (tx, ty) = NativeYesNoDialog.TextOrigin(frameHeight, textWidth);
        DrawDialogText(text, tx, ty, DialogTextWrapWidth(baseTexture.Width), model.RevealedUnits);
        var entries = ritualDialogEntries!;
        var owed = DialogTexture(entries[NativeRitualDialog.OwedStar].Name);
        var paid = DialogTexture(entries[NativeRitualDialog.PaidStar].Name);
        for (int i = 0; i < view.Required; i++)
        {
            var star = NativeRitualDialog.StarSprite(i, view.Required, view.Remaining) == NativeRitualDialog.OwedStar
                ? owed : paid;
            var (x, y) = NativeRitualDialog.StarOrigin(i, view.Required, textWidth, frameHeight, star.Width, star.Height);
            Raylib.DrawTexture(star, x, y, Color.White);
        }
    }
}
