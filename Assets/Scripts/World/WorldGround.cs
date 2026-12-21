using System;

namespace TiltedKnight.World
{
    /// <summary>Allocation-free ground colour triple in browser RGB 0..255 space.</summary>
    public struct GroundRgb
    {
        public double r, g, b;
        public GroundRgb(double red, double green, double blue) { r=red; g=green; b=blue; }
        public double this[int index]
        {
            get { return index==0?r:index==1?g:b; }
        }
        public double[] ToArray() { return new[]{r,g,b}; }
    }

    /// <summary>Port of groundCol() in biomes.js: the forest ground blended with the other biomes' ground colours.</summary>
    public static class WorldGround
    {
        [ThreadStatic] static double[] biomeWeights;
        [ThreadStatic] static double[] normalisedWeights;

        /// <summary>Samples the current ground colour without allocating temporary weight/result arrays.</summary>
        public static GroundRgb SampleColor(double wx, double wz)
        {
            if (biomeWeights == null || biomeWeights.Length != BiomeWorld.NB) biomeWeights = new double[BiomeWorld.NB];
            if (normalisedWeights == null || normalisedWeights.Length != BiomeWorld.NB) normalisedWeights = new double[BiomeWorld.NB];
            BiomeWorld.BiomeMix(wx, wz, biomeWeights);
            for (int i=0;i<BiomeWorld.NB;i++) normalisedWeights[i]=(float)biomeWeights[i];
            if (normalisedWeights[0] > .9995)
            {
                double[] forest=ForestGround.Color(wx,wz);
                return new GroundRgb(forest[0],forest[1],forest[2]);
            }
            double r=0,g=0,b=0;
            for(int i=0;i<BiomeWorld.NB;i++)
            {
                double w=normalisedWeights[i];
                if(w<.002)continue;
                double[] c=i==0?ForestGround.Color(wx,wz)
                    :i==1?BiomeWorld.IceCol(wx,wz)
                    :i==2?BiomeWorld.DesertCol(wx,wz)
                    :i==3?BiomeWorld.MushCol(wx,wz)
                    :BiomeWorld.CaveCol(wx,wz);
                r+=c[0]*w;g+=c[1]*w;b+=c[2]*w;
            }
            return new GroundRgb(r,g,b);
        }

        // Compatibility wrapper for existing callers.
        public static double[] Color(double wx,double wz) { return SampleColor(wx,wz).ToArray(); }
    }
}
