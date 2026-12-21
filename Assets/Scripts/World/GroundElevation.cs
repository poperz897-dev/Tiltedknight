namespace TiltedKnight.World
{
    /// <summary>
    /// Shared ground-height lookup for browser draw functions wrapped by withEL():
    /// objects follow the clearing dip and the browser-smoothed painted-snow height
    /// while painted ground is enabled. Stone-floor mode remains at y=0.
    /// </summary>
    public static class GroundElevation
    {
        public static float YAt(double x, double z, bool paintedGround)
        {
            if (!paintedGround) return 0f;
            return -(float)ForestGround.DipAt(x, z) - (float)BiomeWorld.SnowElevation(x, z);
        }
    }
}
