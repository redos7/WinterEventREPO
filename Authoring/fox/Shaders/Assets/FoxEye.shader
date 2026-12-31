Shader "StarlightCabaret/FoxEye"
{
    // Amber, with an upright pupil that opens in the dark and in fright. Light that falls in from where one stands comes back
    // out of the pupil, green gold, as in every animal of the night.
    Properties
    {
        _MainTex ("Coat with the eye's picture in its corner", 2D) = "white" {}
        _Eye ("Middle of the picture, and its radius, in the sheet", Vector) = (.05, .05, .05, 0)
        _Pupil ("How far open", Range(0, 1)) = .4
        _Glow ("Night fill", Range(0, 1)) = .15
        _Shine ("Comes back from the dark", Range(0, 4)) = 1
        _Shade ("Shadow of the brow", Range(0, 1)) = .5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+11" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows vertex:vert nolightmap nometa noinstancing
        sampler2D _MainTex; float4 _Eye; half _Pupil, _Glow, _Shine, _Shade;
        struct Input { float2 uv_MainTex; float3 viewDir; float3 worldNormal; float3 worldPos; float3 side; float3 up; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); v.tangent = float4(1, 0, 0, 1); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            // Polar place on the ball: a = 1 at the rim of the iris (34 degrees of the picture's 110).
            float2 p = (i.uv_MainTex - _Eye.xy) / _Eye.z * (110. / 34.); float3 view = normalize(i.viewDir), n = normalize(i.worldNormal); float facing = saturate(dot(view, n));
            // The iris lies a little behind the clear front.
            float3 bend = view - n * dot(view, n); float a = length(p); float2 q = p * (1 - .10 * facing * saturate(1 - a)); a = length(q);
            half3 c = tex2D(_MainTex, _Eye.xy + q * (34. / 110.) * _Eye.z).rgb;
            float w = lerp(.13, .66, _Pupil), h = lerp(.62, .80, _Pupil); float pupil = length(q / float2(w, h)); half hole = smoothstep(1.04, .94, pupil); half iris = smoothstep(1.02, .96, a);
            // The picture has a thin pupil painted in: round it, take the iris from farther out.
            half3 ring = tex2D(_MainTex, _Eye.xy + normalize(q + 1e-4) * max(a, .58) * (34. / 110.) * _Eye.z).rgb; c = lerp(c, ring, iris * smoothstep(1.7, .9, length(q / float2(.22, .5)))); c = lerp(c, half3(.004, .003, .003), hole);
            half lidshade = 1 - _Shade * smoothstep(-.1, 1.1, q.y); c *= lidshade; o.Albedo = c; o.Metallic = 0; o.Smoothness = .93;
            // Two lights that are always in an eye, one large and soft from the sky, one small.
            float3 r = reflect(-view, n); half sky = smoothstep(.55, .95, r.y) * .10; half spark = smoothstep(.988, .996, dot(r, normalize(float3(.35, .62, .35) + view * .9)));
            half back = pow(facing, 5) * hole; o.Emission = c * _Glow + sky * half3(.55, .65, .85) * iris + spark * .55 + half3(.62, .95, .30) * back * .30 * _Shine + ring * iris * (1 - hole) * .10 * _Shine;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
