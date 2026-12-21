using System;
using TiltedKnight.MapPreview;

static class StoneFloorViewTrackingParity
{
    static int checks;
    static void Check(bool actual, bool expected, string name)
    {
        checks++;
        if (actual != expected)
            throw new Exception(name + ": expected " + expected + ", got " + actual);
        Console.WriteLine("PASS: " + name);
    }

    static int Main()
    {
        Check(StoneFloorViewTracking.HasMoved(320, 320, int.MinValue, int.MinValue),
            true, "first frame refreshes when both coordinates are uninitialised");
        Check(StoneFloorViewTracking.HasMoved(320, 320, int.MinValue, 319),
            true, "first frame refreshes when X alone is uninitialised");
        Check(StoneFloorViewTracking.HasMoved(320, 320, 319, int.MinValue),
            true, "first frame refreshes when Z alone is uninitialised");
        Check(StoneFloorViewTracking.HasMoved(320, 320, 320, 320),
            false, "unchanged camera focus does not refresh");
        Check(StoneFloorViewTracking.HasMoved(327, 313, 320, 320),
            false, "movement below the eight-tile threshold does not refresh");
        Check(StoneFloorViewTracking.HasMoved(328, 320, 320, 320),
            true, "movement at the eight-tile threshold refreshes");
        Check(StoneFloorViewTracking.HasMoved(320, 312, 320, 320),
            true, "Z movement at the eight-tile threshold refreshes");
        Check(StoneFloorViewTracking.HasMoved(int.MaxValue, 0, int.MinValue + 1, 0),
            true, "extreme opposite-sign X coordinates do not overflow");
        Check(StoneFloorViewTracking.HasMoved(0, int.MaxValue, 0, int.MinValue + 1),
            true, "extreme opposite-sign Z coordinates do not overflow");
        int x0,z0,x1,z1;
        bool bounds=StoneFloorViewTracking.TryGetCellBounds(-10.2,-4.8,20.0,12.1,
            -320,-320,640,640,8,out x0,out z0,out x1,out z1);
        Check(bounds,true,"viewport extent produces a valid padded cell window");
        Check(x0==-19&&z0==-13&&x1==27&&z1==20,
            true,"viewport bounds floor/ceil to cells and include the safety margin");

        bounds=StoneFloorViewTracking.TryGetCellBounds(-330,-330,-310,-310,
            -320,-320,640,640,8,out x0,out z0,out x1,out z1);
        Check(bounds,true,"a viewport extent crossing the world edge is clamped");
        Check(x0==-320&&z0==-320&&x1==-303&&z1==-303,
            true,"clamped viewport bounds never extend beyond the world");

        Check(StoneFloorViewTracking.TryGetCellBounds(-400,-400,-350,-350,
            -320,-320,640,640,8,out x0,out z0,out x1,out z1),
            false,"a viewport entirely outside the world does not create a mesh window");
        Check(StoneFloorViewTracking.TryGetCellBounds(10,10,-10,20,
            -320,-320,640,640,8,out x0,out z0,out x1,out z1),
            false,"reversed viewport bounds are rejected");
        Check(StoneFloorViewTracking.TryGetCellBounds(double.NaN,0,10,10,
            -320,-320,640,640,8,out x0,out z0,out x1,out z1),
            false,"non-finite viewport coordinates are rejected");

        Console.WriteLine(checks + " stone-floor view tracking and bounds checks passed.");
        return 0;
    }
}
