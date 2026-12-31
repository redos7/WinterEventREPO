// What flies about the great tree, in the air (TreeSpark.cginc).
Shader "StarlightCabaret/TreeSpark"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+7" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcColor ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "TreeSpark.cginc"
            V vert(A i) { return spark_(i); }
            fixed4 frag(V i) : SV_Target { return fixed4(saturate(burn_(i)), 1); }
            ENDCG
        }
    }
}
