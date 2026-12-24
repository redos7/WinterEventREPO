// The floor of the hall: a night frozen in deep. uv: metres from its middle. What lies lower slides under what lies above it.
Shader "StarlightCabaret/HighDeep"
{
    Properties{_Show("Show",Range(0,1))=1 _Glow("Glow",Range(0,2))=1 _Wide("Wide",Float)=8.2}
    SubShader
    {
        Tags{"Queue"="Transparent-6" "RenderType"="Transparent"}
        ZWrite On Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Glow,_Wide;sampler2D _HighFrost;
            struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 w:TEXCOORD1;};
            v2f vert(appdata_base v){v2f o;o.w=mul(unity_ObjectToWorld,v.vertex).xyz;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
            float ring(float r,float at,float w){float d=(r-at)/w;return exp(-d*d);}
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float2 p=i.uv;float r=length(p),a=atan2(p.x,p.y);
                float3 e=normalize(_WorldSpaceCameraPos-i.w);float2 slide=e.xz/max(e.y,.17);
                float2 p1=p-slide*.35,p2=p-slide*1.1,p3=p-slide*2.6;
                // From above down: fine dust, stars, a milky way, the deep.
                float way=dot(p3,float2(.53,.85))*.30+.8*(noise(p3*.35+7)-.5),milk=exp(-way*way*2.2)*(.30+1.1*fbm2(p3*.62+3));
                float3 c=lerp(float3(.010,.022,.070),float3(.020,.060,.120),fbm2(p3*.30+t*.01));
                c+=lerp(float3(.16,.24,.55),float3(.34,.22,.58),noise(p3*.42+20))*milk*.85;
                float veil=fbm2(float2(p2.x*.35+sin(p2.y*.5+t*.07),p2.y*.11-t*.02));veil=smoothstep(.50,.82,veil);
                c+=aurora(p2.x*5+p2.y*8,t,.15+.6*veil)*veil*(.20+.28*_Glow);
                c+=float3(.92,.97,1)*(stars(p2*2.1,.50,.060,t)*1.25+stars(p3*3.7+11,.55,.075,t)*.75+stars(p1*4.6+5,.16,.065,t)*.6);
                // Bubbles and pale cracks just under the face; frost that has grown in from the wall.
                float deepCrack=abs(noise(p1*.42+31)-.5);c+=float3(.35,.60,.75)*(1-smoothstep(0,.012,deepCrack))*.16*smoothstep(1.5,5,r);
                float frost=tex2D(_HighFrost,p/7.4+.5).r,rime=smoothstep(5.9,_Wide,r+(frost-.4)*1.2);
                float3 pale=float3(.40,.62,.78);
                // What is cut into it: rings, and rays between them like the face of a clock of stars.
                float rays=pow(abs(cos(a*9)),60)*step(6.75,r)*step(r,7.25);
                float cut=ring(r,6.62,.014)+ring(r,6.74,.026)*.7+ring(r,7.36,.022)*.8+rays*.45+ring(r,1.98,.014)*.6;
                c=lerp(c,pale*.55,rime*.62)+pale*frost*rime*.55;
                c+=lerp(float3(.45,.9,1),aurora(a*8,t,.4),.5)*cut*(.34+.42*_Glow);
                // The hall and the sky in its face.
                float3 n=normalize(float3((noise(p*1.3)-.5)*.05,1,(noise(p*1.3+9)-.5)*.05));
                float f=1-saturate(dot(n,e)),fres=.04+.96*f*f*f*f*f;
                c+=heaven(reflect(-e,n),t)*fres*.95;
                c+=float3(.10,.42,.46)*_Glow*exp(-r*r*.10)*.20;
                return float4(c*_Show,_Show*(1-.0*r));
            }
            ENDCG
        }
    }
}
