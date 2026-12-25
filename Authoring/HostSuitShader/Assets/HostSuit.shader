Shader "StarlightCabaret/HostSuit"
{
    Properties { _Art ("Art", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 4.0
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow nolightmap nodynlightmap nodirlightmap nometa
        #include "HostCommon.cginc"
        #include "Wings.cginc"
        #include "Gowns.cginc"
        struct appdata
        {
            float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; fixed4 color : COLOR;
            float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; float4 texcoord3 : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Input
        {
            fixed4 color : COLOR; nointerpolation float4 mat; float4 at; float3 eye; float3 spot; float3 worldNormal; float facing : VFACE; INTERNAL_DATA
        };
        void vert(inout appdata v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.spot = v.vertex.xyz;
            if (v.texcoord1.w < 9.5) Move(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            else if (v.texcoord1.w < 19.5) WingMove(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            else GownMove(v.vertex.xyz, v.normal, v.texcoord1, v.texcoord2, v.texcoord3);
            float3 t = normalize(cross(v.normal, abs(v.normal.y) < .85 ? float3(0, 1, 0) : float3(0, 0, 1)));
            v.tangent = float4(t, 1);
            o.mat = v.texcoord; o.at = v.texcoord3;
            float3 e = ObjSpaceViewDir(v.vertex), b = cross(v.normal, t);
            o.eye = float3(dot(e, t), dot(e, b), dot(e, v.normal));
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            int kind = (int)(IN.mat.z + .5); Look k;
            k.metal = IN.mat.x; k.smooth = IN.mat.y; k.ao = IN.color.a; k.rank = IN.mat.w; k.at = IN.at; k.spot = IN.spot;
            k.base = GammaToLinearSpace(IN.color.rgb); k.emit = 0; k.side = IN.facing >= 0 ? 1 : -1;
            float3 T = WorldNormalVector(IN, float3(1, 0, 0)), B = WorldNormalVector(IN, float3(0, 1, 0)), N = WorldNormalVector(IN, float3(0, 0, 1));
            float3 eye = normalize(IN.eye); k.we = normalize(T * eye.x + B * eye.y + N * eye.z); k.N = N * k.side;
            k.amb = Ambient(); k.nv = saturate(dot(k.N, k.we)); k.rim = 1 - k.nv; k.px = max(max(fwidth(IN.at.x), fwidth(IN.at.y)), 1e-4);
            k.lamp = .30 + .70 * saturate(dot(k.N, normalize(k.we + float3(.35, .75, 0)))); k.sky = Room(reflect(-k.we, k.N));
            if (kind >= 50) GownSurf(kind, k);
            else if (kind >= 30) WingSurf(kind, k);
            else if (kind == 1 || k.metal > .5) k.emit = Metal(k.base, k.sky * lerp(.35, 1, k.ao)) * k.amb * 1.30;
            else if (kind == 2)
            {
                // Velvet: deep looked at squarely, a bloom where it turns away.
                float shade = k.at.z >= .999 ? 1 : lerp(.24, 1.08, smoothstep(.04, .85, saturate(.5 + .5 * k.at.w)));
                float nap = .86 + .28 * noise(k.at.xy * float2(26, 9));
                k.emit = (k.base * (.20 + .95 * k.lamp) + lerp(k.base, 1, .16) * k.rim * k.rim * (.22 + .52 * k.lamp)) * nap * shade * lerp(.6, 1, k.ao) * k.amb * 1.65; k.base *= shade * .6;
            }
            else k.emit = 1.5 * (k.base * (.50 + 1.05 * k.lamp) + lerp(k.base, float3(.45, .52, .75), .45) * pow(k.rim, 2.2) * .38) * k.ao * k.amb + .10 * smoothstep(.55, 1.2, k.sky) * k.amb;
            o.Normal = float3(0, 0, k.side);
            o.Albedo = k.base * lerp(.55, 1, k.ao); o.Metallic = k.metal * .65; o.Smoothness = saturate(k.smooth); o.Occlusion = k.ao; o.Emission = k.emit;
        }
        ENDCG
    }
    Fallback Off
}
