using System.Diagnostics;
using System.Numerics;
using Joey.Cards;
using Joey.Core;
using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// High-definition card faces built in code: frame, name, Attribute, level stars, Type line,
/// description and ATK/DEF come from the DAT (<see cref="CardFaceModel"/>); only the square
/// artwork comes from <see cref="HdArtworkStore"/>. Each face is composed once into a mipmapped
/// texture of <see cref="Width"/>×<see cref="Height"/> (a 59×86 mm card at 8 px/mm).
///
/// Composition switches render targets, so it never happens inside the App's canvas pass:
/// <see cref="TryDraw"/> only draws ready faces and queues the others, and the App calls
/// <see cref="ComposePending"/> before it begins the frame. A card without HD artwork returns
/// false, and the App keeps drawing the original DAT image. Every drawing step is virtual.
/// </summary>
public class CardFaceRenderer : IDisposable
{
    public const int Width = 472, Height = 688;
    /// <summary>Pixels per millimetre of the printed card.</summary>
    protected const float Mm = Width / 59f;

    readonly HdArtworkStore store;
    readonly Dictionary<ushort, Entry> faces = [];
    readonly Queue<Card> pending = new();
    readonly HashSet<ushort> queued = [], missing = [];
    long frame;
    CardFaceFonts? fonts;

    sealed class Entry(RenderTexture2D target)
    {
        public RenderTexture2D Target = target;
        public long LastUsed;
    }

    public CardFaceRenderer(HdArtworkStore store) => this.store = store;

    /// <summary>Most composed faces kept on the GPU (about 1.7 MB each with mipmaps).</summary>
    public int Capacity { get; init; } = 160;
    public int Pending => pending.Count;
    public int Composed => faces.Count;
    protected CardFaceFonts Fonts => fonts ??= CardFaceFonts.Load();

    /// <summary>
    /// Draws the composed face like <c>DrawTexturePro</c> would draw a card texture. Returns false
    /// (and queues the composition) when the face is not ready or the card has no HD artwork.
    /// </summary>
    public virtual bool TryDraw(Card card, Rectangle destination, Vector2 origin, float rotation, Color tint)
    {
        if (faces.TryGetValue(card.Id, out var entry))
        {
            entry.LastUsed = frame;
            Raylib.DrawTexturePro(entry.Target.Texture, new Rectangle(0, 0, Width, -Height),
                destination, origin, rotation, tint);
            return true;
        }
        if (!missing.Contains(card.Id) && queued.Add(card.Id)) pending.Enqueue(card);
        return false;
    }

    /// <summary>Composes queued faces; call outside any BeginTextureMode/BeginDrawing pair.</summary>
    public void ComposePending(TimeSpan budget)
    {
        frame++;
        var clock = Stopwatch.StartNew();
        int composed = 0;
        while (pending.Count > 0 && (composed == 0 || clock.Elapsed < budget))
        {
            var card = pending.Dequeue();
            queued.Remove(card.Id);
            if (faces.ContainsKey(card.Id)) continue;
            if (store.ArtworkPath(card) is not string path || Compose(card, path) is not RenderTexture2D target)
            {
                missing.Add(card.Id);
                continue;
            }
            faces[card.Id] = new Entry(target) { LastUsed = frame };
            composed++;
        }
        Evict();
    }

    RenderTexture2D? Compose(Card card, string artworkPath)
    {
        var art = Raylib.LoadTexture(artworkPath);
        if (!Raylib.IsTextureValid(art)) return null;
        Raylib.GenTextureMipmaps(ref art);
        Raylib.SetTextureFilter(art, TextureFilter.Trilinear);
        _ = Fonts;
        var target = Raylib.LoadRenderTexture(Width, Height);
        Raylib.BeginTextureMode(target);
        Raylib.ClearBackground(Color.Blank);
        // Blend colour normally but accumulate alpha, so translucent text keeps the face opaque.
        Rlgl.SetBlendFactorsSeparate(0x0302, 0x0303, 1, 0x0303, 0x8006, 0x8006);
        Raylib.BeginBlendMode(BlendMode.CustomSeparate);
        Rlgl.DisableBackfaceCulling();
        DrawFace(CardFaceModel.From(card), art);
        Raylib.EndBlendMode();
        Rlgl.EnableBackfaceCulling();
        Raylib.EndTextureMode();
        Raylib.UnloadTexture(art);
        Raylib.GenTextureMipmaps(ref target.Texture);
        Raylib.SetTextureFilter(target.Texture, TextureFilter.Trilinear);
        return target;
    }

    void Evict()
    {
        if (faces.Count <= Capacity) return;
        foreach (var (id, entry) in faces.Where(f => f.Value.LastUsed < frame - 1)
                     .OrderBy(f => f.Value.LastUsed).Take(faces.Count - Capacity).ToList())
        {
            Raylib.UnloadRenderTexture(entry.Target);
            faces.Remove(id);
        }
    }

    public void Dispose()
    {
        foreach (var entry in faces.Values) Raylib.UnloadRenderTexture(entry.Target);
        faces.Clear();
        fonts?.Dispose();
        fonts = null;
        GC.SuppressFinalize(this);
    }

    // ------------------------------------------------------------------ composition

    /// <summary>A rectangle in printed-card millimetres.</summary>
    protected static Rectangle R(float x, float y, float width, float height) =>
        new(x * Mm, y * Mm, width * Mm, height * Mm);

    protected static Vector2 P(float x, float y) => new(x * Mm, y * Mm);

    protected virtual void DrawFace(CardFaceModel card, Texture2D art)
    {
        DrawFrame(card);
        DrawNameBar(card);
        DrawAttribute(card);
        if (card.IsMonster) DrawLevel(card);
        else DrawSpellTrapLine(card);
        DrawArtwork(card, art);
        DrawTextBox(card);
    }

    protected virtual (Color Top, Color Bottom) FrameColors(CardFrame frame) => frame switch
    {
        CardFrame.Normal => (new(232, 196, 118, 255), new(188, 142, 66, 255)),
        CardFrame.Effect => (new(222, 130, 70, 255), new(170, 84, 38, 255)),
        CardFrame.Fusion => (new(166, 122, 194, 255), new(116, 78, 148, 255)),
        CardFrame.Ritual => (new(112, 152, 218, 255), new(68, 104, 172, 255)),
        CardFrame.Token => (new(196, 196, 196, 255), new(138, 138, 138, 255)),
        CardFrame.Spell => (new(42, 164, 134, 255), new(18, 112, 92, 255)),
        _ => (new(198, 84, 144, 255), new(146, 48, 104, 255)),
    };

    protected virtual Color AttributeColor(CardFaceModel card) => card.Frame switch
    {
        CardFrame.Spell => new(28, 150, 118, 255),
        CardFrame.Trap => new(186, 46, 118, 255),
        _ => card.Attribute switch
        {
            CardAttribute.Light => new(226, 190, 46, 255),
            CardAttribute.Dark => new(104, 36, 136, 255),
            CardAttribute.Water => new(36, 104, 196, 255),
            CardAttribute.Fire => new(206, 46, 36, 255),
            CardAttribute.Earth => new(118, 82, 48, 255),
            CardAttribute.Wind => new(46, 156, 64, 255),
            _ => new(90, 90, 90, 255),
        },
    };

    protected virtual void DrawFrame(CardFaceModel card)
    {
        var (top, bottom) = FrameColors(card.Frame);
        Raylib.DrawRectangle(0, 0, Width, Height, new Color(28, 22, 18, 255));
        var inner = R(1.2f, 1.2f, 56.6f, 83.6f);
        Raylib.DrawRectangleGradientV((int)inner.X, (int)inner.Y, (int)inner.Width, (int)inner.Height, top, bottom);
        // Fine diagonal grain, as on printed frames.
        var grain = new Color(255, 255, 255, 14);
        for (float d = -Height; d < Width; d += 0.9f * Mm)
            Raylib.DrawLineEx(new(inner.X + d, inner.Y), new(inner.X + d + inner.Height, inner.Y + inner.Height),
                0.12f * Mm, grain);
        Raylib.DrawRectangleLinesEx(inner, 0.25f * Mm, Shade(top, 1.25f));
    }

    protected virtual void DrawNameBar(CardFaceModel card)
    {
        var (top, _) = FrameColors(card.Frame);
        var bar = R(3.6f, 3.4f, 51.8f, 7.4f);
        Raylib.DrawRectangleRec(bar, Shade(top, 0.92f));
        Raylib.DrawRectangleLinesEx(bar, 0.3f * Mm, Shade(top, 0.55f));
        Raylib.DrawRectangleLinesEx(Inset(bar, 0.3f * Mm), 0.15f * Mm, Shade(top, 1.3f));
        bool light = card.Frame is CardFrame.Spell or CardFrame.Trap;
        var text = light ? new Color(250, 250, 250, 255) : new Color(16, 12, 10, 255);
        FitLine(Fonts.Title, card.Name, new Rectangle(bar.X + 1.2f * Mm, bar.Y, 42.2f * Mm, bar.Height),
            5.2f * Mm, text, light ? new Color(0, 0, 0, 150) : new Color(255, 255, 255, 70));
    }

    static readonly Dictionary<CardAttribute, (string Kanji, string Latin)> attributeMarks = new()
    {
        [CardAttribute.Light] = ("光", "LIGHT"), [CardAttribute.Dark] = ("闇", "DARK"),
        [CardAttribute.Water] = ("水", "WATER"), [CardAttribute.Fire] = ("炎", "FIRE"),
        [CardAttribute.Earth] = ("地", "EARTH"), [CardAttribute.Wind] = ("風", "WIND"),
    };

    protected virtual void DrawAttribute(CardFaceModel card)
    {
        var center = P(51.0f, 7.1f);
        float radius = 3.05f * Mm;
        var color = AttributeColor(card);
        Raylib.DrawCircleV(center, radius, new Color(24, 18, 14, 255));
        Raylib.DrawCircleV(center, radius * 0.9f, Shade(color, 0.7f));
        Raylib.DrawCircleV(center, radius * 0.8f, color);
        Raylib.DrawCircleV(center - new Vector2(radius * 0.22f, radius * 0.25f), radius * 0.45f,
            new Color(255, 255, 255, 40));
        var (kanji, latin) = card.Frame switch
        {
            CardFrame.Spell => ("魔", "SPELL"),
            CardFrame.Trap => ("罠", "TRAP"),
            _ => attributeMarks.GetValueOrDefault(card.Attribute, ("?", "?")),
        };
        if (Fonts.Kanji is Font font) Centered(font, kanji, center, radius * 1.2f, Color.White);
        else Centered(Fonts.Bold, latin, center, radius * (latin.Length > 4 ? 0.5f : 0.62f), Color.White);
    }

    protected virtual void DrawLevel(CardFaceModel card)
    {
        for (int i = 0; i < Math.Min(card.Level, 12); i++)
            DrawStar(P(51.8f - i * 4.25f, 13.4f), 1.9f * Mm);
    }

    protected virtual void DrawStar(Vector2 center, float radius)
    {
        Raylib.DrawCircleV(center, radius, new Color(60, 14, 6, 255));
        Raylib.DrawCircleV(center, radius * 0.88f, new Color(212, 70, 30, 255));
        Raylib.DrawCircleV(center - new Vector2(0, radius * 0.25f), radius * 0.55f, new Color(240, 120, 60, 90));
        FillStar(center, radius * 0.78f, radius * 0.33f, new Color(252, 214, 72, 255));
    }

    protected static void FillStar(Vector2 center, float outer, float inner, Color color)
    {
        var points = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = -MathF.PI / 2 + i * MathF.PI / 5;
            float r = i % 2 == 0 ? outer : inner;
            points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * r;
        }
        for (int i = 0; i < 10; i++) Raylib.DrawTriangle(center, points[i], points[(i + 1) % 10], color);
    }

    protected virtual void DrawSpellTrapLine(CardFaceModel card)
    {
        string label = card.Frame == CardFrame.Spell ? "[SPELL CARD" : "[TRAP CARD";
        bool icon = card.SpellSubtype is >= 1 and <= 6;
        var font = Fonts.Title;
        float size = 3.5f * Mm, right = 54.0f * Mm, y = 11.5f * Mm, icon_ = icon ? size * 1.3f : 0;
        float closeWidth = Measure(font, "]", size), labelWidth = Measure(font, label, size);
        float x = right - closeWidth - icon_ - labelWidth;
        var ink = new Color(16, 12, 10, 255);
        Raylib.DrawTextEx(font, label, new(x, y), size, 0, ink);
        if (icon) DrawSubtypeIcon(card.SpellSubtype, new Vector2(x + labelWidth + icon_ / 2, y + size * 0.52f), size * 0.42f);
        Raylib.DrawTextEx(font, "]", new(right - closeWidth, y), size, 0, ink);
    }

    /// <summary>1 Counter, 2 Field, 3 Equip, 4 Continuous, 5 Quick-Play, 6 Ritual (00402700).</summary>
    protected virtual void DrawSubtypeIcon(int subtype, Vector2 c, float r)
    {
        var red = new Color(178, 24, 36, 255);
        Raylib.DrawCircleV(c, r * 1.08f, new Color(16, 12, 10, 255));
        Raylib.DrawCircleV(c, r * 0.92f, new Color(250, 244, 230, 255));
        float t = r * 0.26f;
        switch (subtype)
        {
            case 1: // Counter: a returning arrow.
                Raylib.DrawRing(c, r * 0.45f, r * 0.45f + t, 40, 320, 24, red);
                Raylib.DrawTriangle(c + new Vector2(r * 0.15f, -r * 0.85f), c + new Vector2(r * 0.75f, -r * 0.35f),
                    c + new Vector2(r * 0.85f, -r * 0.95f), red);
                break;
            case 2: // Field: a compass cross.
                Raylib.DrawRing(c, r * 0.4f, r * 0.4f + t * 0.8f, 0, 360, 24, red);
                Raylib.DrawRectangleV(c - new Vector2(t / 2, r * 0.75f), new Vector2(t, r * 1.5f), red);
                Raylib.DrawRectangleV(c - new Vector2(r * 0.75f, t / 2), new Vector2(r * 1.5f, t), red);
                break;
            case 3: // Equip: a plus sign.
                Raylib.DrawRectangleV(c - new Vector2(t / 2, r * 0.65f), new Vector2(t, r * 1.3f), red);
                Raylib.DrawRectangleV(c - new Vector2(r * 0.65f, t / 2), new Vector2(r * 1.3f, t), red);
                break;
            case 4: // Continuous: an infinity sign.
                Raylib.DrawRing(c - new Vector2(r * 0.33f, 0), r * 0.18f, r * 0.18f + t * 0.8f, 0, 360, 20, red);
                Raylib.DrawRing(c + new Vector2(r * 0.33f, 0), r * 0.18f, r * 0.18f + t * 0.8f, 0, 360, 20, red);
                break;
            case 5: // Quick-Play: a lightning bolt.
                Raylib.DrawTriangle(c + new Vector2(r * 0.25f, -r * 0.75f), c + new Vector2(-r * 0.35f, r * 0.1f),
                    c + new Vector2(r * 0.1f, r * 0.1f), red);
                Raylib.DrawTriangle(c + new Vector2(-r * 0.1f, -r * 0.05f), c + new Vector2(-r * 0.25f, r * 0.75f),
                    c + new Vector2(r * 0.35f, -r * 0.05f), red);
                break;
            case 6: // Ritual: a flame.
                Raylib.DrawCircleV(c + new Vector2(0, r * 0.2f), r * 0.38f, red);
                Raylib.DrawTriangle(c + new Vector2(0, -r * 0.75f), c + new Vector2(-r * 0.36f, r * 0.1f),
                    c + new Vector2(r * 0.36f, r * 0.1f), red);
                break;
        }
    }

    protected virtual void DrawArtwork(CardFaceModel card, Texture2D art)
    {
        var box = R(6.6f, 16.0f, 45.8f, 45.8f);
        Raylib.DrawRectangleRec(box, new Color(30, 26, 24, 255));
        var light = Inset(box, 0.35f * Mm);
        Raylib.DrawRectangleLinesEx(light, 0.2f * Mm, new Color(255, 255, 255, 60));
        var window = Inset(box, 0.65f * Mm);
        // Cover-fit: crop the longer side of the artwork around its centre.
        float side = Math.Min(art.Width, art.Height);
        var source = new Rectangle((art.Width - side) / 2, (art.Height - side) / 2, side, side);
        Raylib.DrawTexturePro(art, source, window, Vector2.Zero, 0, Color.White);
    }

    protected virtual void DrawTextBox(CardFaceModel card)
    {
        var box = R(3.6f, 62.6f, 51.8f, 20.4f);
        Raylib.DrawRectangleGradientV((int)box.X, (int)box.Y, (int)box.Width, (int)box.Height,
            new Color(240, 232, 208, 255), new Color(222, 208, 176, 255));
        Raylib.DrawRectangleLinesEx(box, 0.25f * Mm, new Color(70, 52, 34, 255));
        var ink = new Color(18, 14, 10, 255);
        float left = box.X + 1.0f * Mm, width = box.Width - 2.0f * Mm, y = box.Y + 0.7f * Mm;
        float bottom = box.Y + box.Height - 0.7f * Mm;
        if (card.IsMonster)
        {
            if (card.TypeLine is string type)
            {
                Raylib.DrawTextEx(Fonts.Bold, type, new(left, y), 2.75f * Mm, 0, ink);
                y += 3.3f * Mm;
            }
            float rule = bottom - 3.3f * Mm;
            Raylib.DrawLineEx(new(left, rule), new(left + width, rule), 0.16f * Mm, ink);
            string stats = $"ATK/{card.Attack}  DEF/{card.Defense}";
            float statSize = 2.75f * Mm;
            Raylib.DrawTextEx(Fonts.Bold, stats, new(left + width - Measure(Fonts.Bold, stats, statSize),
                rule + 0.35f * Mm), statSize, 0, ink);
            bottom = rule - 0.3f * Mm;
        }
        var body = card.Frame == CardFrame.Normal ? Fonts.Italic : Fonts.Body;
        Paragraph(body, card.Description, new Rectangle(left, y, width, bottom - y), 2.6f * Mm, 1.25f * Mm, ink);
    }

    // ------------------------------------------------------------------ helpers

    protected static Color Shade(Color color, float factor) => new(
        (byte)Math.Clamp(color.R * factor, 0, 255), (byte)Math.Clamp(color.G * factor, 0, 255),
        (byte)Math.Clamp(color.B * factor, 0, 255), color.A);

    protected static Rectangle Inset(Rectangle r, float by) =>
        new(r.X + by, r.Y + by, r.Width - 2 * by, r.Height - 2 * by);

    protected static float Measure(Font font, string text, float size) => Raylib.MeasureTextEx(font, text, size, 0).X;

    /// <summary>One line, vertically centred, shrunk until it fits the width.</summary>
    protected static void FitLine(Font font, string text, Rectangle box, float size, Color color, Color shadow)
    {
        float width = Measure(font, text, size);
        if (width > box.Width) size *= box.Width / width;
        var at = new Vector2(box.X, box.Y + (box.Height - size) / 2);
        if (shadow.A > 0) Raylib.DrawTextEx(font, text, at + new Vector2(size * 0.04f, size * 0.04f), size, 0, shadow);
        Raylib.DrawTextEx(font, text, at, size, 0, color);
    }

    protected static void Centered(Font font, string text, Vector2 center, float size, Color color)
    {
        var extent = Raylib.MeasureTextEx(font, text, size, 0);
        Raylib.DrawTextEx(font, text, center - extent / 2, size, 0, color);
    }

    /// <summary>Word-wrapped text, shrunk from <paramref name="size"/> down to <paramref name="minimum"/> to fit.</summary>
    protected static void Paragraph(Font font, string text, Rectangle box, float size, float minimum, Color color)
    {
        List<string> lines;
        float lineHeight;
        while (true)
        {
            lines = Wrap(font, text, size, box.Width);
            lineHeight = size * 1.12f;
            if (lines.Count * lineHeight <= box.Height || size <= minimum) break;
            size = Math.Max(minimum, size * 0.94f);
        }
        float y = box.Y;
        foreach (string line in lines)
        {
            if (y + size > box.Y + box.Height + size * 0.2f) break;
            Raylib.DrawTextEx(font, line, new(box.X, y), size, 0, color);
            y += lineHeight;
        }
    }

    protected static List<string> Wrap(Font font, string text, float size, float width)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Measure(font, candidate, size) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = candidate;
            }
            lines.Add(line);
        }
        return lines;
    }
}

/// <summary>System fonts of the card faces (never bundled). Missing faces fall back to raylib's font.</summary>
public sealed class CardFaceFonts : IDisposable
{
    public Font Title { get; private init; }
    public Font Body { get; private init; }
    public Font Bold { get; private init; }
    public Font Italic { get; private init; }
    /// <summary>A Japanese font for the Attribute kanji, when the system has one.</summary>
    public Font? Kanji { get; private init; }
    readonly List<Font> owned = [];

    public static CardFaceFonts Load()
    {
        var fonts = new List<Font>();
        Font Pick(int size, params string[] names)
        {
            if (SystemFonts.Load(size, SystemFonts.Latin, names) is Font font) { fonts.Add(font); return font; }
            return Raylib.GetFontDefault();
        }
        var title = Pick(72, "LiberationSerif-Bold.ttf", "timesbd.ttf", "Times New Roman Bold.ttf",
            "NotoSerif-Bold.ttf", "DejaVuSerif-Bold.ttf");
        var body = Pick(48, "LiberationSans-Regular.ttf", "arial.ttf", "Arial.ttf", "NotoSans-Regular.ttf",
            "DejaVuSans.ttf");
        var bold = Pick(48, "LiberationSans-Bold.ttf", "arialbd.ttf", "Arial Bold.ttf", "NotoSans-Bold.ttf",
            "DejaVuSans-Bold.ttf");
        var italic = Pick(48, "LiberationSans-Italic.ttf", "ariali.ttf", "Arial Italic.ttf",
            "NotoSans-Italic.ttf", "DejaVuSans-Oblique.ttf");
        int[] kanji = [.. "光闇水炎地風魔罠?".Select(c => (int)c)];
        var japanese = SystemFonts.Load(96, kanji, "YuGothB.ttc", "meiryob.ttc", "msgothic.ttc",
            "NotoSansCJKjp-Bold.otf", "NotoSansCJK-Bold.ttc", "DroidSansJapanese.ttf", "DroidSansFallbackFull.ttf",
            "ヒラギノ角ゴシック W6.ttc");
        if (japanese is Font j) fonts.Add(j);
        var result = new CardFaceFonts { Title = title, Body = body, Bold = bold, Italic = italic, Kanji = japanese };
        result.owned.AddRange(fonts);
        return result;
    }

    public void Dispose()
    {
        foreach (var font in owned) Raylib.UnloadFont(font);
        owned.Clear();
    }
}
