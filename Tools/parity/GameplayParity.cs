using System; using System.IO; using System.Text; using System.Globalization; using System.Linq;
using TiltedKnight.Gameplay;
class GameplayParity {
  static void RequireVersionBump(GameWorld world, long before, string operation) {
    if (world.DepthVersion <= before)
      throw new Exception("DepthVersion did not advance after " + operation);
  }
  static void CheckDepthVersionMutations() {
    var probe = new GameWorld();
    if (probe.DepthVersion <= 0) throw new Exception("GenDepths did not initialise DepthVersion");

    long before = probe.DepthVersion;
    probe.SetCover(false);
    RequireVersionBump(probe, before, "SetCover(false)");
    before = probe.DepthVersion;
    probe.SetCover(false);
    if (probe.DepthVersion != before) throw new Exception("No-op SetCover changed DepthVersion");

    probe.plX = 0.5; probe.plZ = 0.5;
    before = probe.DepthVersion;
    if (!probe.Dig(0, 1, 1)) throw new Exception("DepthVersion probe could not dig test cell");
    RequireVersionBump(probe, before, "Dig");
    before = probe.DepthVersion;
    if (!probe.Dig(2, 1, 1)) throw new Exception("DepthVersion probe could not fill test cell");
    RequireVersionBump(probe, before, "Fill");

    before = probe.DepthVersion;
    probe.AddWall(2, 2, 1, 1, 2, "DepthVersion probe wall", true);
    RequireVersionBump(probe, before, "AddWall/Flatten");

    before = probe.DepthVersion;
    probe.Regenerate();
    RequireVersionBump(probe, before, "Regenerate/GenDepths");

    before = probe.DepthVersion;
    probe.SetCover(true);
    RequireVersionBump(probe, before, "SetCover(true)");
    before = probe.DepthVersion;
    probe.SetCover(false);
    RequireVersionBump(probe, before, "restore cover/Flatten");
  }
  static string Inv(GameWorld g){ return "{"+string.Join(",", new[]{"Flagstone","Rubble","Stone","Bedrock","Coal","Iron","Gold"}.Select(k=>"\""+k+"\":"+g.inv[k]))+"}"; }
  static void Main(string[] a){
    CheckDepthVersionMutations();
    var o=new StringBuilder(); var g=new GameWorld(); var inv=CultureInfo.InvariantCulture;
    for(int x=-320;x<320;x+=7)for(int z=-320;z<320;z+=5) o.Append("D "+x+" "+z+" "+g.DemoDepth(x,z)+" "+g.OreAt(x,z,1)+" "+g.OreAt(x,z,2)+" "+g.OreAt(x,z,3)+"\n");
    g.SetCover(false); g.plX=-10.3; g.plZ=3.4;
    int[][] cells={new[]{-9,3},new[]{-8,4},new[]{-11,2},new[]{-12,5},new[]{-7,3},new[]{-9,6},new[]{-10,3},new[]{-10,4}};
    for(int r=0;r<5;r++)foreach(var c in cells){g.Dig(0,c[0],c[1]);o.Append("M0 "+c[0]+" "+c[1]+" "+g.depths[GameWorld.Idx(c[0],c[1])]+" "+Inv(g)+"\n");}
    foreach(var c in cells){g.Dig(2,c[0],c[1]);o.Append("M2 "+c[0]+" "+c[1]+" "+g.depths[GameWorld.Idx(c[0],c[1])]+" "+Inv(g)+"\n");}
    g.SetCover(true); g.SetCover(false); long sum=0; foreach(var b in g.depths) sum+=b; o.Append("cover "+sum+"\n");
    foreach(var k in new[]{"full","frontRow","frontBack","openFront","single"}) g.BuildRoom(k,3,3,1);
    o.Append("walls "+g.walls.Count+" "+string.Join("|", g.walls.Take(40).Select(w=>w.x+","+w.z+","+w.w+","+w.d+","+(w.ax?1:0)))+"\n");
    g.plX=0.5; g.plZ=0.5;
    int[][] dirs={new[]{1,0,0,0},new[]{0,1,0,0},new[]{0,0,1,0},new[]{0,0,0,1},new[]{1,0,1,0},new[]{0,1,0,1}};
    for(int i=0;i<600;i++){var d=dirs[(i/50)%dirs.Length]; g.Move(1.0/60,d[0]!=0,d[1]!=0,d[2]!=0,d[3]!=0); if(i%20==0)o.Append("P "+g.plX.ToString("F6",inv)+" "+g.plZ.ToString("F6",inv)+"\n");}
    File.WriteAllText(a[0],o.ToString()); Console.WriteLine("cs lines "+o.ToString().Split('\n').Length);
  }
}
