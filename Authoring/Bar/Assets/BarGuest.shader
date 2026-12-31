// A guest whose own material cannot say of itself what it looks like (it has no pass for a deferred picture): his colour, his picture and what shines of itself, written as every other material writes it.
// Everybody else is drawn by his own material (BarLook.Guest). For the mirror behind the bottles and for the doors' frosted glass.
Shader "StarlightCabaret/BarGuest"
{
    Properties { _MainTex("Skin", 2D) = "white" {} _Color("Colour", Color) = (1, 1, 1, 1) _Glow("What shines of itself", Color) = (0, 0, 0, 0) _Cut("Cut away below", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST, _Color, _Glow; float _Cut;
            struct V { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            F vert(V v) { F o; o.pos = UnityWorldToClipPos(mul(unity_ObjectToWorld, v.vertex).xyz); o.n = UnityObjectToWorldNormal(v.normal); o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw; return o; }
            void frag(F i, out half4 skin : SV_Target0, out half4 spec : SV_Target1, out half4 turn : SV_Target2, out half4 light : SV_Target3)
            {
                float4 c = tex2D(_MainTex, i.uv) * _Color; if (_Cut > 0) clip(c.a - _Cut); skin = half4(c.rgb, 1); spec = 0; turn = half4(normalize(i.n) * .5 + .5, 1); light = half4(exp2(-_Glow.rgb), 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
