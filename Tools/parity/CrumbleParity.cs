using System; using System.IO; using System.Text; using System.Globalization; using System.Linq;
using TiltedKnight.Gameplay;
class CrumbleParity {
  static void Main(string[] a){
    var g=new GameWorld(); g.Rnd=GameWorld.Mulberry32(12345); var inv=CultureInfo.InvariantCulture; var o=new StringBuilder();
    g.AddWall(0,0,3,1,3,"A",true); g.AddWall(5,0,1,3,3,"B",false); g.AddWall(10,0,5,1,3,"P",true,true);
    var cam=new double[]{0,12,-30};
    var st=new System.Collections.Generic.Dictionary<int,double[]>{{30,new[]{1.5,1.5,0.5,1.6}},{90,new[]{2.2,1.0,0.5,1.6}},{150,new[]{0.8,2.0,0.5,3.52}},{200,new[]{5.5,1.5,1.5,1.6}},{260,new[]{10.5,1.5,0.5,1.6}},{320,new[]{12.5,1.0,0.5,3.52}},{380,new[]{13.5,2.0,0.5,3.52}}};
    Func<double,string> f6=v=>v.ToString("F6",inv);
    for(int f=0;f<900;f++){
      if(st.ContainsKey(f)){var s=st[f]; g.Strike(s[0],s[1],s[2],s[3],cam);}
      g.TickWalls(1.0/60);
      if(f%15==0){double sx=0,sy=0,sz=0;int sl=0;foreach(var q in g.debris){sx+=q.x;sy+=q.y;sz+=q.z;if(q.sl)sl++;}
        var al=new System.Collections.Generic.List<string>();
        foreach(var w in g.All()){ if(w.vox!=null){int c=0;double b=0;for(int i=0;i<w.vox.alive.Length;i++)if(w.vox.alive[i]!=0)c++;for(int i=0;i<w.vox.bx.Length;i++)b+=(double)w.vox.bx[i]+(double)w.vox.by[i]+(double)w.vox.bz[i];al.Add(c+":"+f6(b));} else al.Add("i"); }
        o.Append("F "+f+" "+g.debris.Count+" "+sl+" "+f6(sx)+" "+f6(sy)+" "+f6(sz)+" "+string.Join(",",al)+"\n"); }
    }
    File.WriteAllText(a[0],o.ToString()); Console.WriteLine("cs lines "+o.ToString().Split('\n').Length);
  }
}
