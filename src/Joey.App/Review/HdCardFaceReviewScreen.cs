using Joey.Core;
using Joey.LookAndFeel.Enhanced;
using Joey.LookAndFeel.Enhanced.CardFaces;
using Raylib_cs;
using System.Globalization;
using System.Numerics;

static partial class Game
{
    /// <summary>
    /// --enhanced --hd-card-review=OUT.png [--hd-card-ids=ID,ID,...]: composes HD card faces and
    /// writes them side by side at 60% scale, without opening a screen. Without ids, the first
    /// card of every frame family and Spell/Trap subtype that has cached artwork is shown.
    /// </summary>
    static int RunHdCardFaceReview(string output, string? ids)
    {
        if (cardFaces is null)
        {
            Console.Error.WriteLine("[hd-card-review] requires --enhanced.");
            return 1;
        }
        var store = new HdArtworkStore(enhanced!.ArtworkDirectory);
        List<Card> selection = ids is null
            ? [.. playableCards.Where(card => store.ArtworkPath(card) is not null)
                .GroupBy(card => (CardFaceModel.From(card).Frame, card.SpellSubtype))
                .OrderBy(group => group.Key).Select(group => group.First())]
            : [.. ids.Split(',').Select(id => ushort.Parse(id, CultureInfo.InvariantCulture))
                .Select(id => cards.FirstOrDefault(card => card.Id == id)).OfType<Card>()];
        if (ids is not null && selection.Count != ids.Split(',').Length)
        {
            Console.Error.WriteLine("[hd-card-review] unknown card ID in --hd-card-ids.");
            return 1;
        }
        foreach (var card in selection)
            cardFaces.TryDraw(card, default, default, 0, Color.White);
        while (cardFaces.Pending > 0) cardFaces.ComposePending(TimeSpan.FromSeconds(1));

        const float scale = 0.6f;
        const int columns = 6, gap = 12;
        int cellWidth = (int)(CardFaceRenderer.Width * scale), cellHeight = (int)(CardFaceRenderer.Height * scale);
        int rows = (selection.Count + columns - 1) / columns;
        int width = gap + Math.Min(columns, selection.Count) * (cellWidth + gap), height = gap + rows * (cellHeight + gap);
        var sheet = Raylib.LoadRenderTexture(width, height);
        Raylib.BeginTextureMode(sheet);
        Raylib.ClearBackground(Background);
        int drawn = 0;
        for (int i = 0; i < selection.Count; i++)
        {
            var cell = new Rectangle(gap + i % columns * (cellWidth + gap), gap + i / columns * (cellHeight + gap),
                cellWidth, cellHeight);
            if (cardFaces.TryDraw(selection[i], cell, Vector2.Zero, 0, Color.White)) drawn++;
            else Console.Error.WriteLine($"[hd-card-review] no HD face for {selection[i].Id} {selection[i].Name}");
        }
        Raylib.EndTextureMode();
        var image = Raylib.LoadImageFromTexture(sheet.Texture);
        Raylib.ImageFlipVertical(ref image);
        Raylib.ExportImage(image, output);
        Raylib.UnloadImage(image);
        Raylib.UnloadRenderTexture(sheet);
        Console.WriteLine($"[hd-card-review] {drawn}/{selection.Count} faces -> {output}");
        foreach (var card in selection) Console.WriteLine($"  {card.Id} {card.Name}");
        return drawn == selection.Count ? 0 : 1;
    }
}
