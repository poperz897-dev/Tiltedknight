using System;
using System.Collections.Generic;
using TiltedKnight.Core;

namespace TiltedKnight.World
{
    /// <summary>
    /// Exact port of the pure-maths half of WebPreview/assets/world/biomes.js (v14b): biome blend, painted-snow geometry
    /// and the ice / desert / mushroom / cave ground colours. Plain doubles and System.Math only, so it matches the JS
    /// to floating-point precision (checked by Tools/parity). Everything is a function of world position + Seed.
    /// </summary>
    public static class BiomeWorld
    {
        public static int Seed = 11;                     // PG.seed
        public const int X0 = -320, Z0 = -320, MapW = 640, MapH = 640;
        public const int NB = 5, Forest = 0, Ice = 1, Desert = 2, Mush = 3, Cave = 4;
        public static readonly string[] Names = { "Green Forest", "Frozen Tundra", "Sun-baked Desert", "Glowcap Hollow", "Underground (coming soon)" };

        static readonly double[][] BioCen = { new[] { 2.0, -6.0 }, new[] { 0.0, -250.0 }, new[] { 250.0, 0.0 }, new[] { -250.0, 0.0 }, new[] { 0.0, 250.0 } };
        static readonly double[] BioScale = { .8, 1, 1, 1, 1 };
        const double BioBlend = 36;

        static double SStep(double a, double b, double x) { return Noise.SStep(a, b, x); }
        static double V(double x, double y, int s) { return Noise.VNoise(x, y, s); }
        static double[] Mix(double[] a, double[] b, double t) { return new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t }; }
        static double[] C(double r, double g, double b) { return new[] { r, g, b }; }

        // ---------------- biome blend ----------------
        /// <summary>Fills bw[0..4] with the weight of each biome at (wx,wz) (sums to 1) and returns the strongest.</summary>
        public static int BiomeMix(double wx, double wz, double[] bw)
        {
            int s = Seed + 900;
            double qx = wx + (V(wx * .008 + 3.1, wz * .008 - 8.2, s) - .5) * 210 + (V(wx * .03 - 2, wz * .03 + 6, s + 1) - .5) * 46 + (V(wx * .1 - 2, wz * .1 + 6, s + 1) - .5) * 8;
            double qz = wz + (V(wx * .008 - 9.4, wz * .008 + 1.7, s + 2) - .5) * 210 + (V(wx * .03 + 4, wz * .03 - 1, s + 3) - .5) * 46 + (V(wx * .1 + 4, wz * .1 - 1, s + 3) - .5) * 8;
            double dm = 1e9; int best = 0;
            // Reuse the caller's output buffer for the temporary distance field.
            // This removes one heap allocation from every ground-colour sample.
            for (int i = 0; i < NB; i++)
            {
                double dx = qx - BioCen[i][0], dz = qz - BioCen[i][1];
                double dd = Math.Sqrt(dx * dx + dz * dz) * BioScale[i] + (V(wx * .01 + i * 7.3, wz * .01 - i * 3.1, s + 10 + i) - .5) * 150;
                bw[i] = dd;
                if (dd < dm) { dm = dd; best = i; }
            }
            double sum = 0;
            for (int i = 0; i < NB; i++) { double w = 1 - SStep(0, BioBlend, bw[i] - dm); bw[i] = w; sum += w; }
            for (int i = 0; i < NB; i++) bw[i] /= sum;
            return best;
        }

        public static void SetSeed(int seed)
        {
            if (Seed == seed) return;
            Seed = seed;
            biomeJumpPoints = null;
            SnowReset();
        }

        [ThreadStatic] static double[] scratch;
        public static double BiomeW(double wx, double wz, int i)
        {
            if (scratch == null) scratch = new double[NB];
            BiomeMix(wx, wz, scratch);
            return scratch[i];
        }
        public static double ForestW(double wx, double wz) { return BiomeW(wx, wz, Forest); }
        public static int BiomeAt(double wx, double wz) { if (scratch == null) scratch = new double[NB]; return BiomeMix(wx, wz, scratch); }
        // Browser-equivalent biome interior points for the 1–5 navigation shortcuts.
        static double[][] biomeJumpPoints;
        public static void BiomeJumpPoint(int index, out double x, out double z)
        {
            index = Math.Max(0, Math.Min(NB - 1, index));
            if (index == Forest) { x = 2; z = -6; return; }
            if (biomeJumpPoints == null)
            {
                biomeJumpPoints = new double[NB][];
                var sums = new double[NB, 3];
                var weights = new double[NB];
                for (int wz = Z0 + 8; wz < Z0 + MapH; wz += 8)
                for (int wx = X0 + 8; wx < X0 + MapW; wx += 8)
                {
                    int best = BiomeMix(wx, wz, weights);
                    if ((float)weights[best] > .97f)
                    {
                        sums[best, 0] += wx;
                        sums[best, 1] += wz;
                        sums[best, 2] += 1;
                    }
                }
                for (int b = 0; b < NB; b++)
                {
                    double cx = sums[b, 2] > 0 ? sums[b, 0] / sums[b, 2] : BioCen[b][0];
                    double cz = sums[b, 2] > 0 ? sums[b, 1] / sums[b, 2] : BioCen[b][1];
                    double bx = cx, bz = cz, bestScore = -1;
                    for (int dz = -40; dz <= 40; dz += 4)
                    for (int dx = -40; dx <= 40; dx += 4)
                    {
                        double px = cx + dx, pz = cz + dz;
                        if (px < X0 + 4 || pz < Z0 + 4 || px >= X0 + MapW - 4 || pz >= Z0 + MapH - 4) continue;
                        BiomeMix(px, pz, weights);
                        double score = (float)weights[b] - Math.Sqrt(dx * dx + dz * dz) * .002;
                        if (score > bestScore) { bestScore = score; bx = px; bz = pz; }
                    }
                    biomeJumpPoints[b] = new[] { bx, bz };
                }
            }
            x = biomeJumpPoints[index][0];
            z = biomeJumpPoints[index][1];
        }


        // ---------------- painted snow ----------------
        public static double SnowUp = .26;               // SNOW_UP (the Display-panel slider; default .26)
        const int DabCell = 16;
        class Dab { public double X, Z, R, St, Ca, Sa, W; }
        static readonly Dictionary<long, List<Dab>> dabs = new Dictionary<long, List<Dab>>();
        // Browser biomes.js caches snowDropAt on a 6-sample-per-tile grid in 8x8-tile chunks,
        // then bilinearly samples that field for actors. Cache the baked drop values (not H),
        // so SnowReset() mirrors the browser repaint path when the Snow height slider changes.
        const int SnowChunkTiles = 8, SnowSamplesPerTile = 6;
        const int SnowSampleSide = SnowChunkTiles * SnowSamplesPerTile + 1;
        static readonly Dictionary<long, float[]> snowHeightChunks = new Dictionary<long, float[]>();


        public static void SnowReset() { dabs.Clear(); snowHeightChunks.Clear(); }

        static List<Dab> DabsIn(int ci, int cj)
        {
            long key = ((long)ci << 32) ^ (uint)cj;
            List<Dab> L;
            if (dabs.TryGetValue(key, out L)) return L;
            L = new List<Dab>();
            for (int n = 0; n < 3; n++)
            {
                int s = Seed + n * 131;
                double r0 = Noise.DabHash(ci, cj, s + 1);
                if (r0 > (n == 0 ? .55 : n == 1 ? .3 : .12)) continue;
                double x = X0 + (ci + Noise.DabHash(ci, cj, s + 2)) * DabCell - 0;
                double z = Z0 + (cj + Noise.DabHash(ci, cj, s + 3)) * DabCell;
                double r = 2.6 + Noise.DabHash(ci, cj, s + 4) * 4.6;
                double st = 1 + Noise.DabHash(ci, cj, s + 5) * .45;
                double an = Noise.DabHash(ci, cj, s + 6) * 6.283;
                bool ok = true;
                for (int q = 0; q < 5 && ok; q++)
                {
                    double a2 = q * 1.2566, rr = q != 0 ? r * st * 1.25 : 0;
                    if (BiomeW(x + Math.Cos(a2) * rr, z + Math.Sin(a2) * rr, Ice) < .97) ok = false;
                }
                if (ok) L.Add(new Dab { X = x, Z = z, R = r, St = st, Ca = Math.Cos(an), Sa = Math.Sin(an), W = Noise.DabHash(ci, cj, s + 7) * 40 });
            }
            dabs[key] = L;
            return L;
        }

        /// <summary>0..1 height of the painted snow here (1 = full height).</summary>
        public static double SnowH(double wx, double wz)
        {
            int ci = (int)Math.Floor((wx - X0) / DabCell), cj = (int)Math.Floor((wz - Z0) / DabCell);
            double keep = 1;
            for (int j = cj - 1; j <= cj + 1; j++)
                for (int i = ci - 1; i <= ci + 1; i++)
                {
                    var L = DabsIn(i, j);
                    for (int q = 0; q < L.Count; q++)
                    {
                        var d = L[q];
                        double dx = wx - d.X, dz = wz - d.Z, u = (dx * d.Ca + dz * d.Sa) / d.St, v = -dx * d.Sa + dz * d.Ca;
                        double dist = Math.Sqrt(u * u + v * v);
                        if (dist >= d.R * 1.4) continue;
                        dist *= 1 + (V(wx * .13 + d.W, wz * .13 - d.W, Seed + 540) - .5) * .55 + (V(wx * .5 - d.W, wz * .5 + d.W, Seed + 541) - .5) * .16;
                        double tt = 1 - dist / d.R;
                        if (tt <= 0) continue;
                        double h = SStep(0, .5, tt) * (.88 + .12 * tt);
                        keep *= 1 - h;
                    }
                }
            return 1 - keep;
        }

        public static double SnowCover(double wx, double wz) { return SStep(0, .1, SnowH(wx, wz)); }
        public static double SnowDropAt(double wx, double wz) { return -SnowUp * SnowH(wx, wz); }

        // Port of snowDropBil() and snowElev() in biomes.js. The browser samples
        // snowDropAt on SQ=6 points per tile, caches each 8x8 chunk, then smooths
        // the actor/prop height over a 1.8-tile radius to avoid a lumpy foot position.
        static double SnowDropBilinear(double wx, double wz)
        {
            int cx = (int)Math.Floor((wx - X0) / SnowChunkTiles);
            int cz = (int)Math.Floor((wz - Z0) / SnowChunkTiles);
            int chunks = MapW / SnowChunkTiles;
            if (cx < 0 || cz < 0 || cx >= chunks || cz >= chunks) return 0;

            long key = ((long)cx << 32) ^ (uint)cz;
            float[] values;
            if (!snowHeightChunks.TryGetValue(key, out values))
            {
                double x0 = X0 + cx * SnowChunkTiles;
                double z0 = Z0 + cz * SnowChunkTiles;
                double maxIce = 0;
                for (int j = 0; j <= 5; j++)
                    for (int i = 0; i <= 5; i++)
                        maxIce = Math.Max(maxIce, BiomeW(
                            x0 - 1 + i * (SnowChunkTiles + 2.0) / 5.0,
                            z0 - 1 + j * (SnowChunkTiles + 2.0) / 5.0, Ice));

                if (maxIce < .12)
                {
                    snowHeightChunks[key] = null;
                    return 0;
                }

                values = new float[SnowSampleSide * SnowSampleSide];
                for (int j = 0; j < SnowSampleSide; j++)
                    for (int i = 0; i < SnowSampleSide; i++)
                        values[j * SnowSampleSide + i] = (float)SnowDropAt(
                            x0 + i / (double)SnowSamplesPerTile,
                            z0 + j / (double)SnowSamplesPerTile);
                snowHeightChunks[key] = values;
            }
            if (values == null) return 0;

            double u = (wx - X0 - cx * SnowChunkTiles) * SnowSamplesPerTile;
            double v = (wz - Z0 - cz * SnowChunkTiles) * SnowSamplesPerTile;
            int ix = Math.Min(SnowSampleSide - 2, Math.Max(0, (int)u));
            int iz = Math.Min(SnowSampleSide - 2, Math.Max(0, (int)v));
            double fu = u - ix, fv = v - iz;
            int k = iz * SnowSampleSide + ix;
            return (values[k] * (1 - fu) + values[k + 1] * fu) * (1 - fv)
                 + (values[k + SnowSampleSide] * (1 - fu) + values[k + SnowSampleSide + 1] * fu) * fv;
        }

        public static double SnowElevation(double wx, double wz)
        {
            const double r = 1.8;
            return (SnowDropBilinear(wx, wz) * 2
                + SnowDropBilinear(wx + r, wz) + SnowDropBilinear(wx - r, wz)
                + SnowDropBilinear(wx, wz + r) + SnowDropBilinear(wx, wz - r)) / 6.0;
        }


        /// <summary>Painted look of the snow slab: null, or [kind, amount, ...] (1 top, 2 side face, 4 contact shadow).</summary>
        public static double[] SnowSlab(double wx, double wz)
        {
            double L = SnowUp * 1.7, h0 = SnowH(wx, wz), hb = SnowH(wx, wz - L), hs = SnowH(wx + .3, wz - L - .5);
            if (h0 <= .02 && hb <= .02 && hs <= .02) return null;
            double top = SStep(.07, .1, h0), bas = SStep(.07, .1, hb);
            if (top > .5)
            {
                double lip = 1 - SStep(.07, .1, SnowH(wx - .13, wz - .13)), soft = 1 - SStep(.07, .1, SnowH(wx + .22, wz + .22));
                return new[] { 1, top, lip, soft, h0 };
            }
            if (bas > .02 && top < .98)
            {
                double foot = 1 - SStep(.07, .1, SnowH(wx, wz - L - .12));
                return new[] { 2, bas * (1 - top), foot, top, h0 };
            }
            double sh = SStep(.05, .3, hs) * (1 - bas);
            return sh > .01 ? new[] { 4, sh } : null;
        }

        // ---------------- ground colours (RGB 0..255, unclamped like the JS) ----------------

        static GroundRgb RgbFast(double r,double g,double b) { return new GroundRgb(r,g,b); }
        static GroundRgb MixFast(GroundRgb a,GroundRgb b,double t)
        {
            return new GroundRgb(a.r+(b.r-a.r)*t,a.g+(b.g-a.g)*t,a.b+(b.b-a.b)*t);
        }

        static void SnowSlabFast(double wx,double wz,out int kind,out double amount,
            out double detail2,out double detail3,out double detail4)
        {
            double length=SnowUp*1.7,h0=SnowH(wx,wz),hb=SnowH(wx,wz-length),hs=SnowH(wx+.3,wz-length-.5);
            kind=0;amount=detail2=detail3=detail4=0;
            if(h0<=.02&&hb<=.02&&hs<=.02)return;
            double top=SStep(.07,.1,h0),bas=SStep(.07,.1,hb);
            if(top>.5)
            {
                double lip=1-SStep(.07,.1,SnowH(wx-.13,wz-.13));
                double soft=1-SStep(.07,.1,SnowH(wx+.22,wz+.22));
                kind=1;amount=top;detail2=lip;detail3=soft;detail4=h0;
                return;
            }
            if(bas>.02&&top<.98)
            {
                double foot=1-SStep(.07,.1,SnowH(wx,wz-length-.12));
                kind=2;amount=bas*(1-top);detail2=foot;detail3=top;detail4=h0;
                return;
            }
            double shadow=SStep(.05,.3,hs)*(1-bas);
            if(shadow>.01){kind=4;amount=shadow;}
        }

        public static GroundRgb SampleIceCol(double wx,double wz)
        {
            int s=Seed+500;
            double n1=V(wx*.04,wz*.04,s+7),n2=V(wx*.11+5,wz*.11-3,s+8);
            double n3=V(wx*.35,wz*.35,s+2),n4=V(wx*1.4,wz*1.4,s+3),cov=SnowCover(wx,wz);
            GroundRgb ice=MixFast(RgbFast(150,204,226),RgbFast(192,230,244),SStep(.25,.8,n2));
            ice=MixFast(ice,RgbFast(118,176,208),SStep(.55,.9,n1)*.45);
            ice=MixFast(ice,RgbFast(196,230,250),SStep(.7,.95,n3)*.35);
            double r1=Math.Abs(V(wx*.5+11,wz*.5-6,s+5)-.5);
            ice=MixFast(ice,RgbFast(120,164,204),(1-SStep(0,.012,r1))*.18);
            GroundRgb snow=MixFast(RgbFast(226,238,250),RgbFast(250,253,255),SStep(.3,.8,n3));
            snow=MixFast(snow,RgbFast(176,204,232),SStep(.55,.9,V(wx*.18-4,wz*.18+9,s+4))*.5);
            GroundRgb c=MixFast(ice,snow,cov*.96);

            int slabKind;double slabAmount,slab2,slab3,slab4;
            SnowSlabFast(wx,wz,out slabKind,out slabAmount,out slab2,out slab3,out slab4);
            if(slabKind==1)
            {
                GroundRgb lit=MixFast(RgbFast(236,244,252),RgbFast(252,254,255),slab4);
                GroundRgb q=MixFast(c,lit,slabAmount*.9);
                q=MixFast(q,RgbFast(170,196,226),slab3*.22*slabAmount);
                q=MixFast(q,RgbFast(255,255,255),slab2*.8*slabAmount);
                c=q;
            }
            else if(slabKind==2)
            {
                GroundRgb q=MixFast(c,RgbFast(142,180,216),slabAmount*.92);
                q=MixFast(q,RgbFast(92,132,182),slab2*.55*slabAmount);
                c=q;
            }
            else if(slabKind!=0) c=MixFast(c,RgbFast(104,148,196),slabAmount*.3);
            double k=(n4-.5)*12;
            return RgbFast(c.r+k,c.g+k,c.b+k*.6);
        }

        public static GroundRgb SampleDesertCol(double wx,double wz)
        {
            int s=Seed+600;
            double t=wx*.82+wz*.57+V(wx*.06,wz*.06,s)*9+(V(wx*.2,wz*.2,s+1)-.5)*3;
            double ph=t*.33+V(wx*.03,wz*.03,s+2)*6;
            double dune=.5+.5*Math.Sin(ph),rip=.5+.5*Math.Sin(t*2.1),lit=Math.Cos(ph);
            GroundRgb c=MixFast(RgbFast(224,172,96),RgbFast(244,210,142),
                Math.Min(1,Math.Max(0,dune*.8+(V(wx*.3,wz*.3,s+3)-.5)*.5)));
            if(lit<0)c=MixFast(c,RgbFast(196,130,74),Math.Min(.45,-lit*.4*dune));
            double hard=DesertHard(wx,wz);
            c=MixFast(c,MixFast(RgbFast(192,120,72),RgbFast(166,94,58),V(wx*.4,wz*.4,s+6)),hard*.85);
            double cr=Math.Abs(V(wx*.7+2,wz*.7-9,s+7)-.5);
            c=MixFast(c,RgbFast(110,60,38),(1-SStep(0,.02,cr))*hard*.55);
            double f=(1-hard)*(.955+.075*rip)+hard*1;
            return RgbFast(c.r*f,c.g*f,c.b*f);
        }

        public static GroundRgb SampleMushCol(double wx,double wz)
        {
            int s=Seed+700;
            double n1=V(wx*.05,wz*.05,s),n2=V(wx*.14+4,wz*.14-7,s+1);
            double n3=V(wx*.5,wz*.5,s+2),n4=V(wx*1.7,wz*1.7,s+3);
            GroundRgb c=MixFast(RgbFast(54,50,128),RgbFast(108,76,172),SStep(.35,.7,n1));
            c=MixFast(c,RgbFast(56,112,200),SStep(.55,.85,n2)*.7);
            c=MixFast(c,RgbFast(30,28,80),SStep(.5,.8,V(wx*.09-3,wz*.09+2,s+4))*.4);
            c=MixFast(c,RgbFast(112,186,226),SStep(.74,.9,n3*.6+n2*.4)*.4);
            c=MixFast(c,RgbFast(196,120,226),SStep(.8,.95,V(wx*.25+9,wz*.25,s+5))*.28);
            double k=(n4-.5)*16;
            return RgbFast(c.r+k*.7,c.g+k*.6,c.b+k);
        }

        public static GroundRgb SampleCaveCol(double wx,double wz)
        {
            int s=Seed+800;
            double n1=V(wx*.07,wz*.07,s),n2=V(wx*.3,wz*.3,s+1),n3=V(wx*1.3,wz*1.3,s+2);
            GroundRgb c=MixFast(RgbFast(36,34,52),RgbFast(60,56,80),SStep(.35,.75,n1));
            c=MixFast(c,RgbFast(26,24,40),SStep(.55,.85,n2)*.5);
            c=MixFast(c,RgbFast(64,94,120),SStep(.78,.92,V(wx*.15+3,wz*.15-5,s+3))*.5);
            double cr=Math.Abs(V(wx*.6+7,wz*.6+1,s+4)-.5);
            c=MixFast(c,RgbFast(20,18,32),(1-SStep(0,.012,cr))*.45);
            double k=(n3-.5)*10;
            return RgbFast(c.r+k,c.g+k,c.b+k*1.2);
        }

        // Existing array-returning methods remain as compatibility wrappers.
        public static double[] IceCol(double wx,double wz) { return SampleIceCol(wx,wz).ToArray(); }
        public static double[] DesertCol(double wx,double wz) { return SampleDesertCol(wx,wz).ToArray(); }
        public static double[] MushCol(double wx,double wz) { return SampleMushCol(wx,wz).ToArray(); }
        public static double[] CaveCol(double wx,double wz) { return SampleCaveCol(wx,wz).ToArray(); }

        public static double[] IceColLegacy(double wx, double wz)
        {
            int s = Seed + 500;
            double n1 = V(wx * .04, wz * .04, s + 7), n2 = V(wx * .11 + 5, wz * .11 - 3, s + 8), n3 = V(wx * .35, wz * .35, s + 2), n4 = V(wx * 1.4, wz * 1.4, s + 3), cov = SnowCover(wx, wz);
            double[] ice = Mix(C(150, 204, 226), C(192, 230, 244), SStep(.25, .8, n2));
            ice = Mix(ice, C(118, 176, 208), SStep(.55, .9, n1) * .45);
            ice = Mix(ice, C(196, 230, 250), SStep(.7, .95, n3) * .35);
            double r1 = Math.Abs(V(wx * .5 + 11, wz * .5 - 6, s + 5) - .5);
            ice = Mix(ice, C(120, 164, 204), (1 - SStep(0, .012, r1)) * .18);
            double[] snow = Mix(C(226, 238, 250), C(250, 253, 255), SStep(.3, .8, n3));
            snow = Mix(snow, C(176, 204, 232), SStep(.55, .9, V(wx * .18 - 4, wz * .18 + 9, s + 4)) * .5);
            double[] c = Mix(ice, snow, cov * .96);
            double[] S = SnowSlab(wx, wz);
            if (S != null)
            {
                if (S[0] == 1)
                {
                    double[] lit = Mix(C(236, 244, 252), C(252, 254, 255), S[4]);
                    double[] q = Mix(c, lit, S[1] * .9);
                    q = Mix(q, C(170, 196, 226), S[3] * .22 * S[1]);
                    q = Mix(q, C(255, 255, 255), S[2] * .8 * S[1]);
                    c = q;
                }
                else if (S[0] == 2)
                {
                    double[] q = Mix(c, C(142, 180, 216), S[1] * .92);
                    q = Mix(q, C(92, 132, 182), S[2] * .55 * S[1]);
                    c = q;
                }
                else c = Mix(c, C(104, 148, 196), S[1] * .3);
            }
            double k = (n4 - .5) * 12;
            return C(c[0] + k, c[1] + k, c[2] + k * .6);
        }

        public static double DesertHard(double wx, double wz)
        {
            int s = Seed + 600;
            return SStep(.57, .69, V(wx * .07 + 8, wz * .07 - 2, s + 4) * .7 + V(wx * .25, wz * .25, s + 5) * .3);
        }

        static double[] DesertColLegacy(double wx, double wz)
        {
            int s = Seed + 600;
            double t = wx * .82 + wz * .57 + V(wx * .06, wz * .06, s) * 9 + (V(wx * .2, wz * .2, s + 1) - .5) * 3;
            double ph = t * .33 + V(wx * .03, wz * .03, s + 2) * 6;
            double dune = .5 + .5 * Math.Sin(ph), rip = .5 + .5 * Math.Sin(t * 2.1), lit = Math.Cos(ph);
            double[] c = Mix(C(224, 172, 96), C(244, 210, 142), Math.Min(1, Math.Max(0, dune * .8 + (V(wx * .3, wz * .3, s + 3) - .5) * .5)));
            if (lit < 0) c = Mix(c, C(196, 130, 74), Math.Min(.45, -lit * .4 * dune));
            double hard = DesertHard(wx, wz);
            c = Mix(c, Mix(C(192, 120, 72), C(166, 94, 58), V(wx * .4, wz * .4, s + 6)), hard * .85);
            double cr = Math.Abs(V(wx * .7 + 2, wz * .7 - 9, s + 7) - .5);
            c = Mix(c, C(110, 60, 38), (1 - SStep(0, .02, cr)) * hard * .55);
            double f = (1 - hard) * (.955 + .075 * rip) + hard * 1;
            return C(c[0] * f, c[1] * f, c[2] * f);
        }

        static double[] MushColLegacy(double wx, double wz)
        {
            int s = Seed + 700;
            double n1 = V(wx * .05, wz * .05, s), n2 = V(wx * .14 + 4, wz * .14 - 7, s + 1), n3 = V(wx * .5, wz * .5, s + 2), n4 = V(wx * 1.7, wz * 1.7, s + 3);
            double[] c = Mix(C(54, 50, 128), C(108, 76, 172), SStep(.35, .7, n1));
            c = Mix(c, C(56, 112, 200), SStep(.55, .85, n2) * .7);
            c = Mix(c, C(30, 28, 80), SStep(.5, .8, V(wx * .09 - 3, wz * .09 + 2, s + 4)) * .4);
            c = Mix(c, C(112, 186, 226), SStep(.74, .9, n3 * .6 + n2 * .4) * .4);
            c = Mix(c, C(196, 120, 226), SStep(.8, .95, V(wx * .25 + 9, wz * .25, s + 5)) * .28);
            double k = (n4 - .5) * 16;
            return C(c[0] + k * .7, c[1] + k * .6, c[2] + k);
        }

        static double[] CaveColLegacy(double wx, double wz)
        {
            int s = Seed + 800;
            double n1 = V(wx * .07, wz * .07, s), n2 = V(wx * .3, wz * .3, s + 1), n3 = V(wx * 1.3, wz * 1.3, s + 2);
            double[] c = Mix(C(36, 34, 52), C(60, 56, 80), SStep(.35, .75, n1));
            c = Mix(c, C(26, 24, 40), SStep(.55, .85, n2) * .5);
            c = Mix(c, C(64, 94, 120), SStep(.78, .92, V(wx * .15 + 3, wz * .15 - 5, s + 3)) * .5);
            double cr = Math.Abs(V(wx * .6 + 7, wz * .6 + 1, s + 4) - .5);
            c = Mix(c, C(20, 18, 32), (1 - SStep(0, .012, cr)) * .45);
            double k = (n3 - .5) * 10;
            return C(c[0] + k, c[1] + k, c[2] + k * 1.2);
        }
    }
}
