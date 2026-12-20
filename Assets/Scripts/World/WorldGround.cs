using System;

namespace TiltedKnight.World
{
    /// <summary>Port of groundCol() in biomes.js: the forest ground blended with the other biomes' ground colours. RGB 0..255, unclamped.</summary>
    public static class WorldGround
    {
        public static double[] Color(double wx, double wz)
        {
            var bw = new double[BiomeWorld.NB];
            BiomeWorld.BiomeMix(wx, wz, bw);
            var W = new double[BiomeWorld.NB];
            for (int i = 0; i < W.Length; i++) W[i] = (float)bw[i];          // _BW is a Float32Array in the JS
            if (W[0] > .9995) return ForestGround.Color(wx, wz);
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < W.Length; i++)
            {
                double w = W[i];
                if (w < .002) continue;
                double[] c = i == 0 ? ForestGround.Color(wx, wz) : i == 1 ? BiomeWorld.IceCol(wx, wz) : i == 2 ? BiomeWorld.DesertCol(wx, wz) : i == 3 ? BiomeWorld.MushCol(wx, wz) : BiomeWorld.CaveCol(wx, wz);
                r += c[0] * w; g += c[1] * w; b += c[2] * w;
            }
            return new[] { r, g, b };
        }
    }
}
