// Reads ground_points.csv (G,x,z), evaluates the C# ground colour, writes ground_actual.csv: G,x,z,forestR,G,B,worldR,G,B
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TiltedKnight.World;

static class GroundParity
{
    static string F(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
    static string S(string json, string k) { var m = Regex.Match(json, "\"" + k + "\"\\s*:\\s*\"([^\"]*)\""); return m.Groups[1].Value; }
    static float N(string json, string k) { var m = Regex.Match(json, "\"" + k + "\"\\s*:\\s*(-?[0-9.]+)"); return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); }
    static void Main(string[] a)
    {
        // Startup regression: Unity can execute map/render components before the
        // forest bake TextAssets have been loaded. These public samplers must remain
        // usable during that window rather than throwing "Init has not been called".
        GroundRgb startupColour = ForestGround.SampleColor(0.5, 0.5);
        GroundRgb startupWorld = WorldGround.SampleColor(0.5, 0.5);
        GroundRgb startupMeadow = ForestGround.SampleMeadowColor(0.5, 0.5);
        double startupSoil, startupPath, startupForest;
        ForestGround.VegetationSample(0.5, 0.5, out startupSoil, out startupPath, out startupForest);
        double startupShade = ForestGround.PropGroundShade(0.5, 0.5);
        if (ForestGround.IsReady) throw new Exception("ForestGround unexpectedly reported ready before Init().");
        if (double.IsNaN(startupColour.r) || double.IsNaN(startupWorld.g)
            || double.IsNaN(startupMeadow.g) || double.IsNaN(startupSoil) || double.IsNaN(startupPath)
            || double.IsNaN(startupForest) || double.IsNaN(startupShade))
            throw new Exception("Pre-init forest sampling returned NaN.");

        string pj = File.ReadAllText(a[0]), rj = File.ReadAllText(a[1]);
        var plb = new PlateBake { w = (int)N(pj, "w"), h = (int)N(pj, "h"), x0 = N(pj, "x0"), z0 = N(pj, "z0"), cs = N(pj, "cs"), rgb = S(pj, "rgb"), valid = S(pj, "valid"), soil = S(pj, "soil"), path = S(pj, "path") };
        var rb = new RefBake { w = (int)N(rj, "w"), h = (int)N(rj, "h"), x0 = N(rj, "x0"), z0 = N(rj, "z0"), cs = N(rj, "cs"), soil = S(rj, "soil"), sand = S(rj, "sand"), valid = S(rj, "valid"), gr = S(rj, "gr"), so = S(rj, "so"), sa = S(rj, "sa") };
        ForestGround.Init(plb, rb);
        var sb = new StringBuilder();
        foreach (var line in File.ReadAllLines(a[2]))
        {
            if (line.Length == 0) continue;
            var t = line.Split(',');
            double x = double.Parse(t[1], CultureInfo.InvariantCulture), z = double.Parse(t[2], CultureInfo.InvariantCulture);
            var f = ForestGround.Color(x, z); var w = WorldGround.Color(x, z);
            sb.AppendLine("G," + t[1] + "," + t[2] + "," + F(f[0]) + "," + F(f[1]) + "," + F(f[2]) + "," + F(w[0]) + "," + F(w[1]) + "," + F(w[2]));
        }
        File.WriteAllText(a[3], sb.ToString());

        var shade = new StringBuilder();
        foreach (var line in File.ReadAllLines(a[4]))
        {
            if (line.Length == 0) continue;
            var t = line.Split(',');
            double x = double.Parse(t[1], CultureInfo.InvariantCulture), z = double.Parse(t[2], CultureInfo.InvariantCulture);
            shade.AppendLine("S," + t[1] + "," + t[2] + "," + F(ForestGround.PropGroundShade(x, z)));
        }
        File.WriteAllText(a[5], shade.ToString());
    }
}
