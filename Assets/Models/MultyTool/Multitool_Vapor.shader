Shader "NTO/Vapor"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; fixed4 tint : COLOR; float2 uv : TEXCOORD0; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.tint = v.color;
                o.uv = v.texcoord.xy * 2 - 1;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = i.tint;
                c.a *= 1 - smoothstep(0, 1, dot(i.uv, i.uv));
                return c;
            }
            ENDCG
        }
    }
}
