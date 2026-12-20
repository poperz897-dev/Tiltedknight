using TiltedKnight.Core;
using static TiltedKnight.Core.Noise;

namespace TiltedKnight.World
{
    /// <summary>Ground colour of the frozen biome (port of iceCol in biomes.js): blue ice, snow on top, slab shading baked in.</summary>
    public static class IceGround
    {
        public static Rgb Colour(SnowField f, double wx, double wz)
        {
            int s = f.Seed + 500;
            double n1 = VNoise(wx * .04, wz * .04, s + 7), n2 = VNoise(wx * .11 + 5, wz * .11 - 3, s + 8),
                   n3 = VNoise(wx * .35, wz * .35, s + 2), n4 = VNoise(wx * 1.4, wz * 1.4, s + 3), cov = f.Cover(wx, wz);
            Rgb ice = Rgb.Mix(new Rgb(150, 204, 226), new Rgb(192, 230, 244), SStep(.25, .8, n2));
            ice = Rgb.Mix(ice, new Rgb(118, 176, 208), SStep(.55, .9, n1) * .45);
            ice = Rgb.Mix(ice, new Rgb(196, 230, 250), SStep(.7, .95, n3) * .35);
            double r1 = System.Math.Abs(VNoise(wx * .5 + 11, wz * .5 - 6, s + 5) - .5);
            ice = Rgb.Mix(ice, new Rgb(120, 164, 204), (1 - SStep(0, .012, r1)) * .18);
            Rgb snow = Rgb.Mix(new Rgb(226, 238, 250), new Rgb(250, 253, 255), SStep(.3, .8, n3));
            snow = Rgb.Mix(snow, new Rgb(176, 204, 232), SStep(.55, .9, VNoise(wx * .18 - 4, wz * .18 + 9, s + 4)) * .5);
            Rgb c = Rgb.Mix(ice, snow, cov * .96);

            var S = f.SlabAt(wx, wz);
            switch (S.Kind)
            {
                case SnowField.SlabKind.Top:
                {
                    Rgb lit = Rgb.Mix(new Rgb(236, 244, 252), new Rgb(252, 254, 255), S.D);
                    Rgb q = Rgb.Mix(c, lit, S.A * .9);
                    q = Rgb.Mix(q, new Rgb(170, 196, 226), S.C * .22 * S.A);          // a touch of blue on the far side
                    q = Rgb.Mix(q, new Rgb(255, 255, 255), S.B * .8 * S.A);           // white lip on the light side
                    c = q; break;
                }
                case SnowField.SlabKind.Side:
                {
                    Rgb q = Rgb.Mix(c, new Rgb(142, 180, 216), S.A * .92);            // front face of the slab
                    q = Rgb.Mix(q, new Rgb(92, 132, 182), S.B * .55 * S.A);           // darker at its foot
                    c = q; break;
                }
                case SnowField.SlabKind.Shadow:
                    c = Rgb.Mix(c, new Rgb(104, 148, 196), S.A * .3); break;
            }
            double k = (n4 - .5) * 12;
            return new Rgb(c.R + k, c.G + k, c.B + k * .6);
        }
    }
}
