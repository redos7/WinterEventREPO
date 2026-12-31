// Дед Мороз and Снегурочка: the shared atlas surface (HostAtlas.shader) with velvet, long fur, hair and ice of their own (Frost.cginc).
Shader "StarlightCabaret/HostFrost"
{
    Properties
    {
        _Albedo ("Albedo, holes", 2D) = "white" {}  _Bump ("Normal", 2D) = "bump" {}  _Mask ("Metal, rough, occlusion, give", 2D) = "gray" {}  _Glow ("Glow", 2D) = "black" {}
        _GlowGain ("Glow", Vector) = (1,1,1,1)  _SheenTint ("Sheen", Color) = (1,1,1,1)  _ThroughTint ("Light through", Color) = (0,0,0,1)
        _FrostGlow ("Star, glitter, flash, light", Vector) = (1,1,1,1)  _FrostTurn ("Turn", Vector) = (0,0,0,0)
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
        #include "Frost.cginc"
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input { fixed4 color : COLOR; float2 at; float3 viewDir; float3 worldNormal; float facing : VFACE; INTERNAL_DATA };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o); o.at = v.texcoord3.xy;
            float3 p = v.vertex.xyz, n = v.normal, t = v.texcoord.xyz;
            if (v.texcoord1.w > 9.5)
            {
                // The tangent goes where a neighbour along it goes.
                float3 q = p + t * .01, m = n; FrostMove(p, n, v.texcoord1, v.texcoord2, v.texcoord3); FrostMove(q, m, v.texcoord1, v.texcoord2, v.texcoord3); t = q - p;
            }
            if (_FrostChair.x > .002 && (v.texcoord1.w < 31.5 || v.texcoord1.w > 33.5 && v.texcoord1.w < 34.5)) FrostSit(p, n, abs(v.texcoord1.w - 24) < .5 || abs(v.texcoord1.w - 30) < .5 ? 1 : 0);
            t = normalize(t - n * dot(n, t) + 1e-6); v.vertex.xyz = p; v.normal = n; v.tangent = float4(t, v.texcoord.w);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.color.b * 255 + .5); float4 a = tex2D(_Albedo, IN.at); clip(a.a - (kind == 10 ? IN.color.g : .5)); float4 k = tex2D(_Mask, IN.at); float side = IN.facing >= 0 ? 1 : -1;
            float3 b = BumpAt(IN.at); b.z *= side;
            float3 N = normalize(WorldNormalVector(IN, b)); float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), G = WorldNormalVector(IN, float3(0, 0, 1));
            float3 V = normalize(T * IN.viewDir.x + B * IN.viewDir.y + G * IN.viewDir.z + N * 1e-4); if (dot(N, V) < .02) N = normalize(N + V * (.02 - dot(N, V)));
            Lit m; m.albedo = a.rgb * (IN.color.r * 1.992); m.metal = k.r; m.rough = k.g; m.ao = k.b * IN.color.a; m.give = k.a; m.glow = 0; m.seen = 0;
            float3 amb = Ambient(); float grain = 0, own = 1.25; bool hair = false;
            // The coats are lined with dark quilted silk.
            if (side < 0 && kind == 9) { m.albedo = m.albedo * .22 + float3(.012, .014, .022); m.metal = 0; m.give = .25; }
            if (kind == 11) { m.seen = FrostIce(m.albedo, m.ao, N, V, amb); m.glow = tex2D(_Glow, IN.at).rgb * _GlowGain.rgb * _FrostGlow.x; own = 0; grain = 1.4; m.rough = .05; }
            else if (kind == 8 || kind == 4) { m.seen = FrostStone(m.albedo, IN.color.g, N, V, amb); m.rough = .08; }
            else if (kind == 5) { m.seen = FrostHair(m.albedo, m.give, m.ao, N, normalize(B), V, amb); m.rough = .8; grain = .10; own = .35; hair = true; }
            else if (kind == 10 || kind == 12) { m.seen = FrostFurSeen(m.albedo, m.ao, N, V, amb); m.rough = .95; grain = .35; own = .10; hair = true; }
            else if (m.metal < .5) { m.seen = FrostVelvet(m.albedo, m.give, m.ao, N, V, amb); m.rough = max(m.rough, .84); grain = .16; }
            else { Light(m, N, V, amb, 0, 0); m.glow = 0; m.seen = max(m.seen, m.albedo * amb * (.16 + .16 * saturate(N.y * .5 + .5)) * lerp(.35, 1, m.ao)); own = m.metal; grain = 1; }
            m.seen += float3(.86, .94, 1) * (FrostGlitter(IN.at, V, N, 1150) * grain * 2.2 * amb);
            // (White under the stage's lamps: fur and hair take little of them, and most of it on the tips, or nothing of their locks is left to be seen.)
            o.Normal = b; o.Albedo = hair ? m.albedo * m.albedo * m.ao * (own > .2 ? .30 : .16) : m.albedo * lerp(.30, .55, own); o.Metallic = saturate(own * .8); o.Smoothness = 1 - m.rough; o.Occlusion = m.ao; o.Emission = m.seen + m.glow;
        }
        ENDCG
    }
    Fallback Off
}
