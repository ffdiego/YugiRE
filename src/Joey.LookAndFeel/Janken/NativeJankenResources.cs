namespace Joey.LookAndFeel;

/// <summary>
/// V50: j\janken\janken.txt, read by the scene's Init 0045E670 through 0040EED0. Each non-comment line is one
/// resource, numbered in order (index 0x19 = jya_eye_1, 0x21 = belt1, 0x27 = bg_kabe_l, as the Draw routines use
/// them); the optional second field is the position X * 1000 + Y (read as pos / 1000, pos % 1000). "?" stands for
/// the language letter (e, f, g, i, s).
/// </summary>
public sealed class NativeJankenResources
{
    public const string Manifest = @"j\janken\janken.txt";
    const string Folder = @"j\janken\";

    readonly string[] names;
    readonly int[] positions;

    NativeJankenResources(string[] names, int[] positions)
    {
        this.names = names;
        this.positions = positions;
    }

    public int Count => names.Length;
    public string Name(int index) => names[index];
    public int Position(int index) => positions[index];
    public IReadOnlyList<string> Names => names;

    public static NativeJankenResources Parse(string text, char language = 'e')
    {
        var names = new List<string>();
        var positions = new List<int>();
        foreach (string raw in text.Split('\n'))
        {
            int comment = raw.IndexOf("//", StringComparison.Ordinal);
            string line = (comment >= 0 ? raw[..comment] : raw).Trim();
            if (line.Length == 0) continue;
            string[] fields = line.Split((char[])['\t', ' '], StringSplitOptions.RemoveEmptyEntries);
            names.Add(Folder + fields[0].Replace('?', language));
            positions.Add(fields.Length > 1 && int.TryParse(fields[1], out int position) ? position : 0);
        }
        if (names.Count <= NativeJankenScene.FillRight)
            throw new InvalidDataException($"{Manifest}: expected at least {NativeJankenScene.FillRight + 1} resources, found {names.Count}.");
        if (!names[NativeJankenScene.CrateEye].EndsWith("jya_eye_1.bmp", StringComparison.OrdinalIgnoreCase) ||
            !names[NativeJankenScene.BeltFirst].EndsWith("belt1.bmp", StringComparison.OrdinalIgnoreCase) ||
            !names[NativeJankenScene.WallLeft].EndsWith("bg_kabe_l.bmp", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{Manifest}: unexpected resource order.");
        return new([.. names], [.. positions]);
    }
}
