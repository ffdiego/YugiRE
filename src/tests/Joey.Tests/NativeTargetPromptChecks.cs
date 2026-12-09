using System.Text;
using Joey.LookAndFeel;

/// <summary>
/// V48: the per-card field-target texts of 00592BB0, reached from the shared target step 00593440
/// (joey_pc.exe db8fe7b7…). Static reading; the table is checked with a synthetic dlg file.
/// </summary>
internal static class NativeTargetPromptChecks
{
    public static void Run(Action<bool, string> check)
    {
        var texts = new Dictionary<int, string>
        {
            [0x66] = "Designate the opponent's monster that you wish to position for attack.",
            [0x6C] = "Designate the @2%s@0 monster that you wish to destroy.",
            [0x6F] = "Designate 1 monster.",
            [0x97] = "Designate one face-up @2%s@0 or @2%s@0 monster on your Field",
            [0x99] = "Select the @2%s@0 that you wish to designate as an attack target.",
            [0x1F5] = "Dragon",
            [0x207] = "Thunder",
        };
        var table = Table(texts);
        string Name(int id) => id switch { 0x15 => "Summoned Skull", 0x57D => "Revival Jam", _ => "?" };

        check(NativeDialogTable.Format("a %s b %s", "x") == "a x b %s", "V48 target: 005BDF40 fills only the first %s");
        check(NativeTargetPrompt.Resolve(319, table, Name) == texts[0x66], "V48 target: Stop Defense (319) → dlg 0x66");
        check(NativeTargetPrompt.Resolve(499, table, Name) == "Designate the @2Dragon@0 monster that you wish to destroy.",
            "V48 target: Dragon Seeker (499) → 0x6C with dlg 0x1F5");
        check(NativeTargetPrompt.Resolve(1248, table, Name) ==
              "Designate one face-up @2Summoned Skull@0 or @2Thunder@0 monster on your Field",
            "V48 target: Makiu (0x4E0) → 0x97 with card 0x15's name, then dlg 0x207");
        check(NativeTargetPrompt.Resolve(1428, table, Name) ==
              "Select the @2Revival Jam@0 that you wish to designate as an attack target.",
            "V48 target: Jam Defender (0x594) → 0x99 with card 0x57D's name");
        check(NativeTargetPrompt.Resolve(969, table, Name) == texts[0x6F],
            "V48 target: Chain Destruction reaches 00593440 but falls to the default 0x6F");
        check(NativeTargetPrompt.Uses(319) && NativeTargetPrompt.Uses(1079) && !NativeTargetPrompt.Uses(21),
            "V48 target: only the 63 resources of 00593440 show it (Summoned Skull does not)");
    }

    static NativeDialogTable Table(Dictionary<int, string> texts)
    {
        int count = texts.Keys.Max() + 1;
        var text = new List<byte> { 0 };
        var index = new byte[count * 4];
        foreach (var (id, value) in texts)
        {
            BitConverter.GetBytes(text.Count).CopyTo(index, id * 4);
            text.AddRange(Encoding.Latin1.GetBytes(value));
            text.Add(0);
        }
        return new NativeDialogTable(index, [.. text]);
    }
}
