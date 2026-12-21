Shader "TiltedKnight/FullMapGroundOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Baked ground texture", 2D) = "white" {}
        _RatioTex ("Procedural ground ratio", 2D) = "white" {}
        _MapOrigin ("Map origin", Vector) = (-320,-320,0,0)
        _MapSize ("Map size", Float) = 640
        _ZTest ("Depth test", Float) = 8
    }
    SubShader
    {
        Tags { "Queue"="Geometry-10" "RenderType"="Opaque" }
        Cull Off
        ZWrite Off
        ZTest [_ZTest]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "WorldProjection.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _RatioTex;
            float4 _MapOrigin;
            float _MapSize;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXZ : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.vertex = TK_ProjectClip(world.xyz,0.0);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldXZ = world.xz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 baked = tex2D(_MainTex, i.uv);
                float2 mapUV = (i.worldXZ - _MapOrigin.xy) / max(1.0, _MapSize);
                float3 ratio = tex2D(_RatioTex, mapUV).rgb * 4.0;
                baked.rgb = saturate(baked.rgb * ratio);
                return baked;
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}