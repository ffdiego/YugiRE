using System.Text;

namespace Joey.LookAndFeel;

/// <summary>
/// The dlg text table of the DAT: <c>bin#/dlg_indx???.bin</c> holds uint32 offsets into
/// <c>bin#/dlg_text???.bin</c>, whose entries end in NUL. 005BF800 and 005BDF40 take these ids.
/// </summary>
public sealed class NativeDialogTable(byte[] index, byte[] text)
{
    public const string IndexEnglish = @"bin#\dlg_indxeng.bin";
    public const string TextEnglish = @"bin#\dlg_texteng.bin";

    public int Count => index.Length / 4;

    public string this[int id]
    {
        get
        {
            if (id < 0 || id >= Count) throw new ArgumentOutOfRangeException(nameof(id));
            int start = BitConverter.ToInt32(index, id * 4);
            int end = Array.IndexOf(text, (byte)0, start);
            return Encoding.Latin1.GetString(text, start, (end < 0 ? text.Length : end) - start);
        }
    }

    /// <summary>
    /// 005BDF40: copies the template and replaces only its first <c>%s</c> with the argument.
    /// </summary>
    public static string Format(string template, string argument)
    {
        int at = template.IndexOf("%s", StringComparison.Ordinal);
        return at < 0 ? template : template[..at] + argument + template[(at + 2)..];
    }
}

/// <summary>
/// V48: the field-target prompt of card effects, read from joey_pc.exe (db8fe7b7…). The shared target-preparation
/// step 00593440 (13 callers, 63 card resources in card_callback_slots) calls 00592BB0 once candidates exist
/// (0059DCA0); 00592BB0 maps the card's resource id (CARD_ID.bin, 004022E0) to a dlg text and calls 005BF800 with
/// no window type, so the type-0 OK window shows it; the target is then picked on the field (step 1, 005929D0 /
/// 005BEED0 / 0059DC50). Assembly confirmed by decompilation; only Stop Defense–like flows were not captured.
/// </summary>
public static class NativeTargetPrompt
{
    /// <summary>A dlg template, optionally with the argument of its first <c>%s</c> (005BDF40).</summary>
    public abstract record Text;
    public sealed record Dialog(int Id) : Text;
    /// <summary>Template id, then a dlg id for the <c>%s</c>.</summary>
    public sealed record WithDialog(int Id, int Argument) : Text;
    /// <summary>Template id, then the name of a card resource (00402460 → 00402290).</summary>
    public sealed record WithCardName(int Id, int CardResource) : Text;
    /// <summary>Makiu (0x4E0): 0x97 with a card name, then the result with a dlg id.</summary>
    public sealed record WithCardNameThenDialog(int Id, int CardResource, int Argument) : Text;

    /// <summary>00592BB0's fallback: "Designate 1 monster."</summary>
    public const int DefaultDialog = 0x6F;

    // Every resource whose target_preparation callback reaches 00593440: 00593970, 00593BA0, 005944D0, 00594810,
    // 00594860, 00594A10, 00594B70, 00594BB0, 005952C0, 00595310, 005974D0, 00597520, 00597570.
    static readonly HashSet<int> Users =
    [
        83, 94, 119, 223, 319, 348, 468, 499, 500, 540, 579, 640, 684, 729, 730, 742, 939, 969, 990, 1004, 1009,
        1015, 1016, 1023, 1027, 1043, 1068, 1072, 1075, 1076, 1079, 1082, 1094, 1134, 1135, 1157, 1158, 1211, 1220,
        1244, 1246, 1248, 1255, 1301, 1316, 1319, 1325, 1330, 1332, 1334, 1337, 1417, 1428, 1451, 1514, 1517, 1519,
        1527, 1529, 1534, 1539, 1545, 1546
    ];

    /// <summary>True when the card's effect asks for its field target through 00593440.</summary>
    public static bool Uses(int resourceId) => Users.Contains(resourceId);

    /// <summary>00592BB0: the prompt for a card resource.</summary>
    public static Text For(int resourceId) => resourceId switch
    {
        0x53 or 0xDF => new Dialog(0x5F),
        0x5E => new Dialog(0x61),
        0x77 or 0x2E6 => new Dialog(0x62),
        0x13F => new Dialog(0x66),
        0x15C or 0x2D9 or 0x4DC or 0x534 => new Dialog(0x64),
        0x1D4 or 0x3F1 => new Dialog(0x6B),
        0x1F3 => new WithDialog(0x6C, 0x1F5),
        0x1F4 or 0x3FF or 0x4BB or 0x515 => new Dialog(0x6D),
        0x21C => new Dialog(0x6E),
        0x243 => new Dialog(0x70),
        0x280 => new Dialog(0x76),
        0x2AC => new Dialog(0x7A),
        0x2DA or 0x536 => new Dialog(0x63),
        0x3AB or 0x5AB => new Dialog(0x7B),
        0x3DE => new Dialog(0x80),
        0x3EC => new Dialog(0x81),
        0x3F7 or 0x433 or 0x5FE => new Dialog(0x85),
        0x3F8 or 0x434 => new Dialog(0x86),
        0x403 => new Dialog(0x77),
        0x413 => new Dialog(0x88),
        0x42C or 0x5EA => new Dialog(0x78),
        0x430 => new Dialog(0x89),
        0x437 or 0x46E or 0x46F => new Dialog(0x8D),
        0x43A => new Dialog(0x87),
        0x446 => new Dialog(0x8E),
        0x485 => new Dialog(0x8F),
        0x486 => new Dialog(0x90),
        0x4C4 => new Dialog(0x96),
        0x4DE => new Dialog(0x44),
        0x4E0 => new WithCardNameThenDialog(0x97, 0x15, 0x207),
        0x4E7 => new WithDialog(0x98, 0x1FB),
        0x524 => new Dialog(0x7D),
        0x527 => new Dialog(0x7E),
        0x539 => new Dialog(0x9D),
        0x589 => new Dialog(0x9E),
        0x594 => new WithCardName(0x99, 0x57D),
        0x5ED or 0x5EF => new Dialog(0x57),
        0x5F9 => new Dialog(0xA3),
        0x603 => new Dialog(0xA6),
        0x609 => new Dialog(0xA7),
        0x60A => new Dialog(0xA8),
        _ => new Dialog(DefaultDialog)
    };

    /// <summary>The final string 005BF800 receives, with the dlg table and a card-name lookup.</summary>
    public static string Resolve(int resourceId, NativeDialogTable table, Func<int, string> cardName) =>
        For(resourceId) switch
        {
            Dialog d => table[d.Id],
            WithDialog d => NativeDialogTable.Format(table[d.Id], table[d.Argument]),
            WithCardName d => NativeDialogTable.Format(table[d.Id], cardName(d.CardResource)),
            WithCardNameThenDialog d => NativeDialogTable.Format(
                NativeDialogTable.Format(table[d.Id], cardName(d.CardResource)), table[d.Argument]),
            _ => throw new InvalidOperationException()
        };
}
