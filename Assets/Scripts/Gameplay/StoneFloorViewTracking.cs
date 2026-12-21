using System;

namespace TiltedKnight.MapPreview
{
    /// <summary>
    /// Overflow-safe camera-window movement test used by StoneFloorRenderer.
    /// int.MinValue is the uninitialised coordinate sentinel.
    /// </summary>
    internal static class StoneFloorViewTracking
    {
        public static bool HasMoved(int cx, int cz, int lastX, int lastZ, int threshold = 8)
        {
            if (threshold < 0) throw new ArgumentOutOfRangeException(nameof(threshold));
            if (lastX == int.MinValue || lastZ == int.MinValue) return true;

            // Promote before subtracting: int arithmetic can overflow for distant
            // values, and Math.Abs(int.MinValue) itself throws OverflowException.
            return Math.Abs((long)cx - lastX) >= threshold
                || Math.Abs((long)cz - lastZ) >= threshold;
        }
    }
}
