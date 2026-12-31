// Guests in the mirror behind the bottles: whoever is near is drawn once more, turned over, straight onto the finished picture (BarLook.Twins). Their own colours, the bar's light where they stand.
Shader "StarlightCabaret/BarGuest"
{
    Properties { _MainTex("Skin", 2D) = "white" {} _Color("Colour", Color) = (1, 1, 1, 1) _Glow("What shines of itself", Color) = (0, 0, 0, 0) }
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
            #include "Bar.cginc"
            sampler2D _MainTex; float4 _MainTex_ST, _Color, _Glow, _GuestLit;
            struct V { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; float3 n : TEXCOORD2; };
            F vert(V v) { F o; o.at = mul(_BarIn, mul(unity_ObjectToWorld, v.vertex)).xyz; o.n = mul((float3x3)_BarIn, UnityObjectToWorldNormal(v.normal)); o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw; o.pos = turned_over(o.at); return o; }
            float4 frag(F i) : SV_Target
            {
                float3 skin = tex2D(_MainTex, i.uv).rgb * _Color.rgb, g = through_arch(i.at), n = normalize(i.n); float sky = .62 + .38 * n.y; return float4(old_silver(shown(skin * (_GuestLit.rgb * sky + counted(i.at, n)), _Show.x) + _Glow.rgb, g), 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
