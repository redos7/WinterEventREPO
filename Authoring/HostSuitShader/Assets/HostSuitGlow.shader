// Small loose things round a suit (sparks, smoke, down): one quad each. uv.z says which: 0 a round glow, 1 a spark, 2 smoke, 3 a down feather.
Shader "StarlightCabaret/HostSuitGlow"
{
    Properties { _MainTex ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha  ZWrite Off  Cull Off  Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_FOG_COORDS(1) };
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; UNITY_TRANSFER_FOG(o, o.pos); return o; }
            float4 frag(v2f i) : SV_Target
            {
                float2 q = i.uv.xy * 2 - 1; float r = length(q), a = i.color.a; float3 tint = GammaToLinearSpace(i.color.rgb); float4 c;
                if (i.uv.z < .5) { float g = pow(saturate(1 - r), 2.2) * a; c = float4(tint * g * 1.8, 0); }
                else if (i.uv.z < 1.5) { float g = saturate((.42 - r) * 6) * a, h = pow(saturate(1 - r), 3) * a; c = float4(lerp(tint, 1, .55) * g * 2.2 + tint * h, g * .5); }
                else if (i.uv.z < 2.5) { float n = noise(q * 1.7 + i.uv.w * 9) * .65 + noise(q * 4.1 - i.uv.w * 5) * .35, g = saturate(1 - r) * smoothstep(.18, .75, n + (1 - r) * .35) * a; c = float4(tint * (ShadeSH9(half4(0, 1, 0, 1)) * .7 + .20) * g, g); }
                else { float bend = q.x + .28 * q.y * q.y - .1, w = .34 * sqrt(saturate(1 - q.y * q.y)), g = saturate((w - abs(bend)) * 9) * a; float rib = saturate(1 - abs(bend) * 14); c = float4(tint * (.75 + .35 * rib) * (ShadeSH9(half4(0, 1, 0, 1)) * .6 + .45) * g, g); }
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c.rgb, unity_FogColor.rgb * c.a); return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
