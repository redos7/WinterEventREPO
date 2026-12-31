Shader "StarlightCabaret/ShowCard"
{
    // A folded card. Vertex colour: r 0 the back leaf, 1 the cover; g 0 outside, 1 inside, .5 the paper's edge. The cover turns
    // about the fold and bends as it goes (_Flex: the free edge lags behind); the whole card sags a little in the hand (_Sag).
    // Foil (mask a sheet of its own) is stamped into the paper: smooth, golden, catching every light as the card is tilted.
    Properties
    {
        _MainTex ("The picture (cover outside)", 2D) = "white" {}
        _Inside ("The inside, both pages side by side", 2D) = "white" {}
        _Back ("The back", 2D) = "white" {}
        _Foil ("Foil: r cover, g inside, b back", 2D) = "black" {}
        _Grain ("Paper grain, normal", 2D) = "bump" {}
        _Open ("0 closed .. 1 open", Range(0, 1)) = 0
        _Flex ("Bend of the moving leaf, radians at its edge", Float) = 0
        _Sag ("Bend of the whole card", Float) = 0
        _Gold ("Colour of the foil", Color) = (1, .72, .30, 1)
        _Glow ("Read by its own light", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        CGPROGRAM
        #pragma target 3.5
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert nolightmap nometa
        #include "Show.cginc"
        sampler2D _MainTex, _Inside, _Back, _Foil, _Grain; float _Open, _Flex, _Sag; half4 _Gold; half _Glow;
        struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3; fixed4 color : COLOR; };
        struct Input { float2 page; float2 leaf; float3 viewDir; float3 worldPos; float3 worldNormal; INTERNAL_DATA };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); float u = v.texcoord.x, leaf = v.color.r, x = v.vertex.x, w = x / max(u, 1e-4);
            // The leaf is a strip that turns by an angle growing along it: closed form of the arc keeps its length.
            float a0 = leaf * _Open * 2.95, bend = leaf * _Flex + (1 - 2 * leaf) * -_Sag; float a = a0 + bend * u, k = abs(bend) < 1e-3 ? 1e-3 : bend; float2 p = u < 1e-4 ? 0 : float2(sin(a0 + k * u) - sin(a0), cos(a0) - cos(a0 + k * u)) * w / k;
            // Closed the cover lies towards the reader (-z); it swings up through -z and over to the left.
            float2 out_ = float2(sin(a), cos(a)); float z = v.vertex.z; v.vertex.xz = float2(p.x, -p.y) + out_ * (z + (leaf > .5 ? -.0006 : .0006)); float2 n = v.normal.xz; v.normal = normalize(float3(cos(a) * n.x + out_.x * n.y, v.normal.y, -sin(a) * n.x + out_.y * n.y));
            v.tangent = float4(float3(cos(a), 0, -sin(a)) * ((leaf > .5) == (v.color.g < .5) ? 1 : -1), -1); o.page = v.texcoord.xy; o.leaf = v.color.rg;
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 p = i.page; bool cover = i.leaf.x > .5, inside = i.leaf.y > .75, edge = i.leaf.y > .25 && !inside; half4 c; half foil = 0;
            if (edge) c = half4(.86, .80, .68, 1);
            else if (inside) { float2 q = float2(cover ? .5 - p.x * .5 : .5 + p.x * .5, p.y); c = tex2D(_Inside, q); foil = tex2D(_Foil, q).g; }
            else if (cover) { c = tex2D(_MainTex, p); foil = tex2D(_Foil, p).r; }
            else { float2 q = float2(1 - p.x, p.y); c = tex2D(_Back, q); foil = tex2D(_Foil, q).b; }
            half2 grain = (tex2D(_Grain, p * float2(3, 2.1)).rg * 2 - 1) * (edge ? 0 : .22); float2 d = 1.0 / float2(1024, 720); half3 n = half3(grain, 1);
            if (!edge) { float2 q = inside ? float2(cover ? .5 - p.x * .5 : .5 + p.x * .5, p.y) : cover ? p : float2(1 - p.x, p.y); half3 m = inside ? half3(0, 1, 0) : cover ? half3(1, 0, 0) : half3(0, 0, 1); n.x += (dot(tex2D(_Foil, q - float2(d.x, 0)).rgb, m) - dot(tex2D(_Foil, q + float2(d.x, 0)).rgb, m)) * .55; n.y += (dot(tex2D(_Foil, q - float2(0, d.y)).rgb, m) - dot(tex2D(_Foil, q + float2(0, d.y)).rgb, m)) * .55; }
            foil = smoothstep(.35, .65, foil); o.Normal = normalize(n); half fold = edge ? 1 : .62 + .38 * smoothstep(0, .045, p.x);
            // The foil's own play: a band of light that runs over it with the slightest tilt.
            half3 wn = WorldNormalVector(i, o.Normal), v = normalize(_WorldSpaceCameraPos - i.worldPos); half band = pow(saturate(.5 + .5 * sin(dot(reflect(-v, wn), float3(3.1, 7.3, 2.2)) * 3 + p.x * 5 + p.y * 3)), 7);
            o.Albedo = lerp(c.rgb * fold, _Gold.rgb, foil); o.Metallic = foil * .92; o.Smoothness = lerp(inside ? .18 : edge ? .1 : .46, .80, foil); o.Occlusion = fold; o.Emission = c.rgb * _Glow * (1 - foil) * fold + foil * _Gold.rgb * (band * .55 + .06 + .25 * _Glow); o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
