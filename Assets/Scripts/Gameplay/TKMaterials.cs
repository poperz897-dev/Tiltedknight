using UnityEngine;

namespace TiltedKnight.Gameplay
{
    /// <summary>Two vertex-colour unlit materials shared by the crumble, turret and mob renderers: Opaque (depth write on) and Alpha
    /// (blended, no depth write, for the soft shadows). Built on Unity's built-in Hidden/Internal-Colored shader.</summary>
    public static class TKMaterials
    {
        static Material opaque, alpha;
        static Shader projectColorShader;

        // GameController supplies the serialized shader reference from TK_Map.
        // This keeps ProjectColor in standalone player builds even though its
        // materials are constructed dynamically after the scene has loaded.
        public static void Initialize(Shader shader)
        {
            if (shader == null || projectColorShader == shader) return;
            projectColorShader = shader;
            if (opaque != null) { Object.Destroy(opaque); opaque = null; }
            if (alpha != null) { Object.Destroy(alpha); alpha = null; }
        }

        public static Material Opaque() { if (opaque == null) opaque = Make(false); return opaque; }
        public static Material Alpha() { if (alpha == null) alpha = Make(true); return alpha; }

        static Material Make(bool blend)
        {
            Shader shader = projectColorShader != null ? projectColorShader
                : (Shader.Find("TiltedKnight/ProjectColor") ?? Shader.Find("Hidden/Internal-Colored"));
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            m.SetInt("_SrcBlend", (int)(blend ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One));
            m.SetInt("_DstBlend", (int)(blend ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            m.SetInt("_Cull", 0); m.SetInt("_ZWrite", blend ? 0 : 1);
            m.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            if (blend) m.renderQueue = 3000;
            return m;
        }
    }
}