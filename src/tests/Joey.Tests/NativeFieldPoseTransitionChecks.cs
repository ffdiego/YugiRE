using Joey.LookAndFeel;

// 00418B60: 8 updates of 0x20, rotation by progress (half turn) or progress/2 (quarter turn),
// face value folded around 0x80.
internal static class NativeFieldPoseTransitionChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var defense=new NativeFieldPoseTransition(nearSide:true,fromDefense:false,fromFaceDown:false,toDefense:true,toFaceDown:false);
        check(defense.Angle==0 && defense.Active,"pose: starts at the old angle");
        int updates=0;
        while(defense.Active){defense.Advance();updates++;}
        check(updates==8,"pose: transition lasts 8 updates");
        check(defense.Angle==0x80,"pose: near Attack to Defense ends a quarter turn later");
        var mid=new NativeFieldPoseTransition(true,false,false,true,false);
        for(int i=0;i<4;i++)mid.Advance();
        check(mid.Angle==0x40 && mid.Degrees==45,"pose: quarter turn advances by half the progress");
        var back=new NativeFieldPoseTransition(true,true,false,false,false);
        back.Advance();
        check(back.Angle==0x70,"pose: Defense to Attack turns back the shorter way");
        var far=new NativeFieldPoseTransition(false,true,false,false,false);
        while(far.Active)far.Advance();
        check(far.Angle==0x100,"pose: opponent Attack rests upside down");
        var flip=new NativeFieldPoseTransition(true,true,true,true,false);
        check(flip.ShowsBack && flip.WidthScale==1,"pose: a face-down card starts as its back at full width");
        for(int i=0;i<4;i++)flip.Advance();
        check(flip.Face==0x80 && MathF.Abs(flip.WidthScale)<1e-4,"pose: the card is edge-on halfway");
        flip.Advance();
        check(!flip.ShowsBack && flip.WidthScale>0,"pose: past halfway the face is shown");
        var hide=new NativeFieldPoseTransition(true,true,false,true,true);
        hide.Advance();
        check(hide.Face==0x20 && !hide.ShowsBack,"pose: turning face-down starts from the face");
        while(hide.Active)hide.Advance();
        check(hide.ShowsBack && hide.Angle==0x80,"pose: ends face-down in place");
    }
}
