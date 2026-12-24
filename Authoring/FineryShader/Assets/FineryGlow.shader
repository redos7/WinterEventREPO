Shader "StarlightCabaret/FineryGlow"
{
    Properties { _MainTex ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha  ZWrite Off  Cull Off  Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; o.color = v.color; UNITY_TRANSFER_FOG(o, o.pos); return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                // Covers a little of what is under it: gold is to be seen on snow too.
                float a = i.color.a * tex2D(_MainTex, i.uv).r; float4 c = float4(i.color.rgb * a * 2.0, saturate(a * 1.1));
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c.rgb, unity_FogColor.rgb * c.a); return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
