Shader "NTO/MiningChips"
{
    Properties
    {
        _Light ("Facet brightness", Range(0.3,2)) = 1.15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 tint : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.tint = v.color;
                return o;
            }
            float _Light;
            float4 frag(v2f i) : SV_Target
            {
                float2 p = 2*i.uv-1;
                float edge = max(abs(p.x)+0.4*abs(p.y),abs(p.y-0.23*p.x)+0.26*abs(p.x));
                float a = (1-smoothstep(.78,.93,edge))*i.tint.a;
                float face = p.y > abs(p.x)*0.45 ? 1.4 : (p.x > 0 ? 0.72 : 0.48);
                float3 rgb = (i.tint.rgb + float3(.04,.04,.055))*face*_Light;
                rgb += float3(.14,.28,.42)*step(.53, p.y);
                return float4(rgb*a,a);
            }
            ENDCG
        }
    }
}
