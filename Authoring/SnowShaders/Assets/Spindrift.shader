// Spindrift (2.25 drifts-b): fine snow the wind lifts off a crest. A soft, faintly lit wisp for a stretched-billboard
// particle: brighter against the light, fading where it meets the ground so it never shows a hard edge.
Shader "StarlightCabaret/Spindrift"
{
    Properties
    {
        _Tint ("Tint", Color) = (.72,.80,.95,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Tint;
            struct Vertex { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR0; half3 sky:TEXCOORD1; };
            Pixel vert(Vertex v)
            {
                Pixel o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color;
                o.sky=ShadeSH9(half4(0,1,0,1));
                return o;
            }
            half4 frag(Pixel i):SV_Target
            {
                float2 d=i.uv*2-1;
                half a=saturate(1-dot(d,d)); a*=a;
                half3 c=_Tint.rgb*(i.sky*1.6+.06);
                return half4(c*i.color.rgb,a*i.color.a*_Tint.a);
            }
            ENDCG
        }
    }
}
