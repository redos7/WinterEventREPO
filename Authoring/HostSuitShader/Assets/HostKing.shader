// The king: the shared atlas surface (HostAtlas.shader) with his velvet, fur, gold and stones (King.cginc).
Shader "StarlightCabaret/HostKing"
{
    Properties
    {
        _Albedo ("Albedo, holes", 2D) = "white" {}  _Bump ("Normal", 2D) = "bump" {}  _Mask ("Metal, rough, occlusion, give", 2D) = "gray" {}  _Glow ("Glow", 2D) = "black" {}
        _GlowGain ("Glow", Vector) = (1,1,1,1)  _SheenTint ("Sheen", Color) = (1,1,1,1)  _ThroughTint ("Light through", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "HostAtlas.cginc"
        #include "Chains.cginc"
        #include "King.cginc"
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input { fixed4 color : COLOR; float2 at; float3 viewDir; float3 worldNormal; float facing : VFACE; INTERNAL_DATA };
        void Any(inout float3 p, inout float3 n, appdata v)
        {
            float k = v.texcoord1.w; if (k < 9.5) { Move(p, n, v.texcoord1, v.texcoord2, v.texcoord3); return; }
            if (k < 24.5) { if (k > 23.5) MantleMove(p, n, v.texcoord2, v.texcoord3); FurMove(p, v.texcoord3.w); return; }
            if (k < 30.5) MantleMove(p, n, v.texcoord2, v.texcoord3); else ChainMove(p, n, v.texcoord1, v.texcoord2, v.texcoord3);
        }
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); o.at = v.texcoord3.xy;
            float3 p = v.vertex.xyz, n = v.normal, t = v.texcoord.xyz;
            if (v.texcoord1.w > .5)
            {
                // The tangent goes where a neighbour along it goes.
                float3 q = p + t * .01, m = n; Any(p, n, v); Any(q, m, v); t = q - p;
            }
            t = normalize(t - n * dot(n, t) + 1e-6); v.vertex.xyz = p; v.normal = n; v.tangent = float4(t, v.texcoord.w);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.color.b * 255 + .5); float4 a = tex2D(_Albedo, IN.at); clip(a.a - (kind == 10 ? IN.color.g : .5)); float4 k = tex2D(_Mask, IN.at); float side = IN.facing >= 0 ? 1 : -1;
            float3 b = BumpAt(IN.at); b.z *= side;
            float3 N = normalize(WorldNormalVector(IN, b)); float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), G = WorldNormalVector(IN, float3(0, 0, 1));
            float3 V = normalize(T * IN.viewDir.x + B * IN.viewDir.y + G * IN.viewDir.z + N * 1e-4); if (dot(N, V) < .02) N = normalize(N + V * (.02 - dot(N, V)));
            Lit m; m.albedo = a.rgb * (IN.color.r * 1.992); m.metal = k.r; m.rough = k.g; m.ao = k.b * IN.color.a; m.give = k.a; m.glow = tex2D(_Glow, IN.at).rgb * _GlowGain.rgb; m.seen = 0;
            float3 amb = Ambient();
            // The mantle and the skirt are lined with dark silk.
            if (side < 0 && kind == 9) { float l = dot(m.albedo, float3(.3, .5, .2)); m.albedo = float3(.030, .0035, .008) + float3(.10, .008, .02) * saturate(l * 3) * (1 - m.metal); m.metal = 0; m.give = .35; m.rough = .62; }
            if (kind == 8) { m.seen = KingStone(m.albedo, IN.color.g, N, V, amb); m.metal = 1.25; m.rough = .08; m.glow = 0; }
            else if (m.metal < .5) { m.seen = KingVelvet(m.albedo, m.give, m.rough, m.ao, N, V, amb); m.rough = max(m.rough, .84); m.metal = 1.25; m.glow = 0; }
            else { Light(m, N, V, amb, 0, 0); m.glow = 0; m.seen = max(m.seen, m.albedo * amb * (.16 + .16 * saturate(N.y * .5 + .5)) * lerp(.35, 1, m.ao)); m.seen += KingGleam(m.albedo, IN.color.g, N, V) * lerp(.4, 1, m.ao) * amb; }
            o.Normal = b; o.Albedo = m.albedo * lerp(.30, .55, m.metal); o.Metallic = saturate(m.metal * .8); o.Smoothness = 1 - m.rough; o.Occlusion = m.ao; o.Emission = m.seen + m.glow;
        }
        ENDCG
    }
    Fallback Off
}
