// A beam of a projector in dusty air. Both sides of a cone; brightest where one looks along more of it.
Shader "StarlightCabaret/SilentBeam"
{
    Properties { _Color ("Light", Color) = (1,.97,.88,1) _Show ("How much of it", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+60" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            fixed4 _Color; float _Show;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 n : TEXCOORD2; };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz; o.n = UnityObjectToWorldNormal(v.normal); return o;
            }
            float Hash (float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float Cloud (float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + 1), f.x), f.y); }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 eye = normalize(_WorldSpaceCameraPos - i.world);
                float facing = abs(dot(normalize(i.n), eye));
                float along = i.uv.y; // 0 at the lens, 1 on the floor
                float dust = .72 + .28 * Cloud(float2(i.uv.x * 26, _Time.y * .11)) + .18 * Cloud(i.world.xz * 5 + i.world.y * 3 - _Time.y * .13);
                float near = saturate((distance(_WorldSpaceCameraPos, i.world) - .25) / .9);
                float k = pow(facing, 1.7) * lerp(.55, .16, along) * saturate(along * 14) * saturate((1 - along) * 5) * dust * near;
                return fixed4(_Color.rgb * k * _Show, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
