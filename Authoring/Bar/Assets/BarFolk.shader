// Who stands behind the bar's doors, for their frosted glass: out of the depth of a picture of the guests (drawn by their own materials, with every hole in their lace: BarLook.Folk) comes, point by point,
// that somebody is there (x) and how deep in the picture (y, weighed with x, so that the small copies keep the true mean of it). The doors' panes look it up at their own place (Bar.cginc, `folk`).
Shader "StarlightCabaret/BarFolk"
{
    Properties { _MainTex("Depth", 2D) = "black" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _FolkDepth;      // x, y: how a point's depth becomes metres (1 / (x * depth + y)); z: the depth of nothing
            struct F { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            F vert(float4 v : POSITION, float2 uv : TEXCOORD0) { F o; o.pos = UnityObjectToClipPos(v); o.uv = uv; return o; }
            float4 frag(F i) : SV_Target { float d = tex2Dlod(_MainTex, float4(i.uv, 0, 0)).r; float there = abs(d - _FolkDepth.z) > 1e-6; return float4(there, there / max(_FolkDepth.x * d + _FolkDepth.y, 1e-4), 0, 1); }
            ENDCG
        }
    }
    FallBack Off
}
