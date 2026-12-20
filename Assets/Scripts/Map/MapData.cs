using System;

namespace TiltedKnight.MapPreview
{
    // Mirrors Assets/MapBake/WorldProps.json (written by the bake from the original web game).
    [Serializable] public class MapInfo { public int X0, Z0, W, H, PCH; }
    [Serializable] public class CamInfo { public float floor, fov, dist, lookZ; }
    [Serializable] public class XZ { public float x, z, r; }
    [Serializable] public class PropType { public string id; public int w, h; public float ay, fx, fz; }
    [Serializable] public class PropInst { public string t; public float x, z, wt; public float[] tint; public int sh; }
    [Serializable] public class JumpPoint { public string name; public float x, z; public int n; }
    [Serializable] public class GroundFile { public string file; public float x0, z0, size; }
    [Serializable] public class GroundTier { public string name; public float y; public GroundFile[] files; }

    [Serializable]
    public class MapData
    {
        public MapInfo map;
        public CamInfo cam;
        public XZ spawn, show;
        public PropType[] types;
        public PropInst[] props;
        public JumpPoint[] jumps;
        public GroundTier[] tiers;
    }
}
