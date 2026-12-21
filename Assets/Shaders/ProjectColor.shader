Shader "TiltedKnight/ProjectColor"
{
 Properties { _Color ("Color", Color) = (1,1,1,1) _SrcBlend ("Source blend", Float) = 1 _DstBlend ("Destination blend", Float) = 0 _ZWrite ("Depth write", Float) = 1 _ZTest ("Depth test", Float) = 4 }
 SubShader
 {
  Tags { "Queue"="Geometry" "RenderType"="Opaque" }
  Cull Off Blend [_SrcBlend] [_DstBlend] ZWrite [_ZWrite] ZTest [_ZTest]
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "WorldProjection.cginc"
   float4 _Color;
   struct appdata { float4 vertex : POSITION; float4 color : COLOR; };
   struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; };
   v2f vert(appdata v) { v2f o; float4 w=mul(unity_ObjectToWorld,v.vertex); o.vertex=TK_ProjectClip(w.xyz); o.color=v.color*_Color; return o; }
   fixed4 frag(v2f i) : SV_Target { return i.color; }
   ENDCG
  }
 }
 Fallback "Unlit/Color"
}
