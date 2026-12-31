// The garlands' light on everything round the tree: the snow of the whole square, stage, logs, the tunnel's arches, the pond's ice, coats and faces.
// A drum is drawn round it; behind each of its pixels the place in the world is found from the depth, and what the picture holds there is lit by the
// side of the tree it looks at: the light moves with the pattern. It multiplies what is there, so snow takes much of it and a dark coat a little.
Shader "StarlightCabaret/TreePool"
{
    Properties { _Glow("Garlands' light", 2D) = "black" {} _Foot("Foot", Vector) = (0, 0, 0, 0) _Reach("Reach", Float) = 24 _Force("Force", Float) = 1 }
    CGINCLUDE
        #include "GreatTree.cginc"
        sampler2D _Glow; float4 _Foot, _Air; float _Reach, _Force; UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        struct V { float4 p : SV_POSITION; float4 s : TEXCOORD0; float3 ray : TEXCOORD1; };
        V vert(float4 v : POSITION) { V o; float3 w = mul(unity_ObjectToWorld, v).xyz; o.p = UnityWorldToClipPos(w); o.s = ComputeScreenPos(o.p); o.ray = w - _WorldSpaceCameraPos; return o; }
        float3 light(V i)
        {
            float2 uv = i.s.xy / i.s.w; float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv); float3 forward = -UNITY_MATRIX_V[2].xyz; float3 w = _WorldSpaceCameraPos + i.ray * (LinearEyeDepth(raw) / dot(i.ray, forward));
            float3 d = w - _Foot.xyz; float r = length(d.xz), h = d.y; if (r > _Reach || h > 9 || h < -3) return 0;
            // Not on the tree itself: its boughs have their light already.
            float bough = _Foot.w * pow(saturate(1 - (h - 1.8) / 14.2), 1.06) + .35; float own = h > 1.35 ? smoothstep(bough - .1, bough + .5, r) : 1; if (own <= 0) return 0;
            float turn = atan2(d.z, d.x) / TAU, wide = .020 + .055 * saturate(r / 10); float3 g = 0; [unroll] for (int k = -2; k <= 2; k++) g += tex2Dlod(_Glow, float4(turn + k * wide, .20 + .05 * abs(k), 0, 0)).rgb + tex2Dlod(_Glow, float4(turn + k * wide, .46, 0, 0)).rgb * .5; g /= 7.5;
            // It comes from the lit mantle, a little over the eye: what is turned to the tree takes most.
            float3 n = normalize(cross(ddy(w), ddx(w))), to = normalize(float3(-d.x, 3.6 - h * .6, -d.z)); if (dot(n, _WorldSpaceCameraPos - w) < 0) n = -n; float facing = .38 + .72 * saturate(dot(n, to));
            float gap = max(0, r - _Foot.w * .8), fall = 1 / (1 + gap * gap * .016) * smoothstep(_Reach, _Reach * .55, r); float3 l = g * .40 + _Air.rgb * .12; float grey = dot(l, float3(.3, .5, .2)); l = max(0, lerp(grey * float3(1, .82, .56), l, 1.12)); return l / (1 + .8 * grey) * (fall * facing * own * _Force);
        }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-90" "IgnoreProjector" = "True" }
        ZTest Always ZWrite Off Cull Front
        Pass { Blend DstColor One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            fixed4 frag(V i) : SV_Target { return fixed4(saturate(light(i) * 1.7), 1); }
            ENDCG }
        // (And a breath of it added, or black boards would stay black.)
        Pass { Blend One OneMinusSrcColor
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            fixed4 frag(V i) : SV_Target { return fixed4(saturate(light(i) * .05), 1); }
            ENDCG }
    }
}
