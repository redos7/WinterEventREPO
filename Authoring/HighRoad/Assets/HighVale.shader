// What lies about the estate when it is seen from above: ranges behind ranges, and a sea of cloud in the valleys between them.
// colour.a: how much of it is there. uv2.x 0: a range (its colour is its own), 1: the haze at the foot of the sky, 2 and up: the sea, layer by layer.
Shader "StarlightCabaret/HighVale"
{
    Properties{_Show("Show",Range(0,1))=1 _Flare("Flare",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Geometry-900" "RenderType"="Transparent"}
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Flare;
            struct a2v{float4 vertex:POSITION;float4 color:COLOR;float2 uv2:TEXCOORD1;};
            struct v2f{float4 pos:SV_POSITION;float4 color:COLOR;float3 p:TEXCOORD0;float3 w:TEXCOORD1;float kind:TEXCOORD2;};
            float heap(float2 p){return fbm(p*.030+float2(_Time.y*.005,_Time.y*.003));}
            v2f vert(a2v v)
            {
                v2f o;float3 p=v.vertex.xyz;o.kind=v.uv2.x;
                if(o.kind>1.5)p.y+=(heap(p.xz)-.5)*13*saturate((length(p.xz)-86)/60)+(o.kind-2)*1.5;
                if(o.kind>1.5)p.y=max(p.y,.9+.4*(o.kind-2)); // (the estate's own ground ends in a square: never under it)
                o.p=p;o.w=mul(unity_ObjectToWorld,float4(p,1)).xyz;o.color=v.color;o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float a=i.color.a*_Show;float3 c=i.color.rgb;
                [branch]if(i.kind>1.5)
                {
                    float2 p=i.p.xz;float far=distance(i.w,_WorldSpaceCameraPos),h=heap(p),g=heap(p+float2(-2.5,10)),fine=fbm2(p*.13-t*.010);
                    float lit=saturate(.44+(h-g)*3.4+(fine-.5)*.26);
                    c=lerp(float3(.075,.100,.200),float3(.42,.50,.70),lit*lit*(.5+.8*h));
                    c+=aurora(p.x*.35+p.y*.2,t,.25)*(.045+.05*_Flare)*(.4+h);
                    // A path of moonlight over it.
                    float2 e=normalize(i.w.xz-_WorldSpaceCameraPos.xz);c+=float3(.42,.52,.72)*pow(saturate(e.y),14)*lit*.40;
                    float mist=1-exp(-pow(far/265,2));c=lerp(c,Haze,mist*.92);
                    a*=i.kind<2.5?max(smoothstep(.30,.55,h),smoothstep(75,85,length(p))):smoothstep(.40+.075*(i.kind-2),.70+.05*(i.kind-2),h+.12*(fine-.5));
                }
                return float4(c*a,a);
            }
            ENDCG
        }
    }
}
