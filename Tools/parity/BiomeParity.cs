// Reads points.csv, evaluates the C# port, writes actual.csv in the same column layout as expected.csv.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using TiltedKnight.Core;
using TiltedKnight.World;

static class BiomeParity
{
    static string F(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
    static void Main(string[] a)
    {
        var sb = new StringBuilder();
        var bw = new double[5];
        foreach (var line in File.ReadAllLines(a[0]))
        {
            if (line.Length == 0) continue;
            var t = line.Split(',');
            double p1 = double.Parse(t[1], CultureInfo.InvariantCulture), p2 = double.Parse(t[2], CultureInfo.InvariantCulture);
            switch (t[0])
            {
                case "H": { int s = int.Parse(t[3]); sb.AppendLine("H," + t[1] + "," + t[2] + "," + t[3] + "," + F(Noise.Hash((int)p1, (int)p2, s))); break; }
                case "D": { int s = int.Parse(t[3]); sb.AppendLine("D," + t[1] + "," + t[2] + "," + t[3] + "," + F(Noise.DabHash((int)p1, (int)p2, s))); break; }
                case "V": { int s = int.Parse(t[3]); sb.AppendLine("V," + t[1] + "," + t[2] + "," + t[3] + "," + F(Noise.VNoise(p1, p2, s))); break; }
                case "J":
                {
                    double x, z;
                    BiomeWorld.BiomeJumpPoint((int)p1, out x, out z);
                    sb.AppendLine("J," + t[1] + "," + F(x) + "," + F(z));
                    break;
                }
                case "P":
                {
                    BiomeWorld.BiomeMix(p1, p2, bw);
                    var o = new StringBuilder("P," + t[1] + "," + t[2]);
                    for (int i = 0; i < 5; i++) o.Append("," + F(bw[i]));
                    o.Append("," + F(BiomeWorld.SnowH(p1, p2)) + "," + F(BiomeWorld.SnowCover(p1, p2)));
                    foreach (var c in new[] { BiomeWorld.IceCol(p1, p2), BiomeWorld.DesertCol(p1, p2), BiomeWorld.MushCol(p1, p2), BiomeWorld.CaveCol(p1, p2) })
                        o.Append("," + F(c[0]) + "," + F(c[1]) + "," + F(c[2]));
                    var sl = BiomeWorld.SnowSlab(p1, p2);
                    o.Append("," + (sl != null ? F(sl[0]) : "0") + "," + (sl != null ? F(sl[1]) : "0"));
                    sb.AppendLine(o.ToString());
                    break;
                }
            }
        }
        File.WriteAllText(a[1], sb.ToString());
    }
}
