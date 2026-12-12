Shader "NTO/UI/Harvest"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [Toggle] _Segment ("Segment", Float) = 0
        _Top ("Top", Color) = (0.055,0.17,0.25,1)
        _Bottom ("Bottom", Color) = (0.018,0.065,0.12,1)
        _Edge ("Rim", Color) = (0.15,0.4,0.48,1)
        _Thickness ("Rim in pixels", Range(0,3)) = 1.0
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

            float4 _ClipRect;
            float4 _Top, _Bottom, _Edge;
            float _Thickness, _Segment;

            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float2 inset = min(uv, 1-uv);
                float cut = min(uv.x + (1-uv.y)*0.18, 1-uv.x + uv.y*0.18) - 0.11;
                float skew = uv.x - 0.38*(uv.y-0.5);
                float side = min(skew,1-skew) - 0.243;
                float dx = _Segment > 0.5 ? side : min(inset.x-0.006,cut);
                float dy = inset.y - (_Segment > 0.5 ? 0.065 : 0.023);
                // Distances in screen pixels soften the edges even on distant world canvases.
                float d = min(dx/max(fwidth(dx),0.00001),dy/max(fwidth(dy),0.00001));
                float rim = 1-smoothstep(_Thickness-0.55,_Thickness+0.55,d);
                float3 col = lerp(_Bottom.rgb,_Top.rgb,uv.y);
                col = lerp(col,_Edge.rgb,rim);
                float4 result = float4(col,smoothstep(-0.65,0.65,d)) * i.tint;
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
