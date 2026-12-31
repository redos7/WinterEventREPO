Shader "StarlightCabaret/SkyLantern"
{
    // The paper of a sky lantern. The mesh carries three shapes of it (limp and half full from a cloth simulation: a, b; full:
    // the vertex itself); warm air fills it from the crown down. The fire inside shines through: by distance, by how the paper
    // stands to it, by the paper's own thickness, fibres and ink, and brightest where one looks straight through at the flame.
    Properties
    {
        _MainTex ("Paper: r thickness, g red ink, b gold ink", 2D) = "gray" {}
        _Relief ("Normal xy, b crease shade", 2D) = "bump" {}
        _Tint ("Colour of the paper", Color) = (1, .93, .80, 1)
        _Fill ("0 limp .. 1 full", Range(0, 1.1)) = 1
        _Fire ("The flame in the lantern's own space (xyz), strength (w)", Vector) = (0, .06, 0, 1)
        _T ("Room clock", Float) = 0
        _Seed ("Its own chance", Float) = 0
        _Flutter ("How much the air plucks at it", Float) = 1
        _Least ("Seen through fog at least by", Range(0, 1)) = .1
        _Soot ("Scorched at the mouth", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        Cull Off
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Paper vertex:vert finalcolor:air fullforwardshadows addshadow nofog nolightmap nometa noinstancing
        #pragma multi_compile_fog
        #include "Show.cginc"
        sampler2D _MainTex, _Relief; half4 _Tint; float _Fill, _T, _Seed, _Flutter, _Least, _Soot; float4 _Fire;
        struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3; fixed4 color : COLOR; };
        struct Input { float2 uv_MainTex; float3 own; float3 out_; float4 stand; float side : VFACE; };
        struct Leaf { fixed3 Albedo; fixed3 Normal; half3 Emission; half3 Through; half Alpha; };

        float3 unpack_dir(float q) { float x = floor(q / 4096), y = q - x * 4096; float2 p = float2(x, y) / 4095 * 2 - 1; float3 n = float3(p, 1 - abs(p.x) - abs(p.y)); if (n.z < 0) n.xy = (1 - abs(n.yx)) * (n.xy >= 0 ? 1 : -1); return normalize(n); }
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); float up = v.color.r, gore = v.color.g;
            // The crown fills first; each place comes round on its own beat, with a little snap at the end.
            float f = saturate(_Fill * 1.7 - (1 - up) * .55 - .10 * v.color.b * (1 - _Fill)); f = f * f * (3 - 2 * f); float snap = sin(saturate(f) * 3.1416) * .5;
            float3 limp = v.texcoord1.xyz, half_ = v.texcoord2.xyz, full = v.vertex.xyz;
            float3 at = lerp(lerp(limp, half_, f), lerp(half_, full, f), f), n = normalize(lerp(lerp(unpack_dir(v.texcoord1.w), unpack_dir(v.texcoord2.w), f), lerp(unpack_dir(v.texcoord2.w), v.normal, f), f));
            // It breathes: loose cloth is plucked in waves, a taut one only swells and sinks a little between its ribs.
            float loose = (1 - f) * .75 + .25, free = smoothstep(0, .12, up), t = _T + _Seed * 37;
            float wave = sin(t * 3.1 + up * 7 + v.color.b * 9) * .6 + sin(t * 5.3 + at.x * 21 + at.z * 17) * .4;
            at += n * free * gore * wave * _Flutter * (.0075 * loose + .010 * snap); at += n * free * gore * .004 * sin(t * 1.4 + up * 3) * f;
            v.vertex.xyz = at; v.normal = n; v.tangent = float4(normalize(cross(n, float3(0, 1, .001))), -1);
            o.own = at; o.out_ = n; o.stand = float4(up, gore, 1 - f, length(mul(unity_ObjectToWorld, float4(at, 1)).xyz - _WorldSpaceCameraPos));
        }
        half4 LightingPaper(Leaf s, half3 dir, half atten)
        {
            half d = dot(s.Normal, dir); half3 on = s.Albedo * saturate(d * .8 + .2), through = s.Through * saturate(-d * .7 + .3) * .55; return half4((on + through) * _LightColor0.rgb * atten, 1);
        }
        void surf(Input i, inout Leaf o)
        {
            half4 sheet = tex2D(_MainTex, i.uv_MainTex), rel = tex2D(_Relief, i.uv_MainTex); float up = i.stand.x, gore = i.stand.y, loose = i.stand.z; bool within = i.side < 0;
            half2 bend = (rel.rg * 2 - 1) * lerp(.75, 1.5, loose); o.Normal = normalize(half3(bend, 1)) * (within ? -1 : 1);
            // Seams are two layers glued; the mouth is a hem folded round the hoop.
            half seam = smoothstep(.13, .05, gore) , hem = smoothstep(.030, .022, up); half thick = saturate(sheet.r) + .85 * seam + 1.3 * hem;
            half red = sheet.g, gold = sheet.b; half3 paper = _Tint.rgb * lerp(.92, 1.04, 1 - sheet.r);
            half3 face = lerp(paper, half3(.55, .045, .040), red * .92); face = lerp(face, half3(.80, .52, .17), gold); face *= lerp(1, half3(.16, .13, .12), _Soot * smoothstep(.16, 0, up + (sheet.r - .5) * .1));
            // Light from within. `n` here is the paper's own, in the lantern's space, bent by the creases.
            float3 n = normalize(i.out_), side = normalize(float3(-n.z, 0, n.x) + 1e-4), rise = cross(side, n); n = normalize(n + side * bend.x * 1.1 + rise * bend.y * 1.1);
            float3 to = _Fire.xyz - i.own; float d2 = dot(to, to), d = sqrt(d2); half faces = saturate(dot(-n, to / d)); 
            half e = _Fire.w * (faces * .72 + .34) / (.52 + 2.1 * d2) * rel.b;
            half3 through = exp(-half3(.42, 1.18, 2.75) * (.22 + 1.25 * thick)) * lerp(1, half3(.40, .040, .028), red) * lerp(1, .10, gold) * _Tint.rgb;
            // Straight through at the flame itself.
            float3 look = normalize(i.own - mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz); float3 miss = _Fire.xyz - (i.own + look * max(dot(to, look), 0)); miss.y *= .62; half spot = exp(-dot(miss, miss) * 260) * step(0, dot(to, look)) * _Fire.w;
            half3 lit = through * e * half3(1.75, 1.22, .74) + through * spot * half3(1.8, 1.30, .74) * saturate(1.2 - thick * .5);
            if (within) lit = face * _Fire.w * half3(1, .60, .24) * (faces * .8 + .3) / (.10 + 7 * d2) * .9 + lit * .3;
            o.Albedo = face * lerp(1, rel.b, .6) * lerp(1, .38, saturate(_Fire.w)); /* what shines from within hides the moon on it */ o.Emission = lit; o.Through = through * .8; o.Alpha = 1;
        }
        void air(Input i, Leaf o, inout fixed4 c) { float a = clear_air(i.stand.w, 0), b = max(a, _Least); c.rgb = lerp(unity_FogColor.rgb, c.rgb - o.Emission, a) + o.Emission * b; }
        ENDCG
    }
}
