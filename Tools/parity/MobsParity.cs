using System; using System.IO; using System.Text; using System.Globalization; using System.Linq;
using TiltedKnight.Gameplay;
class MobsParity {
  static void Main(string[] a){
    var g=new GameWorld(); g.Rnd=GameWorld.Mulberry32(777); var inv=CultureInfo.InvariantCulture; var o=new StringBuilder();
    g.AddWall(4,-3,3,1,3,"A",true); g.AddWall(-6,4,1,3,3,"B",false); g.AddTurret(3,3); g.AddTurret(-4,-4);
    var cam=new double[]{0,12,-30}; Func<double,string> f6=v=>v.ToString("F6",inv);
    for(int f=0;f<2400;f++){
      double t=f/60.0; g.plX=0.5+Math.Floor(6*Math.Cos(t*.3)*1e6+0.5)/1e6; g.plZ=0.5+Math.Floor(5*Math.Sin(t*.3)*1e6+0.5)/1e6;
      g.Tick(1.0/60,cam);
      if(f%30==0){double sx=0,sz=0,hp=0; var st=new System.Collections.Generic.SortedDictionary<string,int>(StringComparer.Ordinal);
        foreach(var m in g.mobs){sx+=m.x;sz+=m.z;hp+=m.hp; st[m.st]=(st.ContainsKey(m.st)?st[m.st]:0)+1;}
        o.Append("F "+f+" "+g.mobs.Count+" "+string.Join(",",st.Select(k=>k.Key+k.Value))+" "+f6(sx)+" "+f6(sz)+" "+f6(hp)+" "+g.bullets.Count+" "+g.debris.Count+" "+string.Join(",",g.turrets.Select(q=>f6(q.a)))+"\n");}
    }
    File.WriteAllText(a[0],o.ToString()); Console.WriteLine("cs lines "+o.ToString().Split('\n').Length);
  }
}
