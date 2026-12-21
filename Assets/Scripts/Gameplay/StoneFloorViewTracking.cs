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

        /// <summary>
        /// Convert the ground-plane extent sampled from the camera viewport into an
        /// inclusive cell window. The padding preserves coverage between camera-window
        /// refreshes; the returned rectangle is always clamped to the finite world.
        /// </summary>
        public static bool TryGetCellBounds(double minX, double minZ, double maxX, double maxZ,
            int originX, int originZ, int mapWidth, int mapHeight, int padding,
            out int x0, out int z0, out int x1, out int z1)
        {
            x0 = z0 = x1 = z1 = 0;
            if (mapWidth <= 0 || mapHeight <= 0 || padding < 0
                || double.IsNaN(minX) || double.IsInfinity(minX)
                || double.IsNaN(minZ) || double.IsInfinity(minZ)
                || double.IsNaN(maxX) || double.IsInfinity(maxX)
                || double.IsNaN(maxZ) || double.IsInfinity(maxZ)
                || minX > maxX || minZ > maxZ)
                return false;

            double worldMaxX = (double)originX + mapWidth;
            double worldMaxZ = (double)originZ + mapHeight;
            if (maxX < originX || minX >= worldMaxX
                || maxZ < originZ || minZ >= worldMaxZ)
                return false;

            double left = Math.Floor(minX) - padding;
            double right = Math.Ceiling(maxX) + padding - 1;
            double bottom = Math.Floor(minZ) - padding;
            double top = Math.Ceiling(maxZ) + padding - 1;
            double lastX = worldMaxX - 1, lastZ = worldMaxZ - 1;

            x0 = (int)Math.Max(originX, Math.Min(lastX, left));
            x1 = (int)Math.Max(originX, Math.Min(lastX, right));
            z0 = (int)Math.Max(originZ, Math.Min(lastZ, bottom));
            z1 = (int)Math.Max(originZ, Math.Min(lastZ, top));
            return x0 <= x1 && z0 <= z1;
        }
    }
}
