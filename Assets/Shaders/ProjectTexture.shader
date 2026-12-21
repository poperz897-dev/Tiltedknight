Shader "TiltedKnight/ProjectTexture"
{
 Properties { _MainTex ("Texture", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _SrcBlend ("Source blend", Float) = 1 _DstBlend ("Destination blend", Float) = 0 _ZWrite ("Depth write", Float) = 1 _ZTest ("Depth test", Float) = 4 _TKGroundY ("Ground anchor Y", Float) = 0 }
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
   sampler2D _MainTex; float4 _MainTex_ST; float4 _Color; float _TKGroundY;
   struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
   struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
   v2f vert(appdata v) { v2f o; float4 w=mul(unity_ObjectToWorld,v.vertex); o.vertex=TK_ProjectClip(w.xyz,_TKGroundY); o.color=v.color*_Color; o.uv=TRANSFORM_TEX(v.uv,_MainTex); return o; }
   fixed4 frag(v2f i) : SV_Target { return tex2D(_MainTex,i.uv)*i.color; }
   ENDCG
  }
 }
 Fallback "Unlit/Texture"
}
