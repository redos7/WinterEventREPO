// A painted flat: gives its own colours whatever the light is, and takes a little of the lamps. Seen from both sides.
Shader "StarlightCabaret/SilentFlat"
{
    Properties { _MainTex ("Paint", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _Cutoff ("Edge", Range(0,1)) = .5 _Own ("Of its own", Range(0,2)) = .62 _Takes ("Of the light on it", Range(0,1)) = .5 }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff noforwardadd nolightmap nodynlightmap nometa
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color; half _Own, _Takes;
        struct Input { float2 uv_MainTex; };
        void surf (Input i, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, i.uv_MainTex) * _Color;
            o.Albedo = c.rgb * _Takes; o.Emission = c.rgb * _Own; o.Alpha = c.a; o.Smoothness = 0; o.Metallic = _Takes > 0 ? 0 : 1; // (nothing taken: not even a shine)
        }
        ENDCG
    }
    Fallback Off
}
