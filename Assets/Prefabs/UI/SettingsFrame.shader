Shader "NTO/UI/Settings Frame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Top ("Top", Color) = (0.068, 0.235, 0.358, 1)
        _Bottom ("Bottom", Color) = (0.025, 0.108, 0.202, 1)
        _Edge ("Outline", Color) = (0.21, 0.63, 0.72, 1)
        _Accent ("Accent", Color) = (0.21, 0.94, 0.89, 1)
        _Thickness ("Outline width at 1080p", Range(0.5, 6)) = 2
        _Corner ("Corner cut", Range(0, 80)) = 34
        _Glow ("Edge glow", Range(0, 0.5)) = 0.12
        [Toggle] _Details ("Decorative strips", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 tint : COLOR;
            };

            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.tint = v.color;
                return o;
            }

            float4 _Top, _Bottom, _Edge, _Accent;
            float _Thickness, _Corner, _Glow, _Details;

            // Positive distance inside a chamfered rectangle.
            float panelDistance(float2 p, float corner)
            {
                return min(min(p.x, p.y), (p.x + p.y - corner) * 0.707107);
            }

            float4 frag(Varyings i) : SV_Target
            {
                // A sprite-free UI Image supplies UVs from 0 to 1.
                float2 pixels = rcp(max(fwidth(i.uv), 0.000001));
                float unit = max(0.5, pixels.y / 1000.0);
                float aa = 0.5 / unit;
                float2 size = pixels / unit;
                float2 p = i.uv * size;
                float2 inset = min(p, size - p);
                float dist = panelDistance(inset, _Corner);
                float w = max(_Thickness, 2.0 * aa);

                float3 col = lerp(_Bottom.rgb, _Top.rgb, i.uv.y);
                col += _Accent.rgb * _Glow * exp2(-max(dist, 0.0) / 17.0);
                float border = 1.0 - smoothstep(w - aa, w + aa, dist);
                col = lerp(col, _Edge.rgb, border);

                // Mirrored inset rails, with a notched end and diagonal ticks.
                float2 rail = i.uv.y > 0.5 ? float2(p.x, size.y - p.y)
                                            : float2(size.x - p.x, p.y);
                float x = rail.x - 0.065 * size.x - rail.y * 0.72;
                float y = abs(rail.y - 12.0);
                float bar = min(min(x, 168.0 - x), 5.0 - y);
                float stripes = min(min(x - 180.0, 279.0 - x), 5.0 - y);
                stripes = min(stripes, 5.0 - abs(frac((x - 176.0) / 17.0) * 17.0 - 8.5));
                float side = min(5.0 - abs(inset.x - 9.0),
                                 56.0 - abs(p.y - size.y * 0.5) - abs(inset.x - 9.0));
                float detail = max(max(bar, stripes), side);
                col = lerp(col, _Accent.rgb, _Details * smoothstep(-aa, aa, detail));
                return float4(col, smoothstep(-aa, aa, dist)) * i.tint;
            }
            ENDCG
        }
    }
}
