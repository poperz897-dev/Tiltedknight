// Test-only adapter: gameplay parity traces do not exercise the forest-dip renderer.
// The production GameWorld calls this hook when flattening a wall footprint.
namespace TiltedKnight.World
{
    internal static class ForestGround
    {
        public static void FlattenDip(double x,double z,double width,double depth)
        {
            // Deliberately empty in the isolated gameplay-logic parity harness.
        }
    }
}
