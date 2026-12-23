// Curtains of light beside the road and far about it: folds that wander, rays that stand and go out. uv.x 0..1 up, uv.y metres along.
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
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;};
            v2f vert(appdata_base v)
            {
                v2f o;float3 p=v.vertex.xyz;float s=v.texcoord.y,h=v.texcoord.x,t=_Time.y;
                float loose=_Lift*(1-smoothstep(4,46,s))*(1-_Big);
                p.y+=loose*(11+sin(s*.3+t*.4)*1.2);p+=fold(s,t)*loose*1.6;
                p+=fold(s*lerp(3.1,.9,_Big),t*lerp(1.3,.7,_Big))*h*lerp(.16,1.9,_Big);
                p.y+=_Shake*(1-smoothstep(20,70,s))*.55*sin(s*1.3-t*7)*(.4+.6*_Lift);
                o.world=mul(unity_ObjectToWorld,float4(p,1)).xyz;o.uv=v.texcoord.xy;o.pos=mul(UNITY_MATRIX_VP,float4(o.world,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y,s=i.uv.y,h=i.uv.x,z=lerp(1,.32,_Big);
                float bend=fbm(float2(s*.35*z+t*.05,t*.07))*2.2;
                float ray=fbm(float2(s*2.6*z+bend,t*.16)),fine=noise(float2(s*9*z+bend*3,t*.35+h*.6));
                float tall=.35+.65*smoothstep(.30,.72,fbm(float2(s*.22*z-t*.045,3.3)));
                float body=smoothstep(.25,.85,ray)*(.65+.35*fine);
                float foot=smoothstep(0,.06,h)*exp(-h/tall*3.0)*(1-smoothstep(.75,1,h));
                float skirt=.55*exp(-pow((h-.05)*16,2));
                float near=saturate((distance(i.world,_WorldSpaceCameraPos)-lerp(.5,3,_Big))/lerp(1.6,6,_Big));
                float gone=lerp(1,.45+.55*_Shake,_Lift*(1-smoothstep(10,60,s))*(1-_Big));
                gone*=_Big>.5?1:1-smoothstep(_Reach*.55,_Reach,fmod(s,400));
                float3 c=aurora(s*lerp(1,.6,_Big),t,h*1.25)*(foot*(.25+1.35*body)+skirt*(.35+.65*body));
                return float4(c*_Show*gone*near*(1+.7*_Flare)*lerp(.42,.36,_Big),0);
            }
            ENDCG
        }
    }
}
