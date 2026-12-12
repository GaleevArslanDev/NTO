Shader "NTO/UI/AssistantFace"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SpriteRect ("Sprite UV bounds", Vector) = (0.03432,0.62394,0.40896,0.97987)
        _Expression ("Smile, brow slope, blush, asymmetric lift", Vector) = (0.8,0,0,0)
        _Mouth ("Open, round", Vector) = (0,0,0,0)
        _Ink ("Line", Color) = (0.07,0.10,0.19,1)
        _Tongue ("Tongue", Color) = (1,0.46,0.57,1)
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
            sampler2D _MainTex;
            float4 _SpriteRect, _Expression, _Mouth, _Ink, _Tongue;

            float4 frag(Varyings i) : SV_Target
            {
                float2 span = _SpriteRect.zw - _SpriteRect.xy;
                float2 uv = (i.uv - _SpriteRect.xy) / span;
                // Top-down coordinates relative to the original smiling sprite.
                float2 p = float2(uv.x - 0.475, 1.0 - uv.y);
                float aa = max(0.001, fwidth(p.y) * 0.6);
                float4 face = tex2D(_MainTex, i.uv);

                // Interpolate adjacent skin at the same height under the animated mouth.
                float2 left = i.uv + float2((-0.114-p.x)*span.x, 0);
                float2 right = i.uv + float2((0.114-p.x)*span.x, 0);
                float3 skin = lerp(tex2D(_MainTex, left).rgb, tex2D(_MainTex, right).rgb,
                                   saturate(0.5 + p.x / 0.228));
                float erase = max(abs(p.x)-0.092, abs(p.y-0.522)-0.051);
                face.rgb = lerp(face.rgb, skin, 1-smoothstep(0,0.018,erase));

                float open = _Mouth.x;
                float width = lerp(0.076,0.042,_Mouth.y);
                float x = clamp(p.x / width, -1.0, 1.0);
                float arc = _Expression.x * (0.022 - 0.045*x*x) * (1-open*0.84);
                float y = p.y - 0.529 - arc - open*0.022;
                float radius = open*0.058*sqrt(saturate(1-x*x));
                float mouth = length(float2(p.x-width*x, max(0,abs(y)-radius)));
                float3 inside = lerp(_Ink.rgb, _Tongue.rgb,
                    smoothstep(0.004,0.022,y) * smoothstep(0.0,0.013,radius-abs(y)));
                face.rgb = lerp(face.rgb, inside, 1-smoothstep(0.011-aa,0.011+aa,mouth));

                float cheek = length((float2(abs(p.x),p.y)-float2(0.235,0.499))*float2(10,23));
                face.rgb = lerp(face.rgb, _Tongue.rgb, _Expression.z * 0.55*(1-smoothstep(0,1,cheek)));
                float bx = abs(p.x)-0.214;
                float t = clamp(bx,-0.082,0.082);
                float by = 0.237 - t*_Expression.y - _Expression.w*sign(p.x) + 1.8*t*t;
                float brow = length(float2(bx-t,p.y-by));
                float weight = saturate(abs(_Expression.y)*2 + abs(_Expression.w)*20);
                face.rgb = lerp(face.rgb,_Ink.rgb,weight*(1-smoothstep(0.014-aa,0.014+aa,brow)));
                float4 result = face * i.tint;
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
