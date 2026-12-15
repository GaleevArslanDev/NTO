Shader "NTO/Drone Ceramic"
{
    Properties
    {
        [HDR] _EmissionColor ("Light intensity", Color) = (4,4,4,1)
        _MainTex ("Base color", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _EmissionMap ("Emission", 2D) = "black" {}
        _RoughnessMap ("Roughness", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        half4 _EmissionColor;
        sampler2D _MainTex, _BumpMap, _EmissionMap, _RoughnessMap;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.uv_MainTex;
            o.Albedo = tex2D(_MainTex, uv).rgb;
            o.Normal = UnpackNormal(tex2D(_BumpMap, uv));
            o.Emission = tex2D(_EmissionMap, uv).rgb * _EmissionColor.rgb;
            o.Smoothness = 1 - tex2D(_RoughnessMap, uv).r;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
