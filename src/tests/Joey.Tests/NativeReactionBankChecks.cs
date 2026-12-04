using Joey.LookAndFeel;

// 00416BC0 group codes, the 00402BE0/004030F0 selectors and the Joey voice table (V31.11). Synthetic manifests in
// the DAT layout; the real ones are parsed by the App at start-up.
internal static class NativeReactionBankChecks
{
    internal static void Run(Action<bool,string> check)
    {
        string Name(string n) => NativeJoeyCinematicRouting.Prefix+"reaction\\"+n+".bmp";
        const string slide="reaction/base.bmp 120100\nnull.bmp 0\nnull.bmp 560000\nnull.bmp 328\nnull.bmp 560328\n"+
            "null.bmp 11\nreaction/te.bmp 200327\nreaction/te.bmp 277200\nnull.bmp 10\n"+
            "reaction/eyes1.bmp 282133\nreaction/eyes2.bmp 282133\nreaction/kuti1.bmp 318203\nreaction/kuti2.bmp 318203\n";
        var names=new[]{"base","te","eyes1","eyes2","kuti1","kuti2","te1","te2","te3"}.Select(Name).ToArray();
        var bank=NativeReactionBank.Parse(5,slide,names);
        check(bank.Origin==new CardPoint(120,100) && bank.Corners[3]==new CardPoint(680,428),
            "V31.11 reaction origin and clip quad");
        // voice 33 updates: s = min(16, 16); code 11 lerps until t = 16, code 10 waits for t >= 16.
        var start=bank.Sample(8,0,33);
        check(start.Count==1 && start[0].Position==new CardPoint(324,419),
            "V31.11 code 11 starts at the first row (t = 1)");
        var late=bank.Sample(160,0,33);
        check(late.Count==3 && late[0].Position==new CardPoint(397,300) &&
            late[1].Resource==Name("kuti2") && late[2].Resource==Name("eyes2"),
            "V31.11 code 11 ends on the second row; code 10 draws +2 then the 3/8 frame");
        check(bank.Sample(120,0,33).Count==1,"V31.11 code 10 waits for t >= min(voice/2, 16)");
        check(NativeReactionBank.VoiceUpdates(null)==32 && NativeReactionBank.VoiceUpdates(3697)==112,
            "V31.11 00416B80 voice updates (ms/33, 32 without length)");

        const string hands="reaction/base.bmp 050050\nnull.bmp 0\nnull.bmp 665099\nnull.bmp 453\nnull.bmp 665370\n"+
            "null.bmp 1\nreaction/eyes1.bmp 168133\nreaction/kuti1.bmp 132223\nnull.bmp 12\n"+
            "reaction/te1.bmp 477180\nreaction/te2.bmp 477180\nreaction/te3.bmp 477180\n";
        var four=NativeReactionBank.Parse(4,hands,names);
        int[] frames=[.. Enumerable.Range(0,9).Select(t=>four.Sample(t*8,0,33).Count(l=>l.Resource.Contains("te")) == 0 ? 0 :
            four.Sample(t*8,0,33).Single(l=>l.Resource.Contains("\\te")).Resource==Name("te2")?1:2)];
        check(frames.SequenceEqual([0,0,0,1,1,1,2,2,2]),"V31.11 code 12 cycles every 3 updates, frame 0 draws nothing");
        check(four.Sample(8,0,33).Count(l=>l.Resource==Name("eyes1"))==0 &&
            four.Sample(8,2,33).Any(l=>l.Resource==Name("eyes1")),"V31.11 code 1 follows the scene bits");

        bool refused=false;
        try { NativeReactionBank.Parse(10,hands.Replace("null.bmp 12\n","null.bmp 13\n"),names); }
        catch(NotSupportedException) { refused=true; }
        check(refused,"V31.11 unported group code refused, not guessed");

        uint[] draws=[0,1,2,3,4,5];
        int i=0;
        var picks=draws.Select(_=>NativeReactionSelector.JoeySide(342,21,0,sixWay:true,()=>draws[i++])).ToArray();
        check(picks.Select(p=>p!.Value.Reaction).SequenceEqual([2,0,2,1,5,10]) &&
            picks[2]!.Value.Sound==0x10000038,"V31.11 00402BE0 Trap table");
        check(NativeReactionSelector.JoeySide(342,22,2,false,()=>0)==new NativeReactionSelector.Request(7,0x10000051) &&
            NativeReactionSelector.JoeySide(0x420,22,0,false,()=>0) is null &&
            NativeReactionSelector.OtherSide(21,()=>1)==new NativeReactionSelector.Request(4,0x10000053) &&
            NativeReactionSelector.OtherSide(22,()=>0)==new NativeReactionSelector.Request(4,0x10000057),
            "V31.11 Spell subtype, special IDs and 004030F0");
        check(NativeJoeyVoice.Path(0x10000038)==DuelSoundAssets.InternalPrefix+"joey_20.wav" &&
            NativeJoeyVoice.Path(0x1000006d)==DuelSoundAssets.InternalPrefix+"joey_74.wav" &&
            NativeJoeyVoice.Path(0x10000024) is null,"V31.11 Joey voice table");
    }
}
