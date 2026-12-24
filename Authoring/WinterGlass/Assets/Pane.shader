// A curved pane with another view behind it. The picture is looked up through the matrix it was taken with, so an older
// picture still stands where it belongs. The glass is a hand thick: it bends and parts the colours towards its rim, has
// a second image in it there, gives the town its own lamps back, and is frosted where the snow lies against it.
Shader "StarlightCabaret/WinterPane"
{
    Properties
    {
        _MainTex("View",2D)="black"{}
        _Bend("Bend",Float)=.012
        _Frost("Frost",Range(0,1))=1
        _Thick("Thickness",Range(0,1))=1
        _Shown("Shown",Range(0,1))=1
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=1
    }
    SubShader
    {
        Tags{"Queue"="Geometry+490" "RenderType"="Opaque"}
        Cull [_Cull] ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4x4 _PaneView;
            float4 _PaneLamp[8],_PaneGlow[8];       // the town's lamps: world place; colour
            float _Bend,_Frost,_Shown,_Thick;
            struct v2f{float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;};
            v2f vert(appdata_base v)
            {
                v2f o;o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5);}
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            float3 view(float2 uv){return tex2D(_MainTex,uv).rgb;}
            float4 frag(v2f i):SV_Target
            {
                float3 n=normalize(i.normal),d=normalize(i.world-_WorldSpaceCameraPos);
                float edge=1-saturate(dot(n,d));
                float4 q=mul(_PaneView,float4(i.world,1));
                float2 uv=q.xy/max(q.w,1e-4)*.5+.5;
                float2 off=mul((float3x3)UNITY_MATRIX_V,n).xy*_Bend*edge*edge*4;
                float part=_Thick*edge*edge;
                float3 c=float3(view(uv+off*(1+.10*part)).r,view(uv+off*(1+.55*part)).g,view(uv+off*(1+1.0*part)).b);
                float rim=smoothstep(.52,.86,edge)*_Thick;
                c=lerp(c,view(uv-off*2.6)*float3(.80,.95,1),rim*.40);
                // The room is a dim one, and the eye in here is used to snow: more light and colour than the lens took.
                c=c*1.42;float grey=dot(c,float3(.30,.59,.11));c=max(0,lerp(grey.xxx,c,1.22));c=c/(1+.22*c);c=lerp(c,c*c*(3-2*saturate(c)),.30);
                c*=_Shown;
                c*=lerp(1,float3(.70,.90,.96),rim);
                c+=_Thick*(float3(.50,.78,1)*.30*pow(edge,5)+float3(.75,.92,1)*(.10*exp(-pow((edge-.66)*30,2))+.07*exp(-pow((edge-.78)*42,2))));
                float3 r=d-2*dot(d,n)*n,back=0;
                [unroll]for(int k=0;k<8;k++)
                {
                    float3 to=_PaneLamp[k].xyz-i.world;float far=length(to);float a=saturate(dot(r,to/max(far,.01)));
                    back+=_PaneGlow[k].rgb*(pow(a,1400)*1.5+pow(a,90)*.10)*step(.01,_PaneLamp[k].w);
                }
                c+=back*_Thick;
                // Feathers of frost, from the snow up.
                float2 at=float2(atan2(n.z,n.x)*20,n.y*20);
                float reach=-.262+.075*noise(float2(at.x*.32,1))+.062*noise(float2(at.x*1.3,7))+.026*noise(float2(at.x*6.1,3));
                float thick=saturate((reach-n.y)*11);
                [branch]if(thick>0&&_Frost>0)
                {
                    float2 w=at+.55*float2(noise(at*1.1),noise(at*1.1+7));
                    float fern=0,much=.55;float2 s=w*1.7;
                    [unroll]for(int o9=0;o9<4;o9++){fern+=much*(1-abs(noise(s)*2-1));s=float2(s.x*1.7-s.y*1.1,s.x*1.1+s.y*1.7)+3;much*=.55;}
                    fern=smoothstep(.70,.98,fern);
                    float ice=saturate(thick*thick*.60+fern*thick*1.35)*_Frost;
                    float3 cold=lerp(float3(.30,.40,.55),float3(.74,.86,1),fern)*.62;
                    c=lerp(c,cold+back*.8,ice*.90);
                }
                return float4(c,1);
            }
            ENDCG
        }
    }
}
