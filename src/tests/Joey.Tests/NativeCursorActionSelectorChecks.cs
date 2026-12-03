using Joey.LookAndFeel;

internal static class NativeCursorActionSelectorChecks
{
    public static void Run(Action<bool,string> check, Action<Action,string> reject)
    {
        // Deliberately non-native order: the real table is not yet extracted.
        int[] fixture = [6, 5, 2, 0, 12, 3, 4, 1, 7, 8, 9, 10, 11];
        var selector = new NativeCursorActionSelector(fixture);
        check(selector.First(0) is null && selector.Next(0,6) is null,
            "V10: no action for empty mask");
        ushort pair = (1 << 5) | (1 << 6);
        check(selector.First(pair)==6 && selector.Next(pair,6)==5 &&
            selector.Next(pair,5)==6,"V10: caller-provided priority and wrap");
        check(selector.First(1<<5)==5 && selector.Next(1<<5,5)==5,
            "V10: single legal action cannot toggle to another");
        check(selector.Next(1<<5,6)==5,"V10: defensive stale-selection reset");
        check(selector.First(0x8000) is null,"V10: unknown mask bits do not expose actions");
        for(int action=0;action<12;action++)
            check(NativeCursorActionSelector.ObjectRequest(action)==action+1,
                "V10: raw object request is not a texture index");
        check(NativeCursorActionSelector.ObjectRequest(null)==0 &&
            NativeCursorActionSelector.ObjectRequest(12)==0,
            "V10: reset and special action both write zero");
        reject(()=>new NativeCursorActionSelector(new int[13]),"V10: duplicate table codes rejected");
        reject(()=>new NativeCursorActionSelector(fixture[..12]),"V10: incomplete table rejected");

        // Exercise the legal presentation adapter independently of the raw
        // native action numbers, which still require the original dispatcher.
        foreach (bool own in new[]{false,true})
        foreach (bool allowed in new[]{false,true})
        foreach (bool hidden in new[]{false,true})
        foreach (bool defense in new[]{false,true})
        foreach (bool target in new[]{false,true})
        {
            NativeCursorAction? expected = !own || !allowed || target ? null :
                hidden ? NativeCursorAction.Flip :
                defense ? NativeCursorAction.SetAttack : NativeCursorAction.SetDefense;
            var selected = NativeDuelCursor.FieldMonsterPositionAction(own,allowed,hidden,defense,target);
            check(selected==expected &&
                  NativeDuelCursor.ActionForSprite(NativeDuelCursor.CursorSprite(selected))==expected,
                "V10: legal position cloud and diagnostic agree; one pointer only");
        }
        check(NativeDuelCursor.CursorSprite(null,false)==NativeDuelCursor.DefaultPointer &&
              NativeDuelCursor.CursorSprite(null,true)==NativeDuelCursor.AlternatePointer &&
              NativeDuelCursor.ActionForSprite(NativeDuelCursor.AlternatePointer) is null,
            "V10: OFF/ON base pointer; pressed pointer is not an action");
        foreach(var action in Enum.GetValues<NativeCursorAction>())
            check(NativeDuelCursor.CursorSprite(action,true)==NativeDuelCursor.CursorSprite(action,false),
                "V10: explicit action request takes precedence over base input variant");
        check(NativeDuelCursor.HandAction(true, true, false, false, false, false, specialSummon: true) == NativeCursorAction.SpecialSummonAttack &&
              NativeDuelCursor.HandAction(true, true, false, false, false, false) == NativeCursorAction.Summon &&
              NativeDuelCursor.ActionSprite(NativeCursorAction.SpecialSummonAttack) == @"cursor\cursor_ssummon_a.yga" &&
              NativeDuelCursor.ActionSprite(NativeCursorAction.SpecialSummonDefense) == @"cursor\cursor_ssummon_d.yga",
            "V10: a Special Summoned hand monster uses the cursor_ssummon cloud, not the Summon one");
        // Original English manifest order and raw fields (DAT metadata).
        string[] names = ["cursor_pow.yga","cursor00.yga","cursor01.yga",
            "cursor_e_summon.yga","cursor_e_flip.yga","cursor_e_atk.yga","cursor_e_act.yga",
            "cursor_e_set.yga","cursor_e_setdef.yga","cursor_e_setatk.yga","cursor_e_draw.yga",
            "cursor_e_surrender.yga","cursor_e_fusion.yga","cursor_ssummon_a.yga",
            "cursor_ssummon_d.yga","cursor_e_over.yga"];
        string[] paths = names.Select(n=>@"cursor\"+n).ToArray();
        string manifest = string.Join("\n",names.Select((n,i)=>n.Replace("cursor_e_","cursor_?_")+
            (i==0 ? "" : i==11 ? "\t043015" : i is 13 or 14 ? "\t007030" : "\t007014")+
            " // fixture"));
        var bank=NativeCursorManifest.ParseEnglish(manifest,paths);
        check(NativeCursorManifest.Hotspot(paths[1]) == new CardPoint(7, 14) &&
              NativeCursorManifest.Hotspot(paths[11]) == new CardPoint(43, 15) &&
              NativeCursorManifest.Hotspot(paths[13]) == new CardPoint(7, 30),
            "cursor placement decodes the hotspot packed in the manifest metadata");
        var clicks = new ClickFeedback();
        clicks.Advance(0, new(10, 20), pressed: true);
        clicks.Advance(0.05f, new(30, 40), pressed: false);
        clicks.Advance(0.05f, new(50, 60), pressed: true);
        check(clicks.Pulses.Count == 2 && clicks.Pulses[0].Origin == new CardPoint(10, 20) &&
              clicks.Pulses[1] == new ClickPulse(new(50, 60), 0),
            "click feedback retains independent origins through pointer motion");
        clicks.Advance(0.15f, new(90, 100), pressed: false);
        check(clicks.Pulses.Count == 1 && clicks.Pulses[0].Origin == new CardPoint(50, 60) &&
              clicks.Pulses[0].Sample().Opacity < 220, "click feedback expires each pulse independently");
        check(bank.Length==16 && bank[0].RawParameter is null &&
              bank[5].Path==NativeDuelCursor.ActionSprite(NativeCursorAction.Attack) &&
              bank[8].Path==NativeDuelCursor.ActionSprite(NativeCursorAction.SetDefense) &&
              bank[9].Path==NativeDuelCursor.ActionSprite(NativeCursorAction.SetAttack) &&
              bank[11].RawParameter=="043015" && bank[13].RawParameter=="007030",
            "V09/V10: manifest order, raw parameters, and real resources");
        for(int i=0;i<16;i++)
        {
            int index=i, size=i==0?63:i is 13 or 14?80:64;
            NativeCursorManifest.ValidateDimensions(index,size,size);
            reject(()=>NativeCursorManifest.ValidateDimensions(index,size+1,size),
                "V09/V10: incorrect original cursor dimensions rejected");
        }
        reject(()=>NativeCursorManifest.ParseEnglish(manifest.Replace("007014","7014"),paths),
            "V09/V10: preserve raw leading zeros rather than interpreting the field");
        reject(()=>NativeCursorManifest.ParseEnglish(manifest,paths.Skip(1)),
            "V09/V10: missing cursor resource rejected");
        reject(()=>NativeCursorManifest.ParseEnglish(manifest.Replace("cursor_?_atk","cursor_?_act"),paths),
            "V09/V10: wrong cursor bank order rejected");
    }
}
