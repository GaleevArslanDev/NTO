Shader "NTO/UI/Interface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Top ("Top", Color) = (0.08,0.27,0.4,1)
        _Bottom ("Bottom", Color) = (0.03,0.12,0.22,1)
        _Edge ("Outline", Color) = (0.2,0.6,0.7,1)
        _Accent ("Accent", Color) = (0.3,1,0.88,1)
        _Corner ("Corner cut", Range(0,0.45)) = 0.15
        _Thickness ("Outline width", Range(0,5)) = 1.5
        [Enum(Plain,0,Button,1,Panel,2,Slot,3,Life,4)] _Style ("Details", Float) = 1
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localPos : TEXCOORD1;
                float4 tint : COLOR;
            };

            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.localPos = v.vertex.xy;
                o.uv = v.texcoord.xy;
                o.tint = v.color;
                return o;
            }

            float4 _Top, _Bottom, _Edge, _Accent, _ClipRect;
            float _Thickness, _Corner, _Style;

            float4 frag(Varyings i) : SV_Target
            {
                // Pixel distances keep the chamfer and the border crisp at any canvas scale.
                float2 size = rcp(max(fwidth(i.uv), 0.000001));
                float2 p = i.uv * size;
                float2 inset = min(p, size - p);
                float shortest = min(size.x, size.y);
                float cut = _Corner * shortest;
                float dist = min(min(inset.x, inset.y), (inset.x + inset.y - cut) * 0.707107);
                float w = max(_Thickness, 0.01) * clamp(shortest / 78.0, 0.75, 1.65);
                float border = 1.0 - smoothstep(w - 0.5, w + 0.5, dist);
                float3 col = lerp(_Bottom.rgb, _Top.rgb, i.uv.y);
                col += _Edge.rgb * 0.075 * exp2(-abs(dist) / 9.0);
                col = lerp(col, _Edge.rgb, border);
                float mark = -2.0;
                if (_Style == 1)
                {
                    float end = min(inset.x - w, w * 2.5 - inset.x);
                    mark = min(end, size.y * 0.22 - abs(p.y - size.y * 0.5));
                    mark = max(mark, min(w - dist, size.x * 0.13 - abs(p.x - size.x * 0.5)));
                }
                if (_Style == 2)
                {
                    float2 q = i.uv.y > 0.5 ? float2(p.x,size.y - p.y) : float2(size.x - p.x,p.y);
                    float x = q.x - q.y * 0.7 - cut - 4.0 * w;
                    float band = 1.25 * w - abs(q.y - 3.2 * w);
                    float rail = min(x, size.x * 0.18 - x);
                    float ticks = min(min(-rail-2*w,rail+15*w), 1.1*w - abs(frac(rail/(4*w))*4*w-2*w));
                    mark = min(band, max(rail, min(ticks,x)));
                }
                if (_Style == 3)
                    mark = min(2.0*w - dist, cut + 4*w - max(inset.x,inset.y));
                if (_Style == 4)
                {
                    float2 crossPos = abs(p - float2(size.y * 0.5, size.y * 0.5));
                    mark = min(size.y * 0.2 - max(crossPos.x,crossPos.y),
                               size.y * 0.065 - min(crossPos.x,crossPos.y));
                }
                col = lerp(col, _Accent.rgb, smoothstep(-0.65,0.65,mark));
                float4 result = float4(col, smoothstep(-0.55,0.55,dist)) * i.tint;
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.localPos, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
