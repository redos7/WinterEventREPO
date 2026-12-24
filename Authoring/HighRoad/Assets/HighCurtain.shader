// Curtains of light beside the road, under its sides and far about it: folds that wander, rays that stand and go out.
// uv.x 0..1 away from the root, uv.y metres along; uv2.x how much of it there is here (nothing at its ends), uv2.y how far along the road.
Shader "StarlightCabaret/HighCurtain"
{
    Properties{_Lift("Lift",Range(0,1))=0 _Show("Show",Range(0,1))=1 _Shake("Shake",Range(0,1))=0 _Flare("Flare",Range(0,1))=0 _Reach("Reach",Float)=999 _Big("Big",Range(0,1))=0}
    SubShader
    {
        Tags{"Queue"="Transparent+10" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Reach,_Lift,_Show,_Shake,_Flare,_Big;
            struct v2f{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 n:TEXCOORD2;};
            v2f vert(appdata_full v)
            {
                v2f o;float3 p=v.vertex.xyz;float s=v.texcoord1.y,h=v.texcoord.x,t=_Time.y;
                float loose=smoothstep(0,1,saturate(_Lift*1.7-.7*smoothstep(0,40,s)))*(1-smoothstep(4,46,s))*(1-_Big);
                p.y+=loose*(12+sin(s*.3+t*.4)*1.2);p+=fold(s,t)*loose*1.6;
                p+=fold(v.texcoord.y*lerp(3.1,.55,_Big),t*lerp(1.1,.55,_Big))*h*lerp(.16,2.6,_Big);
                p.y+=_Shake*(1-smoothstep(20,70,s))*.45*sin(s*1.3-t*5)*(.4+.6*_Lift);
                o.world=mul(unity_ObjectToWorld,float4(p,1)).xyz;o.n=v.normal;
                float gone=lerp(1,.45+.55*_Shake,loose)*lerp(1-smoothstep(_Reach*.55,_Reach,s),1,_Big);
                o.uv=float4(v.texcoord.xy,v.texcoord1.x*gone,0);o.pos=mul(UNITY_MATRIX_VP,float4(o.world,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y,s=i.uv.y,h=i.uv.x,z=lerp(1,.21,_Big);
                float bend=noise(float2(s*.35*z+t*.05,t*.07))*2.2;
                float ray=fbm2(float2(s*2.6*z+bend,t*.13)),fine=noise(float2(s*9*z+bend*3,t*.22+h*.5));
                float tall=.30+.70*smoothstep(.28,.74,noise(float2(s*.22*z-t*.035,3.3)));
                float body=smoothstep(.22,.85,ray)*(.60+.40*fine);
                // Bright at its hem, long and thin above; the top never ends in a line.
                float foot=smoothstep(0,.05,h)*(exp(-h/tall*3.4)+.16*exp(-h/tall*1.2))*(1-smoothstep(.55,1,h));
                float skirt=.50*exp(-pow((h-.045)*17,2));
                float3 e=_WorldSpaceCameraPos-i.world;float far=length(e);
                float near=saturate((far-lerp(.5,4,_Big))/lerp(1.6,9,_Big));
                // Where a fold is seen along itself there is more light in the way.
                float turn=abs(dot(e/far,normalize(i.n))),edge=lerp(1/(.42+.58*turn),smoothstep(.02,.42,turn)*(1.30-.30*turn),_Big);
                float3 c=aurora(s*lerp(1,.35,_Big),t,h*1.35)*(foot*(.22+1.40*body)+skirt*(.30+.70*body));
                return float4(c*_Show*i.uv.z*near*edge*(1+.6*_Flare)*lerp(.38,.36,_Big),0);
            }
            ENDCG
        }
    }
}
