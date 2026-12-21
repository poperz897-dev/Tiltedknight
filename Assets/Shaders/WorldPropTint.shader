Shader "TiltedKnight/WorldPropTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _TintCount ("Tint operation count", Float) = 0
        _TintMode0 ("Tint mode 0", Float) = 0
        _TintMode1 ("Tint mode 1", Float) = 0
        _TintMode2 ("Tint mode 2", Float) = 0
        _TintColor0 ("Tint colour 0", Color) = (1,1,1,1)
        _TintColor1 ("Tint colour 1", Color) = (1,1,1,1)
        _TintColor2 ("Tint colour 2", Color) = (1,1,1,1)
        _TintAlpha0 ("Tint alpha 0", Float) = 0
        _TintAlpha1 ("Tint alpha 1", Float) = 0
        _TintAlpha2 ("Tint alpha 2", Float) = 0
        [PerRendererData] _GroundShadeTex ("Ground shade map", 2D) = "white" {}
        _HasGroundShade ("Use ground shade map", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "WorldProjection.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _TintCount;
            float _TintMode0, _TintMode1, _TintMode2;
            float4 _TintColor0, _TintColor1, _TintColor2;
            float _TintAlpha0, _TintAlpha1, _TintAlpha2;
            sampler2D _GroundShadeTex;
            float _HasGroundShade;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                // Sprite pivots sit on the browser prop ground anchor. Preserve that
                // anchor while projecting every vertex through the same depth clamp
                // and optional floor/wall blend used by the terrain.
                float groundY = unity_ObjectToWorld._m13;
                o.vertex = TK_ProjectClip(worldPosition, groundY);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            // W3C/Canvas blend helpers. The browser applies these operations to
            // sRGB canvas channels, so the fragment converts sampled linear texture
            // values to sRGB before blending and back afterwards in Linear projects.
            float Lum(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }
            float Sat(float3 c) { return max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b)); }

            float3 ClipColor(float3 c)
            {
                float l = Lum(c);
                float n = min(c.r, min(c.g, c.b));
                float x = max(c.r, max(c.g, c.b));
                if (n < 0.0)
                    c = l + ((c - l) * l) / max(0.00001, l - n);
                if (x > 1.0)
                    c = l + ((c - l) * (1.0 - l)) / max(0.00001, x - l);
                return saturate(c);
            }

            float3 SetLum(float3 c, float l)
            {
                return ClipColor(c + (l - Lum(c)));
            }

            float3 SetSat(float3 c, float s)
            {
                float lo = min(c.r, min(c.g, c.b));
                float hi = max(c.r, max(c.g, c.b));
                if (hi - lo <= 0.00001) return float3(0,0,0);
                return (c - lo) * (s / (hi - lo));
            }

            float3 ApplyTint(float3 baseColour, float4 tint, float mode, float amount)
            {
                float3 blend = baseColour;
                if (mode < 0.5) // Canvas "color": tint hue/saturation, preserve base luminosity
                    blend = SetLum(tint.rgb, Lum(baseColour));
                else if (mode < 1.5) // Canvas "saturation": preserve base hue, apply tint saturation
                    blend = SetLum(SetSat(baseColour, Sat(tint.rgb)), Lum(baseColour));
                else if (mode < 2.5) // Canvas "screen"
                    blend = 1.0 - (1.0 - baseColour) * (1.0 - tint.rgb);
                else if (mode < 3.5) // Canvas "multiply"
                    blend = baseColour * tint.rgb;
                else // Canvas "hue": tint hue, preserve base saturation/luminosity
                    blend = SetLum(SetSat(tint.rgb, Sat(baseColour)), Lum(baseColour));
                return lerp(baseColour, blend, saturate(amount));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                clip(c.a - 0.001);

                float3 channels;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    channels = c.rgb;
                #else
                    channels = LinearToGammaSpace(c.rgb);
                #endif

                if (_TintCount > 0.5) channels = ApplyTint(channels, _TintColor0, _TintMode0, _TintAlpha0);
                if (_TintCount > 1.5) channels = ApplyTint(channels, _TintColor1, _TintMode1, _TintAlpha1);
                if (_TintCount > 2.5) channels = ApplyTint(channels, _TintColor2, _TintMode2, _TintAlpha2);

                // Match WebPreview/shadedSprite(): per-pixel ground multiply first,
                // then its subtle warm highlight. The 16x12 map is generated per prop.
                float4 groundShade = tex2D(_GroundShadeTex, i.uv);
                float useGroundShade = saturate(_HasGroundShade);
                channels *= lerp(float3(1,1,1), groundShade.rgb, useGroundShade);
                channels = lerp(channels, float3(1.0, 0.9411765, 0.6745098),
                    saturate(groundShade.a * useGroundShade));

                #if defined(UNITY_COLORSPACE_GAMMA)
                    c.rgb = channels;
                #else
                    c.rgb = GammaToLinearSpace(channels);
                #endif

                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}