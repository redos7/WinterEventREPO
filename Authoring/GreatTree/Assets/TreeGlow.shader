// What the bulbs throw on the needles, the snow and the ornaments round them: a sheet wound round the tree (turn across, height
// up). _Near holds, for each place, the twelve bulbs next to it and how much of each arrives: worked out once, when it is grown.
Shader "StarlightCabaret/TreeGlow"
{
    Properties { _Near("Neighbours", 2D) = "black" {} _Levels("Levels", 2D) = "black" {} }
    SubShader { Pass { ZTest Always ZWrite Off Cull Off
        CGPROGRAM
        #pragma vertex vert_img
        #pragma fragment frag
        #pragma target 4.0
        #include "GreatTree.cginc"
        Texture2D<float4> _Near; Texture2D<float4> _Levels; float4 _Near_TexelSize;
        float4 frag(v2f_img i) : SV_Target
        {
            int2 at = int2(i.uv * float2(_Near_TexelSize.z / 4, _Near_TexelSize.w / 3)); float3 sum = 0;
            [unroll] for (int y = 0; y < 3; y++) [unroll] for (int x = 0; x < 4; x++) { float4 n = _Near.Load(int3(at.x * 4 + x, at.y * 3 + y, 0)); sum += _Levels.Load(int3(n.xy, 0)).rgb * n.z; }
            return float4(sum, 1);
        }
        ENDCG
    } }
}
