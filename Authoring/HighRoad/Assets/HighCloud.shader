// A cloud one may stand on: many soft heaps that melt into one another, the moon's side of each silver, its foot green from the light below.
// uv: the corner of a heap (its level top: uv.x how far out); uv2: half its size, its own number (below nothing: the level top); normal: where it lies in the cloud.
Shader "StarlightCabaret/HighCloud"
{
    Properties{_Show("Show",Range(0,1))=1}
    SubShader
    {
        Tags{"Queue"="Transparent-10" "RenderType"="Transparent"}
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "HighLight.cginc"
            float _Show;
            struct a2v{float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 uv2:TEXCOORD1;};
            struct v2f{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float4 w:TEXCOORD1;float4 uv:TEXCOORD2;float3 right:TEXCOORD3;float3 up:TEXCOORD4;};
            v2f vert(a2v v)
            {
                v2f o;float3 w=mul(unity_ObjectToWorld,float4(v.vertex.xyz,1)).xyz;o.n=v.normal;
                float3 e=_WorldSpaceCameraPos-w;float far=length(e);e/=far;
                float3 r=normalize(cross(float3(0,1,.0001),e)),u=cross(e,r);
                if(v.uv2.y>=0)
                {
                    float turn=v.uv2.y*6.28+.05*sin(_Time.y*.13+v.uv2.y*30);float2 q=v.uv;
                    w+=(r*q.x+u*q.y*.80)*v.uv2.x*(1+.03*sin(_Time.y*.21+v.uv2.y*50));o.uv=float4(q,v.uv2.y,far/max(v.uv2.x,.1));
                }
                else o.uv=float4(v.uv,-1,1);
                o.right=r;o.up=u;o.w=float4(w,far);o.pos=mul(UNITY_MATRIX_VP,float4(w,1));return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float t=_Time.y,a;float3 n,e=_WorldSpaceCameraPos-i.w.xyz;float far=length(e);e/=far;float2 wp=i.w.xz*.55+i.w.y*float2(.31,.47);
                [branch]if(i.uv.z<0)
                {
                    float f=fbm(i.w.xz*.62+t*.012),g=fbm2(i.w.xz*.62+float2(.55,.25)+t*.012);
                    n=normalize(float3((f-g)*2.6,1,(f-g)*2.0));a=(1-smoothstep(.62,1,i.uv.x+(f-.5)*.5))*.96;
                }
                else
                {
                    float2 q=i.uv.xy;float r=length(q);if(r>1)discard;
                    float2 z=q*float2(1.35,1.35)+i.uv.z*37;float f=fbm(z+t*.018),g=fbm2(z+float2(.32,.40)+t*.018);
                    float rough=(f-.5)*.95;
                    a=1-smoothstep(.34,.86,r+rough);a*=a*(3-2*a)*.9;
                    float3 ball=i.right*(q.x+(g-f)*1.4)+i.up*(q.y+(f-g)*1.2+.05)+e*sqrt(saturate(1-r*r)+.08);
                    n=normalize(ball*.62+i.n*.75);
                    a*=smoothstep(.35,1.5,i.uv.w);
                }
                float sun=dot(n,float3(-.25,.62,.74)),lit=saturate(sun*.62+.40+(i.uv.z<0?.12:0));lit*=lit;
                float rim=pow(saturate(dot(-e,float3(-.25,.42,.87))),3)*(1-a)*1.5;
                float3 c=lerp(float3(.110,.145,.290),float3(.68,.78,.95),lit);
                c+=float3(.60,.75,.95)*rim*.55;
                c+=aurora(i.w.x*1.3+i.w.z,t,.30)*(.05+.30*saturate(-n.y*.7+.35));
                c+=aurora(i.w.z*1.1+40,t,.9)*.10*saturate(n.y);
                // Stars that were caught in it.
                c+=float3(.9,1,1)*(stars(wp*3.1+n.xz*.3,.16,.075,t)+.6*stars(wp*6.3+9,.10,.09,t))*1.2*smoothstep(1.2,4,far);
                a*=_Show;return float4(c*a,a);
            }
            ENDCG
        }
    }
}
