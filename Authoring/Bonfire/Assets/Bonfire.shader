Shader "StarlightCabaret/Bonfire"
{
    Properties
    {
        _MainTex ("Albedo and smoothness", 2D) = "white" {}
        _Relief ("Tangent normal XY, occlusion, heat", 2D) = "gray" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        [HDR] _EmissionColor ("Ember heat", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 250
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow
        sampler2D _MainTex, _Relief;
        half _Metallic;
        half4 _EmissionColor;
        struct Input { float2 uv_MainTex; };
        void surf (Input i, inout SurfaceOutputStandard o)
        {
            half4 base = tex2D(_MainTex, i.uv_MainTex);
            half4 relief = tex2D(_Relief, i.uv_MainTex);
            half2 xy = relief.rg * 2 - 1;
            o.Normal = half3(xy, sqrt(saturate(1 - dot(xy,xy))));
            o.Albedo = base.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = base.a;
            o.Occlusion = relief.b;
            half flicker = 0.85 + 0.15 * sin(4.3 * _Time.y + i.uv_MainTex.x * 12.57 + 8 * relief.a);
            o.Emission = _EmissionColor.rgb * relief.a * flicker;
        }
        ENDCG
    }
    FallBack "Standard"
}
