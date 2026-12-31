// The arched mirror behind the bottles. The room turned over and the guests in it are drawn beforehand into a picture of their own, with a depth of its own (BarLook.Reflect): what hangs a hair before a wall
// stays before it, and everybody is in his own skin, as his own material has it. Here the arch shows that picture at its own place: the room as it is, the guests in the bar's light, all of it in old silver.
Shader "StarlightCabaret/BarArch"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        CGINCLUDE
        #include "Bar.cginc"
        sampler2D _ArchSkin, _ArchTurn, _ArchLight; float4 _ArchEye, _ArchAt[9], _ArchLit[9];      // the picture; from where it was drawn (w: how many guests); where each stands, and the light there
        struct F { float4 pos : SV_POSITION; float3 at : TEXCOORD0; };
        F vert(float4 v : POSITION) { F o; float3 w = mul(unity_ObjectToWorld, v).xyz; o.at = mul(_BarIn, float4(w, 1)).xyz; o.pos = UnityWorldToClipPos(w); return o; }
        float3 seen(F i)
        {
            float2 g = i.at.xy - float2(_Mirror.y, 0); float rim = min(_Mirror.z - abs(g.x), g.y - _Mirror.w); clip(rim); if (g.y > _Mirror2.x) clip(1 - length(float2(g.x / _Mirror.z, (g.y - _Mirror2.x) / _Mirror2.y)));
            float3 eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz, old = old_silver(1, float3(rim, g)); float4 uv = float4(i.pos.xy / _ScreenParams.xy, 0, 0);
            // (Another camera than the one it was drawn for: a dim old glass.)
            if (length(eye - _ArchEye.xyz) > .5) return old * float3(.030, .024, .018);
            float3 c = -log2(max(tex2Dlod(_ArchLight, uv).rgb, .002)), skin = tex2Dlod(_ArchSkin, uv).rgb;
            // Only guests have a colour there: the room's own comes with its light in it. Whose it is: his whose middle this line of sight passes nearest.
            if (dot(skin, 1) > .002 && _ArchEye.w > .5)
            {
                float2 way = normalize(i.at.xz - eye.xz); float3 at = 0, lit = 0; float best = 1e6;
                [loop] for (int k = 0; k < 9; k++) if (k < _ArchEye.w) { float2 to = float2(_ArchAt[k].x, 2 * _Mirror.x - _ArchAt[k].z) - eye.xz; float along = dot(to, way), side = length(to - way * along) + (along < 0 ? 100 : 0); if (side < best) { best = side; at = _ArchAt[k].xyz; lit = _ArchLit[k].rgb; } }
                float3 n = normalize(mul((float3x3)_BarIn, tex2Dlod(_ArchTurn, uv).xyz * 2 - 1)); c = (c + shown(skin * (lit * (.62 + .38 * n.y) + counted(at, n)), _Show.x)) * old;
            }
            return c;
        }
        ENDCG
        Pass
        {
            Tags { "LightMode" = "Deferred" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile ___ UNITY_HDR_ON
            void frag(F i, out half4 diffuse : SV_Target0, out half4 spec : SV_Target1, out half4 normal : SV_Target2, out half4 light : SV_Target3)
            {
                float3 c = seen(i); diffuse = 0; spec = 0; normal = half4(normalize(mul(float3(0, 0, -1), (float3x3)_BarIn)) * .5 + .5, 1);
                #ifdef UNITY_HDR_ON
                light = half4(c, 1);
                #else
                light = half4(exp2(-c), 1);
                #endif
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(F i) : SV_Target { return float4(seen(i), 1); }
            ENDCG
        }
    }
    FallBack Off
}
