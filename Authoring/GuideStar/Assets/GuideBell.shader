Shader "StarlightCabaret/GuideBell"
{
    // The small hand bell of a call: brass with a band of engraved stars, a turned handle, a red ribbon; one mesh, one draw.
    // Vertex colour: paint; a: 0 stays, 1 the clapper. uv2: metal, smoothness, what it is (1 brass wall, 2 wood, 3 ribbon), how loose it hangs.
    Properties { _MainTex ("Paint", 2D) = "white" {} _Clap ("Clapper", Float) = 0 _Sway ("Ribbon", Vector) = (0, 0, 0, 0) _Warm ("Light in it", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "DisableBatching" = "True" }
        Cull Off
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard vertex:vert addshadow fullforwardshadows
        float _Clap, _Warm; float4 _Sway;
        struct Input { float2 uv_MainTex; float4 paint : COLOR; float4 how; float3 local; float3 viewDir; float side : VFACE; };
        sampler2D _MainTex;
        float hash2(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
        float noise2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash2(i), hash2(i + float2(1, 0)), f.x), lerp(hash2(i + float2(0, 1)), hash2(i + 1), f.x), f.y); }
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); o.local = v.vertex.xyz; o.how = v.texcoord1;
            if (v.color.a > .5) { float c = cos(_Clap), s = sin(_Clap); float3 p = v.vertex.xyz - float3(0, .078, 0); v.vertex.xyz = float3(c * p.x - s * p.y, s * p.x + c * p.y, p.z) + float3(0, .078, 0); v.normal = float3(c * v.normal.x - s * v.normal.y, s * v.normal.x + c * v.normal.y, v.normal.z); }
            float loose = v.texcoord1.w; v.vertex.xyz += _Sway.xyz * loose * loose;
        }
        float star(float2 p) { float a = atan2(p.y, p.x), k = 6.28318 / 5; a = abs(frac(a / k + .5) - .5) * k; return length(p) * (cos(a) + 1.35 * sin(a)); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            // Brass has only what it mirrors, and a dim hall gives it nothing: so it keeps a warm sheen of its own, most at its edges, and lights up at every blow.
            float3 n = float3(0, 0, i.side < 0 ? -1 : 1); float edge = pow(1 - saturate(dot(normalize(i.viewDir), n)), 2); half3 c = i.paint.rgb; float metal = i.how.x, smooth_ = i.how.y, kind = i.how.z; float ang = atan2(i.local.z, i.local.x);
            if (kind > .5 && kind < 1.5)
            {
                // The band: eight stars between two cut lines, dark where the tool went; a little tarnish lives in it.
                float u = frac(ang / 6.28318 * 8) - .5, h = i.local.y; float s = star(float2(u * .0308, h - .128) / .0118), cut = smoothstep(1.12, .92, s) * smoothstep(.28, .45, s), lines = smoothstep(.0012, .0005, abs(abs(h - .128) - .0165)); float dark = saturate(cut * .8 + lines);
                float tarnish = noise2(float2(ang * 6, h * 90)) * .5 + noise2(float2(ang * 21, h * 260)) * .5; c *= lerp(1, .30, dark) * (.80 + .28 * tarnish); smooth_ *= lerp(1, .55, dark) * (.86 + .2 * tarnish); o.Emission = half3(.30, .135, .028) * lerp(1, .35, dark) * (.30 + 1.15 * edge + .35 * _Warm) + _Warm * half3(1, .46, .10) * (dark * .6 + (i.side < 0 ? .9 : .05));
            }
            else if (kind > 1.5 && kind < 2.5) { float g = noise2(float2(ang * 3, i.local.y * 34)) * .6 + noise2(float2(ang * 16, i.local.y * 60)) * .4; c *= .72 + .5 * g; o.Emission = c * (.06 + .12 * edge); }
            else if (kind > 2.5) { c *= .88 + .24 * noise2(i.uv_MainTex * float2(4, 60)); o.Emission = c * (.10 + .16 * edge); }
            else o.Emission = metal > .5 ? half3(.30, .135, .028) * (.30 + 1.15 * edge) : c * .08;
            o.Albedo = c; o.Metallic = metal; o.Smoothness = smooth_; o.Normal = n; o.Alpha = 1;
        }
        ENDCG
    }
}
