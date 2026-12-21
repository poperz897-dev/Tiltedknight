using System;
using System.Globalization;
using System.IO;
using TiltedKnight.MapPreview;

static class ProjectionParity
{
    static double D(string value) { return double.Parse(value, CultureInfo.InvariantCulture); }

    static void Main(string[] args)
    {
        string[] lines = File.ReadAllLines(args[0]);
        int count = 0;
        double maxX = 0, maxY = 0;
        for (int line = 1; line < lines.Length; line++)
        {
            if (string.IsNullOrWhiteSpace(lines[line])) continue;
            string[] p = lines[line].Split(',');
            WorldScreenPoint actual = WorldProjectionMath.Project(
                D(p[0]), D(p[1]), D(p[2]), D(p[3]), D(p[4]), D(p[5]), p[6] == "1",
                D(p[7]), D(p[8]), D(p[9]), D(p[10]),
                D(p[11]), D(p[12]), D(p[13]), D(p[14]));
            double dx = Math.Abs(actual.x - D(p[15]));
            double dy = Math.Abs(actual.y - D(p[16]));
            if (dx > maxX) maxX = dx;
            if (dy > maxY) maxY = dy;
            count++;
            if (double.IsNaN(actual.depth) || double.IsInfinity(actual.depth) || actual.depth <= 0)
                throw new Exception("Invalid projected depth at case " + count);
        }
        Console.WriteLine("Browser P() projection cases: " + count);
        Console.WriteLine("Max horizontal error: " + maxX.ToString("R", CultureInfo.InvariantCulture) + " px");
        Console.WriteLine("Max vertical error: " + maxY.ToString("R", CultureInfo.InvariantCulture) + " px");
        if (count < 5000 || maxX > 0.00001 || maxY > 0.00001)
            throw new Exception("Camera projection parity failed.");
        Console.WriteLine("PASS: browser and Unity projection math match.");
    }
}
