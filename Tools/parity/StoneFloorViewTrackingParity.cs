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
        Console.WriteLine(checks + " stone-floor view tracking checks passed.");
        return 0;
    }
}
