// The demon's crown of fire: single tongues that turn to the eye, and the air that glows round them. Premultiplied.
// Among the see-through things and not before them: the hall's windows are drawn there too and would paint it over.
Shader "StarlightCabaret/HostDemonFire"
{
    Properties { _Art ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha  ZWrite Off  Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Kin.cginc"
            #include "Demon.cginc"
            struct appdata { float4 vertex : POSITION; float4 what : TEXCOORD0; float4 at : TEXCOORD3; float4 move : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 at : TEXCOORD0; nointerpolation float4 what : TEXCOORD1; UNITY_FOG_COORDS(2) };
            v2f vert(appdata v)
            {
                v2f o; float3 p = v.vertex.xyz;
                if (v.move.w > 17.5)
                {
                    float3 right = normalize(mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[0].xyz)), up = normalize(mul((float3x3)unity_WorldToObject, UNITY_MATRIX_V[1].xyz));
                    p += (right * v.at.x + up * v.at.y) * v.what.y + _DFire.xyz * .35;
                }
                else DTongue(p, v.move.xyz, v.at.x, v.at.y, v.what.x, v.what.y);
                o.pos = UnityObjectToClipPos(float4(p, 1)); o.at = v.at.xy; o.what = v.what; UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            float3 Hot(float t) { return float3(smoothstep(0, .45, t) * 1.7, smoothstep(.22, 1.30, t) * .92, smoothstep(.85, 1.7, t) * .55); }
            float4 frag(v2f i) : SV_Target
            {
                float4 c;
                if (i.what.z < 44.5) { float g = saturate(1 - length(i.at)); g = g * g * (.35 + .65 * g); c = float4(float3(1, .36, .07) * g * i.what.w * _DFire2.x * (.92 + .08 * sin(_Clock * 9.1) * sin(_Clock * 5.3)), 0); }
                else
                {
                    float x = i.at.x * 1.5, v = i.at.y, seed = i.what.w, t = _Clock + seed * 3, tear = 1 + .8 * _DFire2.y;
                    x -= ((DNoise(float2(seed * 7.1 + 3, v * 1.6 - t * 1.5 + 200)) - .5) * 1.15 * tear + .16 * sin(v * 6 - t * 5 + seed * 9)) * v;
                    float w = 1.28 * pow(max(v, 1e-4), .42) * pow(saturate(1 - v), .80) * .62; w *= .80 + .62 * (DNoise(float2(x * 2.2 + seed * 5 + 9, v * 4.2 * tear - t * 3.6 + 300)) - .35);
                    float d = 1 - abs(x) / max(w, 1e-3), body = saturate(d * 3.2) * saturate(v * 9) * saturate((1 - abs(i.at.x)) * 7), heat = saturate(d) * (1.35 - .75 * v) + .22 * (1 - v);
                    c = float4(Hot(heat) * body * _DFire2.x, body * .55);
                }
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c.rgb, unity_FogColor.rgb * c.a); return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
