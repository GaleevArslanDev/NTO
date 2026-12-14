Shader "NTO/MiningHotspot"
{
    Properties
    {
        _Tint ("Contact glow", Color) = (0.05,0.53,1,1)
        _Pulse ("Pulse speed", Range(0,30)) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            float4 _Tint;
            float _Pulse;
            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p);
                float pulse = 0.92 + 0.08*sin(_Time.y*_Pulse);
                float center = 1 - smoothstep(0.10,0.26,r);
                float glow = pow(saturate(1-r), 2.4);
                float ring = 1-smoothstep(0.0,0.055,abs(r-0.44*pulse));
                float3 rgb = _Tint.rgb*(glow*2.7 + ring*0.48)*pulse + center*float3(.88,.97,1);
                return float4(rgb,center)*_Tint.a;
            }
            ENDCG
        }
    }
}
