// One texel a light: what it shines at now. _Seats: turn, height, along its string, and in one number its kind, its string and its seed.
Shader "StarlightCabaret/TreeLevels"
{
    Properties { _Seats("Seats", 2D) = "black" {} }
    SubShader { Pass { ZTest Always ZWrite Off Cull Off
        CGPROGRAM
        #pragma vertex vert_img
        #pragma fragment frag
        #pragma target 4.0
        #include "GreatTree.cginc"
        sampler2D_float _Seats; float4 _Fat;   // z: a flash when a pattern begins or the star answers
        float4 frag(v2f_img i) : SV_Target
        {
            float4 s = tex2D(_Seats, i.uv); if (s.w < 0) return 0;
            Bulb b; b.turn = s.x; b.high = s.y; b.along = s.z; b.seed = frac(s.w); float whole = floor(s.w); b.kind = (int)floor(whole / 16); b.thread = whole - 16 * b.kind;
            float3 c = 0; if (_Show.z < 1) c = pattern((int)_Show.x, b, _Age.x, _Paint);
            // The next one does not cut in: it comes light by light, from below upwards.
            float come = smoothstep(0, .45, _Show.z * 1.45 - b.high * .72 - b.seed * .28);
            if (_Show.z > 0) c = lerp(c, pattern((int)_Show.y, b, _Age.y, _Paint2), come);
            c *= 1 + _Fat.z * .45; if (b.kind < LANTERN) c *= lerp(1, .58, smoothstep(.52, .95, b.high));   // (above they hang closer)
            float lit = smoothstep(b.high - _Climb.y, b.high, _Climb.x * (1 + _Climb.y));
            // Where the light has just arrived it stands brighter for a moment.
            float edge = _Climb.x < 1 ? hump(_Climb.x - b.high - .02, .07) : 0; if (b.kind == NET) edge *= step(.5, b.seed);
            return float4(c * (_Show.w * lit) + WHITE * (edge * .9), 1);
        }
        ENDCG
    } }
}
