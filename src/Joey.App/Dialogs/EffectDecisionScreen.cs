using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    // Presentation preference only. OFF declines optional costs rather than
    // silently accepting them; no native-CPU decision policy is claimed.
    private static EffectPromptMode optionalEffectPrompts = EffectPromptMode.Ask;

    const string DialogPrefix = @"j\duel\dialog\";
    // 0043E2D0 loads duel/dialog/button_?.txt; the English Joey uses 'e'.
    const char DialogLocale = 'e';

    /// <summary>
    /// One native type-1 question. <paramref name="key"/> identifies the request
    /// (a Core decision or a response window); <paramref name="isCurrent"/> drops
    /// the view if something else answered it; <paramref name="answer"/> runs
    /// once, when closing starts (0043E0A0).
    /// </summary>
    sealed class YesNoDialogView(object key, string text, Func<bool> isCurrent, Action<bool> answer,
        NativeYesNoButton[]? buttons = null)
    {
        /// <summary>Yes/no (type 1, 0043F740) or the single OK of the type-0 prompt window (0043F120).</summary>
        public NativeYesNoButton[] Buttons { get; } = buttons ?? [NativeYesNoButton.Yes, NativeYesNoButton.No];
        public bool IsPrompt => Buttons.Length == 1;
        /// <summary>The option window (types 2/3, 0043FD20): one `3taku` button per option line, no cancel.</summary>
        public bool IsOptions => NativeYesNoDialog.OptionIndex(Buttons[0]) is not null;
        /// <summary>Option windows only: runs with the chosen 0-based option when closing starts.</summary>
        public Action<int>? Choose { get; init; }
        /// <summary>Option windows only: the option the cancel gives (004401C0 with a default answer ≥ 0); null: no cancel.</summary>
        public int? CancelOption { get; init; }
        public object Key { get; } = key;
        public string Text { get; } = text;
        public Func<bool> IsCurrent { get; } = isCurrent;
        public Action<bool> Answer { get; } = answer;
        public NativeYesNoDialog Model { get; } = new();
        public NativeWindowDrag Drag { get; } = new();
        public PresentationTickClock Clock { get; } = new();
        public bool Submitted { get; set; }
    }

    static YesNoDialogView? yesNoDialog;
    static IReadOnlyList<(string Name, int Value)>? dialogFrameEntries, dialogButtonEntries;
    static bool dialogResourcesMissing;

    static bool ResolvePresentedDecision(long id, EffectDecisionAnswer answer)
    {
        if (queuedDuel?.PendingDecision is { } pending)
        {
            if (pending.Id != id || !duel.Submit(new DecisionIntent(id, answer), out _)) return false;
            message = "Decision admitted.";
            return true;
        }
        message = "No queued effect decision is available.";
        return false;
    }

    // Native dlg texts with their @ colour tags (dlg_texteng.bin).
    static string DecisionText(PendingEffectDecision request) => request.Kind switch
    {
        EffectDecisionKind.OptionalEffect => request.Text ?? $"Activate the effect of @2{request.Source.Name}@0?", // 0xFA
        EffectDecisionKind.ActivateCard => ActivationPromptText(request.Prompt, request.Owner),
        EffectDecisionKind.CoinCall => CoinCallText, // legacy fallback only; the native window is type 7
        _ => $"Do you wish to pay @3{request.LifePointCost}LP@0 to Special-Summon @2{request.Source.Name}@0 " +
             "in your next @2Standby Phase@0?" // 0x48
    };

    /// <summary>
    /// 00597B50: the latest event's line, a line break and dlg 0x10D. Wording is
    /// relative to the asked player (the human; the CPU is never shown a window).
    /// Observed by the maintainer: Mirror Force against an attack shows
    /// "Your opponent has declared battle." + "Activate the effect of a card?".
    /// </summary>
    static string ActivationPromptText(ActivationPrompt? prompt, int asked)
    {
        const string Activate = "Activate the effect of a card?"; // dlg 0x10D
        if (prompt is not { } p) return Activate;
        // 005BAAB0: a chain question names the card just activated, one sentence.
        if (p is { Event: ActivationPromptEvent.ChainLink, ChainedTo: { } linked })
            return linked.ClassCode < 21
                ? $"@2{linked.Name}@0's effect is activated. @3Chain@0 another card?" // dlg 7
                : $"@2{linked.Name}@0 is activated. @3Chain@0 another card?";          // dlg 8
        bool self = p.Actor == asked;
        string line = p.Event switch
        {
            ActivationPromptEvent.Summoned => self ? "You succeeded in @3summoning@0 a monster." // 0xFC
                : "Your opponent succeeded in @3summoning@0 a monster.",                         // 0xFD
            ActivationPromptEvent.FlipSummoned => self ? "You succeeded in @3flip summoning@0 a monster." // 0xFE
                : "Your opponent succeeded in @3flip summoning@0 a monster.",                             // 0xFF
            ActivationPromptEvent.SpecialSummoned => self ? "You succeeded in @3special summoning@0 a monster." // 0x100
                : "Your opponent succeeded in @3special summoning@0 a monster.",                                 // 0x101
            ActivationPromptEvent.MonsterSet => self ? "You @3Set@0 a monster." : "Your opponent @3Set@0 a monster.", // 0xAF/0xB0
            ActivationPromptEvent.PositionChanged => "Monster's positioning has been changed.",                     // 0xB2
            ActivationPromptEvent.BattleDeclared => self ? "You have declared battle." : "Your opponent has declared battle.", // 0xB6/0xB7
            ActivationPromptEvent.BattleDamage => self ? "You have suffered damage as a result of battle."           // 0xB9
                : "You have delivered damage to your opponent as a result of battle.",                              // 0xBA
            ActivationPromptEvent.Damage => self ? "You have received damage." : "You have damaged your opponent.", // 0xBD/0xBE
            ActivationPromptEvent.SentToGraveyard => "The card(s) has/have been sent to the Graveyard.",             // 0x10C
            ActivationPromptEvent.ReturnedToHand => "A monster on the Field has been returned to the hand.",         // 0xC7
            ActivationPromptEvent.CardsDrawn => "A player drew a card.",                                             // 0xC5/0xC6
            ActivationPromptEvent.TurnEnding => "Your opponent is about to end his turn.",                          // 0xFB
            _ => "Your opponent's Battle Phase will soon end.",                                                     // 0x110
        };
        return line + "\n" + Activate;
    }

    static bool LoadDialogResources()
    {
        if (dialogFrameEntries is not null) return true;
        if (dialogResourcesMissing || graphics is null) return false; // headless checks load no DAT
        try
        {
            dialogFrameEntries = NativeDialogManifest.Parse(graphics.ReadText(DialogPrefix + "dialog.txt"));
            dialogButtonEntries = NativeDialogManifest.Parse(
                graphics.ReadText(DialogPrefix + $"button_{DialogLocale}.txt"))
                .Select(e => (e.Name.Replace('?', DialogLocale), e.Value)).ToList();
            if (dialogFrameEntries.Count < 2 || dialogButtonEntries.Count < 21)
                throw new InvalidDataException("Unexpected dialog manifest layout.");
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or KeyNotFoundException or InvalidOperationException)
        {
            Console.Error.WriteLine("[dialog] legacy prompt fallback: " + ex.Message);
            dialogFrameEntries = dialogButtonEntries = null;
            dialogResourcesMissing = true;
            return false;
        }
    }

    static Texture2D DialogTexture(string name) => name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase)
        ? graphics.CornerKeyedBitmapTexture(DialogPrefix + name)
        : graphics.Texture(DialogPrefix + name);

    /// <summary>Called while the Core waits for this side's yes/no decision.</summary>
    static void DrawEffectDecisionOverlay()
    {
        if (queuedDuel?.PendingDecision is not { } request) return;
        // The native type-9 window (RitualDialogScreen) carries the ritual picks.
        if (request.Kind == EffectDecisionKind.RitualTribute && NativeRitualWindowAvailable()) return;
        if (!LoadDialogResources())
        {
            DrawLegacyEffectDecision(request);
            return;
        }
        long id = request.Id;
        // ActivateCard: "yes" only frees the field; the player then clicks one of the Core's choices, on the
        // field or in the own hand (the native window never picks the card: dlg 0xCC, then 0xCD/0xCE "Please
        // select a Spell or Trap card to activate"). Only a choice nowhere on screen keeps the generic question.
        if (request is { Kind: EffectDecisionKind.ActivateCard, Choices: { Count: > 0 } choices } &&
            choices.All(choice => ResponseOptionBounds(choice) is not null))
        {
            RunResponseWindow(id, DecisionText(request), choices,
                index =>
                {
                    if (index is not int i)
                        ResolvePresentedDecision(id, EffectDecisionAnswer.Decline);
                    else if (queuedDuel?.PendingDecision?.Id == id &&
                             duel.Submit(new DecisionIntent(id, EffectDecisionAnswer.Accept, choices[i]), out _))
                        message = "Decision admitted.";
                    ClearDuelSelection();
                },
                () => queuedDuel?.PendingDecision?.Id == id);
            return;
        }
        if (request.Kind == EffectDecisionKind.Notice)
        {
            ShowPromptDialog(id, request.Text ?? "", () => queuedDuel?.PendingDecision?.Id == id,
                () => ResolvePresentedDecision(id, EffectDecisionAnswer.Accept));
            return;
        }
        if (request.Kind == EffectDecisionKind.CoinCall)
        {
            ShowCoinCallDialog(id);
            return;
        }
        if (request is { Kind: EffectDecisionKind.ChooseOption, OptionCount: > 0 })
        {
            ShowOptionDialog(id, request.Text ?? "", request.OptionCount, request.CancelOption, () => queuedDuel?.PendingDecision?.Id == id,
                option =>
                {
                    if (queuedDuel?.PendingDecision?.Id == id &&
                        duel.Submit(new DecisionIntent(id, EffectDecisionAnswer.Accept, Option: option), out _))
                        message = "Decision admitted.";
                    ClearDuelSelection();
                });
            return;
        }
        if (request.Kind == EffectDecisionKind.SummonPosition)
        {
            ShowPositionDialog(id, request.Source, PositionDefenseFaceDown(request),
                () => queuedDuel?.PendingDecision?.Id == id,
                defense =>
                {
                    if (ResolvePresentedDecision(id, defense ? EffectDecisionAnswer.Decline : EffectDecisionAnswer.Accept))
                        ClearDuelSelection();
                });
            return;
        }
        ShowYesNoDialog(id, DecisionText(request),
            () => queuedDuel?.PendingDecision?.Id == id,
            yes =>
            {
                if (ResolvePresentedDecision(id, yes ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline))
                    ClearDuelSelection();
            });
    }

    static void ShowYesNoDialog(object key, string text, Func<bool> isCurrent, Action<bool> answer)
    {
        if (yesNoDialog is null || !Equals(yesNoDialog.Key, key))
            yesNoDialog = new YesNoDialogView(key, text, isCurrent, answer);
    }

    /// <summary>
    /// The native type-0 window: any prompt text set by 005BF800 with no window type after it opens it (005BF800 arms
    /// 00A53774 and resets the type 00A53770 to 0; the main loop 005BC669 calls the dispatcher 005BF9C0 → 0043F120).
    /// One OK button (button_e.txt group 0); <paramref name="acknowledged"/> runs when it closes.
    /// </summary>
    static void ShowPromptDialog(object key, string text, Func<bool> isCurrent, Action acknowledged)
    {
        if (yesNoDialog is null || !Equals(yesNoDialog.Key, key))
            yesNoDialog = new YesNoDialogView(key, text, isCurrent, _ => acknowledged(), [NativeYesNoButton.Ok]);
    }

    /// <summary>
    /// The native option window (005BF9A0 type 2/3 → 0043FD20, vtable 005DADA8): the text lists the options on its last
    /// <paramref name="count"/> lines and a `3taku` button lies on each. Its input (004401C0) cancels only with a default
    /// answer (+F0h ≥ 0): that answer, at once, with no button animation. The dispatcher 005BF9C0 gives type 2 (2 buttons) -1 and
    /// type 3 (3 buttons) the caller's argument (Kunai with Chain: -1; 7 Completed is type 2: no cancel either).
    /// </summary>
    static void ShowOptionDialog(object key, string text, int count, int? cancelOption, Func<bool> isCurrent, Action<int> choose)
    {
        if (yesNoDialog is null || !Equals(yesNoDialog.Key, key))
            yesNoDialog = new YesNoDialogView(key, text, isCurrent, _ => { },
                Enumerable.Range(0, count).Select(NativeYesNoDialog.Option).ToArray()) { Choose = choose, CancelOption = cancelOption };
    }

    /// <summary>Runs every duel frame so the closing slide outlives the Core decision.</summary>
    static void AdvanceAndDrawYesNoDialog(TimeSpan elapsed)
    {
        if (yesNoDialog is not { } view || dialogFrameEntries is null || dialogButtonEntries is null) return;
        // Answered elsewhere (console, script, new duel): nothing native to close.
        if (!view.Submitted && !view.IsCurrent())
        {
            yesNoDialog = null;
            return;
        }
        var model = view.Model;
        var layout = MeasureYesNoDialog(view);

        // Input is read once per render frame, before the native Updates.
        bool active = model.Settled && !model.AnswerPending && !view.Submitted;
        bool dragging = ContinueWindowDrag(view.Drag, active, layout.BaseWidth, layout.FrameHeight);
        bool onButton = false;
        if (active && !dragging && !ConsoleCapturesInput)
        {
            using var space = new WindowSpace(view.Drag, draw: false);
            var hovered = HoveredYesNoButton(view, layout);
            onButton = hovered is not null;
            model.SetHover(hovered);
            // Capture 81: the cancel closes on the right-button release, without
            // lighting "no". Holding it earlier skips the prompt (AdvanceQueuedDuel). The OK window has no cancel:
            // its input entry (vtable 005DACF8 +20h, 0043F4D0) only runs the button, while the yes/no one (0043FAF0)
            // reads the right button (+34h) or key 0x14.
            if (!view.IsPrompt && (!view.IsOptions || view.CancelOption is not null) && !debugOverlay.CapturesPointerPress &&
                Raylib.IsMouseButtonReleased(MouseButton.Right))
                model.Cancel();
            else
            {
                if (PointerPressed(MouseButton.Left)) model.PointerDown();
                if (Raylib.IsMouseButtonReleased(MouseButton.Left)) model.PointerUp();
                if (Raylib.IsKeyPressed(KeyboardKey.Enter))
                    model.Click(model.Hovered ?? view.Buttons[0]);
            }
        }
        if (!dragging) BeginWindowDrag(view.Drag, active && !model.AnswerPending, layout.BaseWidth, layout.FrameHeight, onButton);

        int updates = presentation.Style.PlayAnimations ? view.Clock.Advance(elapsed, presentation.Style) : 64;
        for (int i = 0; i < updates && !model.Closed; i++)
        {
            model.Update();
            // Instant profile: no Draw consumes the press counter, so do it here.
            if (!presentation.Style.PlayAnimations) model.AfterButtonsDrawn();
        }
        // The answer is written when closing starts (0043E0A0 -> 005BFCC0).
        if (model.Closing && !view.Submitted && model.Answer is bool yes)
        {
            view.Submitted = true;
            if (view.Choose is { } choose)
            {
                // A click gives its option; the cancel (no button chosen) gives the window's default answer.
                if ((model.Chosen is { } chosen ? NativeYesNoDialog.OptionIndex(chosen) : view.CancelOption) is int option)
                    choose(option);
            }
            else view.Answer(yes);
        }
        if (model.Closed)
        {
            yesNoDialog = null;
            return;
        }
        using (new WindowSpace(view.Drag, draw: true))
            DrawYesNoDialog(view, layout);
    }

    readonly record struct YesNoLayout(int FrameHeight, int BaseWidth, int TextWidth, int TextHeight);

    static YesNoLayout MeasureYesNoDialog(YesNoDialogView view)
    {
        var baseTexture = DialogTexture(dialogFrameEntries![0].Name);
        var (width, height) = MeasureDialogText(view.Text, DialogTextWrapWidth(baseTexture.Width));
        return new(NativeYesNoDialog.FrameHeight(height + NativeDialogText.BlockPadding, buttonBand: !view.IsOptions),
                   baseTexture.Width, width, height);
    }

    /// <summary>A button's centre: yes/no/OK by their button_e.txt offsets, options on their text lines.</summary>
    static (int X, int Y) YesNoButtonCenter(YesNoDialogView view, YesNoLayout layout, NativeYesNoButton button)
    {
        int id = NativeYesNoDialog.Group(button) * 4;
        int offsetX = dialogButtonEntries![id].Value, offsetY = dialogButtonEntries[id + 1].Value;
        return NativeYesNoDialog.OptionIndex(button) is int option
            ? NativeYesNoDialog.OptionCenter(layout.FrameHeight, layout.TextHeight + NativeDialogText.BlockPadding,
                option, view.Buttons.Length, offsetX, offsetY)
            : NativeYesNoDialog.ButtonCenter(layout.FrameHeight, offsetX, offsetY);
    }

    // 00488140/00487E70: text area width = base width - 2*areaX, wrapped at that minus 8.
    static int DialogTextWrapWidth(int baseWidth) =>
        baseWidth - 2 * (dialogFrameEntries![0].Value / 1000) - 8;

    static NativeYesNoButton? HoveredYesNoButton(YesNoDialogView view, YesNoLayout layout)
    {
        foreach (var button in view.Buttons)
        {
            int id = NativeYesNoDialog.Group(button) * 4;
            var mask = DialogTexture(dialogButtonEntries![id].Name);
            var (cx, cy) = YesNoButtonCenter(view, layout, button);
            var bounds = new Rectangle(cx - mask.Width / 2, cy - mask.Height / 2, mask.Width, mask.Height);
            if (Hit(bounds)) return button;
        }
        return null;
    }

    static void DrawYesNoDialog(YesNoDialogView view, YesNoLayout layout)
    {
        var model = view.Model;
        int offset = NativeYesNoDialog.VerticalOffset(model.Counter, effectCosine);
        int centerY = NativeYesNoDialog.CenterY + offset;
        var baseTexture = DialogTexture(dialogFrameEntries![0].Name);
        var bottomTexture = DialogTexture(dialogFrameEntries[1].Name);
        var rect = NativeYesNoDialog.BaseRect(centerY, layout.FrameHeight, baseTexture.Width,
            dialogFrameEntries[0].Value);
        Raylib.DrawTextureRec(baseTexture, new Rectangle(0, 0, rect.Width, Math.Min(rect.Height, baseTexture.Height)),
            new System.Numerics.Vector2(rect.X, rect.Y), Color.White);
        var (bx, by) = NativeYesNoDialog.BottomOrigin(centerY, layout.FrameHeight, baseTexture.Width,
            dialogFrameEntries[1].Value);
        Raylib.DrawTexture(bottomTexture, bx, by, Color.White);
        if (!model.DrawsContents) return;

        var (tx, ty) = NativeYesNoDialog.TextOrigin(layout.FrameHeight, layout.TextWidth);
        // The option window draws its buttons first and the text over them (00440470); the others the other way round.
        if (!view.IsOptions)
            DrawDialogText(view.Text, tx, ty, DialogTextWrapWidth(baseTexture.Width), model.RevealedUnits);
        foreach (var button in view.Buttons)
        {
            int id = NativeYesNoDialog.Group(button) * 4;
            var mask = DialogTexture(dialogButtonEntries![id].Name);
            var (cx, cy) = YesNoButtonCenter(view, layout, button);
            var face = DialogTexture(dialogButtonEntries[id + NativeYesNoDialog.FaceEntry(model.Face(button))].Name);
            Raylib.DrawTexture(face, cx - mask.Width / 2, cy - mask.Height / 2, Color.White);
            if (model.CircleFrame(button) is int frame)
            {
                var circle = DialogTexture(dialogButtonEntries[0x11 + frame].Name);
                Raylib.DrawTexture(circle, cx - circle.Width / 2 + dialogButtonEntries[id + 2].Value,
                    cy - circle.Height / 2, Color.White);
            }
        }
        // 004402A0 calls the text object's +10h with -1 instead of 1 (004880E0): the whole text at once (inferred: the
        // window shows its text and -1 is the only argument), not one unit per Update.
        if (view.IsOptions)
            DrawDialogText(view.Text, tx, ty, DialogTextWrapWidth(baseTexture.Width), int.MaxValue);
        model.AfterButtonsDrawn();
    }

    static void DrawLegacyEffectDecision(PendingEffectDecision request)
    {
        // Diagnostic fallback when the DAT dialog bank is unavailable.
        bool activate = request.Kind == EffectDecisionKind.ActivateCard;
        bool optional = request.Kind == EffectDecisionKind.OptionalEffect;
        Raylib.DrawRectangle(238, 126, 535, 340, new Color(7, 15, 28, 250));
        Raylib.DrawRectangleLines(238, 126, 535, 340, Gold);
        Label(NativeDialogText.Plain(DecisionText(request)), 258, 224, 14);
        if (activate && PointerPressed(MouseButton.Right))
        {
            if (ResolvePresentedDecision(request.Id, EffectDecisionAnswer.Decline)) ClearDuelSelection();
            return;
        }
        if (Button(activate || optional ? "Activate" : "Pay LP", 258, 332, 205, 40))
        {
            if (ResolvePresentedDecision(request.Id, EffectDecisionAnswer.Accept)) ClearDuelSelection();
            return;
        }
        if (Button("Decline", 490, 332, 205, 40) &&
            ResolvePresentedDecision(request.Id, EffectDecisionAnswer.Decline))
            ClearDuelSelection();
    }
}

static partial class Game
{
    static int MeasureDialogRun(string text) => duelTheme.DialogTextFont() is Font font
        ? (int)MathF.Ceiling(Raylib.MeasureTextEx(font, text, NativeDialogText.FontSize, 0).X)
        : Raylib.MeasureText(text, NativeDialogText.FontSize);

    static (int Width, int Height) MeasureDialogText(string text, int wrapWidth)
    {
        var lines = NativeDialogText.Wrap(text, wrapWidth, MeasureDialogRun);
        int width = lines.Max(line => MeasureDialogRun(string.Concat(line.Select(run => run.Text)).TrimEnd()));
        return (width, lines.Count * NativeDialogText.LineHeight);
    }

    static void DrawDialogText(string text, int x, int y, int wrapWidth, int revealedUnits)
    {
        // Lines are left-aligned inside the block centred on the full text width.
        var lines = NativeDialogText.Reveal(
            NativeDialogText.Wrap(text, wrapWidth, MeasureDialogRun), revealedUnits);
        for (int i = 0; i < lines.Count; i++)
        {
            int cursor = x;
            foreach (var run in lines[i])
            {
                var (r, g, b) = NativeDialogText.Color(run.Color);
                var tint = new Color(r, g, b, (byte)255);
                var position = new System.Numerics.Vector2(cursor, y + i * NativeDialogText.LineHeight);
                if (duelTheme.DialogTextFont() is Font font)
                    Raylib.DrawTextEx(font, run.Text, position, NativeDialogText.FontSize, 0, tint);
                else Raylib.DrawText(run.Text, (int)position.X, (int)position.Y, NativeDialogText.FontSize, tint);
                cursor += MeasureDialogRun(run.Text);
            }
        }
    }
}
