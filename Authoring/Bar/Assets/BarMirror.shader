// The room once more, turned over at the arched mirror behind the bottles: the same shapes and the same light, seen only through the arch. No second camera: the picture is always sharp, and it
// costs what its triangles cost. It goes into a picture of its own (BarLook.Reflect), which the arch shows (BarArch): neither the wall nor the firs outside can stand in it.
Shader "StarlightCabaret/BarMirror"
{
    Properties { _Sheet("Prints", 2D) = "gray" {} _Ferns("Frost", 2D) = "black" {} _Round("All round", 2D) = "black" {} }
    CGINCLUDE
    #include "Bar.cginc"
    struct MirF { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 paint : TEXCOORD1; float4 light : TEXCOORD2; float3 at : TEXCOORD3; float3 n : TEXCOORD4; };
    MirF vert(BarV v) { MirF o; o.at = mul(_BarIn, mul(unity_ObjectToWorld, v.vertex)).xyz; o.n = mul((float3x3)_BarIn, UnityObjectToWorldNormal(v.normal)); o.uv = v.uv; o.paint = v.paint; o.light = v.light; o.pos = turned_over(o.at); return o; }
    float3 seen(MirF i)
    {
        float3 g = through_arch(i.at); BarF b; b.pos = i.pos; b.uv = i.uv; b.paint = i.paint; b.light = i.light; b.at = i.at; b.n = i.n; b.world = 0; float3 glow, colour, n, eye = mul(_BarIn, float4(_WorldSpaceCameraPos, 1)).xyz;
        bar_face(b, float3(eye.xy, 2 * _Mirror.x - eye.z), glow, colour, n); return old_silver(glow + counted(i.at, n) * colour * .9, g);
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        // (turned over, a face's front is its back)
        Cull Front
        Pass
        {
            Tags { "LightMode" = "Deferred" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile ___ UNITY_HDR_ON
            void frag(MirF i, out half4 diffuse : SV_Target0, out half4 spec : SV_Target1, out half4 normal : SV_Target2, out half4 light : SV_Target3)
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
            float4 frag(MirF i) : SV_Target { return float4(seen(i), 1); }
            ENDCG
        }
    }
    FallBack Off
}
