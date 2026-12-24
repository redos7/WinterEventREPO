// The canopy one comes down under: thin silk of light, full in the middle and loose at its hem.
// uv.x round it in petals, uv.y 0 at the crown .. 1 at the hem, further down its streamers; colour: its tint; alpha: how loose it hangs.
Shader "StarlightCabaret/HighSilk"
{
    Properties{_Show("Show",Range(0,1))=1 _Fall("Fall",Range(0,1))=1}
    SubShader
    {
        Tags{"Queue"="Transparent+30" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show,_Fall;
            struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float2 uv:TEXCOORD2;float4 color:COLOR;};
            v2f vert(appdata_full v)
            {
                v2f o;float3 p=v.vertex.xyz;float t=_Time.y,l=v.color.a;float2 d=normalize(p.xz+1e-4);
                // Air goes out under the hem all the way round, softly.
                float wave=sin(v.texcoord.x*2.1-t*2.0)*.5+sin(v.texcoord.x*3.7+t*1.4+v.texcoord.y*3)*.35;
                p.xz+=d*wave*l*.16;p.y+=l*.13*sin(v.texcoord.x*1.6+t*1.7)+max(v.texcoord.y-1,0)*.5*sin(v.texcoord.x*5+t*1.9+v.texcoord.y*4);
                o.w=mul(unity_ObjectToWorld,float4(p,1)).xyz;o.n=UnityObjectToWorldNormal(v.normal);o.uv=v.texcoord.xy;o.color=v.color;o.pos=mul(UNITY_MATRIX_VP,float4(o.w,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y;float3 e=normalize(_WorldSpaceCameraPos-i.w);float thin=1/(.30+.70*abs(dot(normalize(i.n),e)));
                float u=frac(i.uv.x)-.5,h=i.uv.y;
                float flow=fbm2(float2(i.uv.x*1.9+.5*sin(h*3+t*.3),h*1.6-t*.45)),pleat=.55+.45*cos(u*6.2832*3);
                float seam=exp(-pow((.5-abs(u))*16,2)),hem=exp(-pow((h-.955)*17,2))+.35*exp(-pow((h-.80)*11,2));
                float tail=h>1.001?saturate(1-(h-1)/1.0):1;
                float v=(.10+.55*smoothstep(.35,.85,flow)*pleat)*smoothstep(0,.35,h)+seam*.35*(h<1.001)+hem*.85*(h<1.001)+(1-smoothstep(0,.10,h))*.6;
                if(h>1.001)v=tail*tail*(.35+.8*flow);
                float3 c=lerp(i.color.rgb,aurora(i.uv.x*9+h*12,t,.2+.6*h),.55)*v+float3(.85,1,1)*stars(float2(i.uv.x*4,h*7-t*.3),.22,.09,t)*.8*(h<1.001);
                return float4(c*_Show*min(thin,2.2)*.78,0);
            }
            ENDCG
        }
    }
}
