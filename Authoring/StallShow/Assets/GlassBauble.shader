Shader "StarlightCabaret/GlassBauble"
{
    // A tree bauble of thin blown glass, silvered inside: the hall is really mirrored in it (_Hall, a cube taken where the tree
    // stands), twice: sharp and pale on the outer skin, deep and coloured on the silver behind it, which was never quite even.
    // Painted by hand: frost, stars or the skyline of the estate, and its owner's name with the year in gold: on the ball on the
    // glass itself, on every smaller form on the lacquered plate its ribbon carries (the part of the mesh over the cap).
    // Corner colours: r the part each form paints white (roof, chest, clock face, snow), g raised gold, b warm light behind, a open to light.
    Properties
    {
        _Hall ("The hall, as seen from the tree", CUBE) = "black" {}
        _Frost ("Frost: r when it grows, g how bright", 2D) = "black" {}
        _Skyline ("The estate: g its silhouette", 2D) = "black" {}
        _Names ("Names in rows (r)", 2D) = "black" {}
        _Grid ("Names: columns, rows", Vector) = (10, 25, 0, 0)
        _Plate ("Where the name stands: middle x, y, width, height", Vector) = (0, -.084, .078, .031)
        _Hue ("Colour of the glass", Color) = (.70, .05, .09, 1)
        _Look ("Painting (0..3), name's cell (-1 none), its own chance, lamp behind", Vector) = (0, -1, 0, 1)
        _T ("Room clock", Float) = 0
        _Bright ("Strength of what is mirrored", Float) = 1.9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert nolightmap nometa
        #pragma multi_compile_instancing
        #include "Show.cginc"
        samplerCUBE _Hall; sampler2D _Frost, _Skyline, _Names; float4 _Grid, _Plate; float _T; half _Bright;
        UNITY_INSTANCING_BUFFER_START(Each)
        UNITY_DEFINE_INSTANCED_PROP(half4, _Hue)
        UNITY_DEFINE_INSTANCED_PROP(float4, _Look)
        UNITY_INSTANCING_BUFFER_END(Each)
        struct Input { float2 uv_Frost; float3 own; float3 bent; float3 worldPos; float3 worldNormal; INTERNAL_DATA fixed4 color : COLOR; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.own = v.vertex.xyz; o.bent = v.normal; }
        float star(float2 p) { float a = atan2(p.x, p.y), r = length(p), k = abs(frac(a / 6.2832 * 8 + .5) - .5) * 2; return smoothstep(.02, 0, r - .10 / (.22 + .78 * (1 - k))); }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float4 look = UNITY_ACCESS_INSTANCED_PROP(Each, _Look); half3 hue = UNITY_ACCESS_INSTANCED_PROP(Each, _Hue).rgb; float3 p = i.own, m = normalize(i.bent), n = normalize(WorldNormalVector(i, float3(0, 0, 1))), to = normalize(_WorldSpaceCameraPos - i.worldPos); float2 uv = i.uv_Frost; float seed = look.z * 17;
            // Glass blown by mouth: broad dents in the skin, finer ones in the silver.
            float2 q = float2(uv.x * 7 + seed, uv.y * 5); float3 dent = float3(noise2(q) - .5, noise2(q + 31) - .5, noise2(q + 57) - .5), fine = float3(noise2(q * 4.3) - .5, noise2(q * 4.3 + 11) - .5, noise2(q * 4.3 + 23) - .5);
            float3 skin = normalize(n + dent * .05), silver = normalize(n + dent * .14 + fine * .07); half rim = pow(1 - saturate(dot(n, to)), 3.2);
            // Where fingers have been the shine is dull and broad.
            half smear = smoothstep(.56, .74, fbm2(uv * float2(9, 6) + seed * 3)) * smoothstep(.45, .30, abs(uv.y - .42)) * .55;
            half3 outer = texCUBElod(_Hall, float4(reflect(-to, skin), smear * 3)).rgb, inner = texCUBElod(_Hall, float4(reflect(-to, silver), 1.1 + smear * 2)).rgb;
            half thin = smoothstep(.66, .80, noise2(uv * float2(13, 9) + seed)); // the silvering is worn here: one looks into the dark
            half3 glow = inner * (hue * 1.25 + .05) * lerp(1, .35, thin) * (.55 + .45 * i.color.a); half3 mirror = (glow * (1 - rim * .5) + outer * (.13 + .75 * rim) * lerp(half3(1, 1, 1), hue, .25)) * _Bright * (1 - smear * .45);
            // ---- painting
            half4 paint = 0; half3 white = half3(.90, .94, 1), gold = half3(1, .66, .22); half shine = .35, metal = 0; float2 round_ = float2(uv.x * 3, uv.y);
            if (look.x > .5 && look.x < 1.5) { half2 f = tex2D(_Frost, uv * float2(2, 1.0)).rg; half a = smoothstep(.02, .10, .74 - f.r - uv.y * .25) * smoothstep(.25, .85, f.g); paint = half4(white, a * .95); shine = .15; }
            else if (look.x > 1.5 && look.x < 2.5) { float2 g = uv * float2(9, 6.5) + seed, c = floor(g); float2 h = float2(hash2(c), hash2(c + 7.7)); half a = star((frac(g) - .5 - (h - .5) * .35) / (.55 + .65 * h.x)) * step(.38, h.y); paint = half4(gold, a); shine = .78; metal = .85; }
            else if (look.x > 2.5) { half a = tex2D(_Skyline, float2(uv.x * 1.0 + look.z, saturate((uv.y - .10) * 1.05))).g * step(.10, uv.y) * step(uv.y, .52); a = max(a, smoothstep(.115, .10, uv.y)); paint = half4(lerp(white, gold, .12), a); shine = .22; }
            paint = lerp(paint, half4(white, .97), i.color.r); if (i.color.r > .5) { shine = .30; metal = 0; }
            paint = lerp(paint, half4(gold, 1), i.color.g); if (i.color.g > .5) { shine = .80; metal = .9; }
            // Glitter strewn on wet glue along two bands.
            float band = min(abs(uv.y - .30), abs(uv.y - .66)); half strewn = smoothstep(.030, .012, band + (noise2(uv * float2(60, 9)) - .5) * .02) * (look.x < .5 ? 1 : 0) * (1 - i.color.r) * (1 - i.color.g); float2 gp = uv * float2(150, 70), gc = floor(gp); float gh = hash2(gc); float3 flake = normalize(float3(gh - .5, hash2(gc + 3.1) - .5, .45)); half flash = pow(saturate(dot(normalize(mul((float3x3)UNITY_MATRIX_V, reflect(-to, n))), flake)), 14);
            paint = lerp(paint, half4(gold * 1.05, 1), strewn * step(.40, gh)); half sparkle = strewn * flash * step(.40, gh), lit = 1;
            // The plate on the ribbon: lacquer in the glass's own colour, as dark as wine, a gold edge.
            half plate = step(0, p.y), ink = 0; if (plate > .5) { strewn = 0; sparkle = 0; lit = 0; paint = half4(lerp(hue * .13 + half3(.012, .010, .014), gold, i.color.g), 1); shine = lerp(.72, .82, i.color.g); metal = .8 * i.color.g; rim *= .4; }
            // The name in gold with a brush, on the side that looks into the hall.
            if (look.y > -.5 && m.z < -.12)
            {
                float2 c = (p.xy - _Plate.xy) / _Plate.zw + .5; if (all(c > 0) && all(c < 1)) { float cell = floor(look.y + .5), col = fmod(cell, _Grid.x), row = floor(cell / _Grid.x); float2 at = float2((col + c.x) / _Grid.x, 1 - (row + 1 - c.y) / _Grid.y); half a = smoothstep(.34, .58, tex2D(_Names, at).r) * saturate((-m.z - .12) * 4); half under = smoothstep(.10, .45, tex2Dlod(_Names, float4(at, 0, 2.2)).r); paint.rgb = lerp(paint.rgb, half3(.10, .02, .02), under * .55 * (1 - a) * saturate(paint.a + .4)); paint.a = max(paint.a, under * .35); paint = lerp(paint, half4(gold * 1.12, 1), a); shine = lerp(shine, .82, a); metal = lerp(metal, .8 - .6 * plate, a); ink = a * plate; }
            }
            half lamp = i.color.b * look.w * lit; half3 warm = half3(1.9, .92, .30) * lamp * (.86 + .14 * noise2(float2(_T * 3 + seed, seed)));
            o.Albedo = lerp(hue * .10, paint.rgb, paint.a); o.Metallic = metal * paint.a; o.Smoothness = lerp(.93, shine, paint.a); o.Normal = float3(0, 0, 1); o.Occlusion = i.color.a;
            o.Emission = mirror * (1 - paint.a * .90) * (1 - i.color.b) + warm + sparkle * half3(1, .85, .55) * 1.2 + paint.rgb * paint.a * metal * outer * .9 + rim * paint.a * outer * .25 + ink * half3(.30, .185, .055); o.Alpha = 1; // (gold leaf on the plate is read in the dark as well)
        }
        ENDCG
    }
    FallBack "Diffuse"
}
