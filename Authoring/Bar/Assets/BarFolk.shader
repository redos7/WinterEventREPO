// A guest behind one of the bar's doors, flat, as one would see him from here without the glass: that he is there (x), and how far from the eye (y, weighed with x, so that the small copies of the picture
// keep the true mean of it). His own shapes: costume, hat, staff, sack, and how he walks. The doors' panes look it up at their own place (Bar.cginc, `folk`; BarLook.Folk).
Shader "StarlightCabaret/BarFolk"
{
    Properties { _MainTex("Skin", 2D) = "white" {} _Cut("Cut away below", Float) = 0 }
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
            sampler2D _MainTex; float4 _MainTex_ST; float _Cut; float4x4 _FolkView; float4 _FolkFrom;
            struct V { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; };
            F vert(V v) { F o; float4 w = mul(unity_ObjectToWorld, v.vertex); o.at = w.xyz; o.pos = mul(_FolkView, float4(w.xyz, 1)); o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw; return o; }
            float4 frag(F i) : SV_Target { if (_Cut > 0) clip(tex2D(_MainTex, i.uv).a - _Cut); return float4(1, length(i.at - _FolkFrom.xyz), 0, 1); }
            ENDCG
        }
    }
    FallBack Off
}
