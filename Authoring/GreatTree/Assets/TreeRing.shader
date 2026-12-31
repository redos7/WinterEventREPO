// Light of the great tree that runs over the whole yard: a breath of light under the wave that runs outwards over the snow (its dust and sparks are TreeSpark's), and a wash that lies on everything for as long as the
// show goes. A box is drawn round the yard; the place behind each of its pixels is found from the depth. Multiplied, so that snow takes much of it; and a
// breath added, so that dark ice and boards show it too.
Shader "StarlightCabaret/TreeRing"
{
    Properties { _Foot("Foot", Vector) = (0, 0, 0, 6) _Ring("Age, strength, waves, metres a second", Vector) = (-1, 0, 3, 24) _RingHue("Ring's colour", Color) = (1, .56, .17, 1) _Wash("Wash", Color) = (0, 0, 0, 0) _Reach("Reach of the wash", Float) = 40 }
    CGINCLUDE
        #include "GreatTree.cginc"
        float4 _Foot, _Ring, _RingHue, _Wash; float _Reach; UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        struct V { float4 p : SV_POSITION; float4 s : TEXCOORD0; float3 ray : TEXCOORD1; };
        V vert(float4 v : POSITION) { V o; float3 w = mul(unity_ObjectToWorld, v).xyz; o.p = UnityWorldToClipPos(w); o.s = ComputeScreenPos(o.p); o.ray = w - _WorldSpaceCameraPos; return o; }
        // rgb the light there, a how much of it is the ring's own line
        float4 light(V i)
        {
            float2 uv = i.s.xy / i.s.w; float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv); float3 forward = -UNITY_MATRIX_V[2].xyz, w = _WorldSpaceCameraPos + i.ray * (LinearEyeDepth(raw) / dot(i.ray, forward)), d = w - _Foot.xyz; float r = length(d.xz); if (r > 64 || d.y > 24 || d.y < -5) return 0;
            float low = saturate(1 - max(0, d.y - .6) * .34), bough = radius_(saturate(d.y / TREE_TALL)) + .3, own = d.y > 1.35 ? smoothstep(bough - .1, bough + .6, r) : 1; float3 n = normalize(cross(ddy(w), ddx(w))); if (dot(n, _WorldSpaceCameraPos - w) < 0) n = -n; float3 to = normalize(float3(-d.x, 9 - d.y, -d.z)); float facing = .45 + .65 * saturate(dot(n, to));
            // Under the wave's dust and sparks only a breath of light, wide and ragged, that slows down on its way and is gone by thirty metres.
            float breath = 0; { float age = _Ring.x, at = 31 * (1 - exp(-max(age, 0) / 2.6)), g_ = atan2(d.z, d.x), x = (at - r) + 1.5 * sin(g_ * 3 + 1.1) + 1.1 * sin(g_ * 7 + age * .6) + 2.4 * (n2(w.xz * .55) - .5); breath = smoothstep(.34, .72, ring2(g_ / TAU + .012 * sin(r * .9), r * .22 - age * .15, 34)) * (x > 0 ? exp(-x * .40) : exp(x * .55)) * exp(-r * r / 330) * saturate(1.25 - age * .19) * step(0, age); }
            float3 c = _RingHue.rgb * (breath * low * _Ring.y) + _Wash.rgb * (facing / (1 + r * r / (_Reach * _Reach) * 2.4)); return float4(c * own, 0);
        }
    ENDCG
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-89" "IgnoreProjector" = "True" }
        ZTest Always ZWrite Off Cull Front
        Pass { Blend DstColor One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            fixed4 frag(V i) : SV_Target { return fixed4(saturate(light(i).rgb * 2.2), 1); }
            ENDCG }
        Pass { Blend One OneMinusSrcColor
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            fixed4 frag(V i) : SV_Target { float4 l = light(i); return fixed4(saturate(l.rgb * .055), 1); }
            ENDCG }
    }
}
