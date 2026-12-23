// A warm evening that does not get any later. Own up is the world's down.
Shader "StarlightCabaret/StillSky"
{
    SubShader
    {
        Tags{"Queue"="Geometry+30" "RenderType"="Opaque"}
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f{float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
            v2f vert(appdata_base v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.dir=v.vertex.xyz;return o;}
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
            float fbm(float2 p){return noise(p)*.55+noise(p*2.1+7)*.28+noise(p*4.3+3)*.17;}
            float4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.dir);float h=saturate(d.y);
                float west=saturate(dot(normalize(d.xz+1e-4),normalize(float2(-.55,-.84)))*.5+.5);
                float3 low=lerp(float3(.20,.13,.25),float3(1.02,.42,.17),pow(west,2.6));
                float3 mid=lerp(float3(.10,.085,.21),float3(.44,.20,.30),west*west);
                float3 top=float3(.030,.035,.115);
                float3 c=lerp(low,mid,smoothstep(0,.17,h));c=lerp(c,top,smoothstep(.12,.72,h));
                float2 q=d.xz/(d.y+.22);
                float cloud=smoothstep(.52,.78,fbm(q*float2(1.1,2.6)+_Time.y*.003))*smoothstep(.02,.12,h)*smoothstep(.62,.2,h);
                c=lerp(c,lerp(float3(.17,.10,.22),float3(.86,.36,.26),west),cloud*.55);
                float2 g=d.xz/(1+d.y)*46;float2 cell=floor(g);float s=hash(cell);
                float2 at=frac(g)-.5-(float2(hash(cell+3),hash(cell+9))-.5)*.7;
                float star=step(.90,s)*smoothstep(.10,.0,length(at))*(.6+.4*sin(_Time.y*(.6+s)+s*40));
                c+=star*smoothstep(.22,.6,h)*float3(.85,.85,1)*(1-cloud);
                return float4(c,1);
            }
            ENDCG
        }
    }
}
