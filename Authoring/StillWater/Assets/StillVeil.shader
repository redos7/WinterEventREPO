// The water over the eyes while the world turns over: it closes from the edges and opens from the middle. No flashes.
Shader "StarlightCabaret/StillVeil"
{
    Properties{_Amount("Amount",Range(0,1))=0 _Warm("Warm",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Overlay" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Amount,_Warm;
            struct v2f{float4 pos:SV_POSITION;float2 p:TEXCOORD0;};
            v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.p=v.vertex.xy*2;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float4 frag(v2f i):SV_Target
            {
                float2 p=i.p;float t=_Time.y;
                float r=length(p)+.10*(noise(p*3+t*.5)-.5);
                float edge=lerp(1.75,-.55,_Amount);
                float a=smoothstep(edge,edge+.55,r);
                float3 c=lerp(float3(.006,.020,.038),float3(.02,.055,.085),noise(p*2+float2(0,-t*.35)));
                float soft=noise(p*1.4+t*.12)*.5+.5;
                c+=_Warm*float3(.30,.155,.045)*exp(-dot(p,p)*1.5)*soft;
                return float4(c,saturate(a));
            }
            ENDCG
        }
    }
}
