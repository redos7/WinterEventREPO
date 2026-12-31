// The light of every bulb as the eye sees it, all in one mesh. The game draws some 750 pixels wide, without HDR: so a small light is a crisp hot
// point of one pixel with a tight glow of two or three, never a veil; one that flashes gets a small cross like a cut stone; the glass lanterns have
// a warm breath round them and a fine glint of six points that turns as one walks past.
Shader "StarlightCabaret/TreeHalo"
{
    Properties { _Levels("Levels", 2D) = "black" {} _Power("Power", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }
        Pass
        {
            // (Nearly added: alpha takes away only a little of what is behind, so that many over each other go to their colour and not to grey.)
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "TreePoint.cginc"
            V vert(A i) { return point_(i); }
            fixed4 frag(V i) : SV_Target { float3 c = shine_(i); return fixed4(saturate(c), saturate(max(c.r, max(c.g, c.b)) * .22)); }
            ENDCG
        }
    }
}
