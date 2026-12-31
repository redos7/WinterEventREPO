// The dark before the blow: while everybody counts the yard sinks, after «one» it is black for a second, and the light comes back behind the first ring
// that races outwards. Multiplies the whole picture (of whoever is outdoors); the place of each pixel is found from the depth.
Shader "StarlightCabaret/TreeDark"
{
    Properties { _Foot("Foot", Vector) = (0, 0, 0, 0) _Dark("What stays, how far the light has come, the sky's own share", Vector) = (1, 0, 1, 0) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-95" "IgnoreProjector" = "True" }
        ZTest Always ZWrite Off Cull Front Blend DstColor Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"
            float4 _Foot, _Dark; UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            struct V { float4 p : SV_POSITION; float4 s : TEXCOORD0; float3 ray : TEXCOORD1; };
            V vert(float4 v : POSITION) { V o; float3 w = mul(unity_ObjectToWorld, v).xyz; o.p = UnityWorldToClipPos(w); o.s = ComputeScreenPos(o.p); o.ray = w - _WorldSpaceCameraPos; return o; }
            fixed4 frag(V i) : SV_Target
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.s.xy / i.s.w), deep = LinearEyeDepth(raw); float3 forward = -UNITY_MATRIX_V[2].xyz, w = _WorldSpaceCameraPos + i.ray * (deep / dot(i.ray, forward)); float r = length(w.xz - _Foot.xz); bool sky = Linear01Depth(raw) > .985;
                float back = sky ? _Dark.z : _Dark.y <= 0 ? 0 : smoothstep(_Dark.y + 1.5, _Dark.y - 3.5, r); return fixed4(lerp(_Dark.x, 1, back).xxx, 1);
            }
            ENDCG
        }
    }
}
