Shader "NTO/LaserRibbon"
{
    Properties
    {
        _Core ("Core width", Range(0.06,0.45)) = 0.21
        _Glow ("Glow strength", Range(0,2)) = 0.85
        _Speed ("Flow speed", Range(0,10)) = 3.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            float _Core, _Glow, _Speed;
            float4 frag(v2f i) : SV_Target
            {
                float d = abs(2*i.uv.y - 1);
                float soft = min(0.20, max(fwidth(d), 0.045));
                float core = 1 - smoothstep(_Core-soft, _Core+soft, d);
                float body = 1 - smoothstep(_Core, 0.6, d);
                float glow = (1-d)*(1-d);
                float flow = 0.88 + 0.12*cos(6.283185*(i.uv.x*5 - _Time.y*_Speed));
                float3 tint = i.tint.rgb;
                float3 rgb = tint*(body*0.78 + glow*_Glow)*flow + core*lerp(tint,1.0,0.79);
                return float4(rgb, saturate(body*0.86 + core)) * i.tint.a;
            }
            ENDCG
        }
    }
}
