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

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _TintCount;
            float _TintMode0, _TintMode1, _TintMode2;
            float4 _TintColor0, _TintColor1, _TintColor2;
            float _TintAlpha0, _TintAlpha1, _TintAlpha2;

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
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            float3 RGBToHSL(float3 c)
            {
                float hi = max(c.r, max(c.g, c.b));
                float lo = min(c.r, min(c.g, c.b));
                float d = hi - lo;
                float l = (hi + lo) * 0.5;
                float h = 0;
                float s = 0;
                if (d > 0.00001)
                {
                    s = d / max(0.00001, 1.0 - abs(2.0 * l - 1.0));
                    if (hi == c.r) h = (c.g - c.b) / d + (c.g < c.b ? 6.0 : 0.0);
                    else if (hi == c.g) h = (c.b - c.r) / d + 2.0;
                    else h = (c.r - c.g) / d + 4.0;
                    h /= 6.0;
                }
                return float3(h, s, l);
            }

            float HuePart(float p, float q, float t)
            {
                if (t < 0) t += 1;
                if (t > 1) t -= 1;
                if (t < 1.0/6.0) return p + (q - p) * 6.0 * t;
                if (t < 1.0/2.0) return q;
                if (t < 2.0/3.0) return p + (q - p) * (2.0/3.0 - t) * 6.0;
                return p;
            }

            float3 HSLToRGB(float3 hsl)
            {
                if (hsl.y <= 0.00001) return hsl.zzz;
                float q = hsl.z < 0.5 ? hsl.z * (1.0 + hsl.y) : hsl.z + hsl.y - hsl.z * hsl.y;
                float p = 2.0 * hsl.z - q;
                return float3(
                    HuePart(p, q, hsl.x + 1.0/3.0),
                    HuePart(p, q, hsl.x),
                    HuePart(p, q, hsl.x - 1.0/3.0));
            }

            float3 ApplyTint(float3 baseColour, float4 tint, float mode, float amount)
            {
                float3 blend = baseColour;
                if (mode < 0.5) // canvas "color": use source hue/saturation, preserve destination luminance
                {
                    float3 a = RGBToHSL(baseColour);
                    float3 b = RGBToHSL(tint.rgb);
                    blend = HSLToRGB(float3(b.x, b.y, a.z));
                }
                else if (mode < 1.5) // canvas "saturation": preserve destination hue/luminance
                {
                    float3 a = RGBToHSL(baseColour);
                    float3 b = RGBToHSL(tint.rgb);
                    blend = HSLToRGB(float3(a.x, b.y, a.z));
                }
                else if (mode < 2.5) // screen
                    blend = 1.0 - (1.0 - baseColour) * (1.0 - tint.rgb);
                else if (mode < 3.5) // multiply
                    blend = baseColour * tint.rgb;
                else // hue
                {
                    float3 a = RGBToHSL(baseColour);
                    float3 b = RGBToHSL(tint.rgb);
                    blend = HSLToRGB(float3(b.x, a.y, a.z));
                }
                return lerp(baseColour, blend, saturate(amount));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                clip(c.a - 0.001);
                if (_TintCount > 0.5) c.rgb = ApplyTint(c.rgb, _TintColor0, _TintMode0, _TintAlpha0);
                if (_TintCount > 1.5) c.rgb = ApplyTint(c.rgb, _TintColor1, _TintMode1, _TintAlpha1);
                if (_TintCount > 2.5) c.rgb = ApplyTint(c.rgb, _TintColor2, _TintMode2, _TintAlpha2);
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}