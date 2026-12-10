// A drink in a glass: seen through it, it takes from what is behind it by how far the eye looks through it (Beer–Lambert:
// a first pass multiplies the scene by what passes, per colour), and gives back the light it scatters, the room's light off
// its surface (Fresnel) and the bright line its meniscus makes against the glass (a second, added pass, and one per light).
Shader "StarlightCabaret/LiquidGlass"
{
    Properties
    {
        _PaintTex ("The drink seen from above", 2D) = "white" {}
        _Body ("Colour in it", Color) = (.8,.6,.2,1)
        _Absorb ("Absorption per metre (rgb), glass (w)", Vector) = (10,20,60,1)
        _Shape ("Axis, bottom, lip, widest", Vector) = (0,0,.1,.05)
        _Ambient ("The room's ambient light on the drinks", Color) = (.055,.045,.075,1)
        _Finish ("Smooth, foam, fizz, paint", Vector) = (.95,0,0,.3)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" "DisableBatching"="True" }
        CGINCLUDE
        #include "Liquid.cginc"
        struct Px { float3 c; float3 through; };
        Px Shade(v2f i,float facing,int mode,out float depth)
        {
            float4 plane=UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_Plane);
            float3 eyeO;Seen s=Look(i,0,plane,eyeO);
            float3 objPos=s.at+float3(_Shape.x,0,0);
            depth=s.cap?DepthOf(objPos):i.pos.z;
            float3 wpos=mul(unity_ObjectToWorld,float4(objPos,1)).xyz;
            float3 V=normalize(_WorldSpaceCameraPos-wpos);
            float3 ray=normalize(s.at-eyeO);
            // How far the eye looks through it, and what passes.
            float run=Through(s.at+ray*1e-4,ray,plane);
            float3 through=exp(-_Absorb.rgb*run);
            Px o;o.through=through;o.c=0;
            if(mode==0)return o;
            float3 N;float edge=0;float3 tint=_Body.rgb;
            if(s.cap)
            {
                N=WorldN(s.n);float3 paint=Paint(s.at,plane.w/max(plane.y,.2),edge);
                tint=lerp(tint,paint,_Finish.w);
            }
            else{float3 side=float3(s.at.x,0,s.at.z);N=WorldN(normalize(side+float3(0,1e-4,0)));}
            float nv=saturate(dot(N,V)),f=Fresnel(nv);
            float3 L;float atten;
            if(mode==1){L=_WorldSpaceLightPos0.xyz;atten=1;}
            else{L=normalize(_WorldSpaceLightPos0.xyz-wpos*_WorldSpaceLightPos0.w);UNITY_LIGHT_ATTENUATION(a,0,wpos);atten=a;}
            float3 lit=_LightColor0.rgb*atten;float nl=saturate(dot(N,L));
            // Light scattered in it: the more of it the eye looks through, the more (up to the drink's colour).
            float3 scatter=tint*(1-through);
            float3 c=scatter*lit*(.35+.65*nl)+lit*nl*Spec(N,V,L,_Finish.x)*(s.cap?.6:.15);
            if(mode==1)
            {
                c+=scatter*_Ambient.rgb;
                if(s.cap)
                {
                    c+=Env(N,V,_Finish.x)*f;
                    c+=Env(N,V,.7)*edge*edge*.25;
                    if(_Finish.z>0){float2 cell=floor(s.at.xz*900);float g=step(.985,Hash(cell+floor(_Time.y*9+Hash(cell)*9)));c+=g*_Finish.z*(.25+_Ambient.rgb*5);}
                }
                else
                {
                    // Seen from the side, the surface from under it is a mirror: a bright band just below the line.
                    float under=saturate(1+s.rip/.0016);
                    c+=Env(float3(0,-1,0),V,.8)*under*under*.35+tint*under*.04;
                    // Fizz rising: short bright specks in the body.
                    if(_Finish.z>0){float2 col=floor(float2(atan2(s.at.z,s.at.x)*40,0));float rise=frac(Hash(col)+_Time.y*(.5+Hash(col+3)));float y01=(s.at.y-_Shape.y)/max(_Shape.z-_Shape.y,1e-3);
                        float speck=step(.6,Hash(col+7))*saturate(1-abs(frac(y01*3-rise*3)-.5)*40);c+=speck*_Finish.z*.5*(.3+_Ambient.rgb*4);}
                }
            }
            o.c=c;return o;
        }
        ENDCG
        // What it lets through, per colour, multiplied into what is behind it; and where it is (its depth).
        Pass
        {
            Cull Off ZWrite On Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            fixed4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);float depth;
                Px p=Shade(i,0,0,depth);
                float3 t=p.through;UNITY_APPLY_FOG_COLOR(i.fogCoord,t,fixed4(1,1,1,1));
                return fixed4(t,1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off ZWrite Off Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            fixed4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);float depth;
                Px p=Shade(i,0,1,depth);
                float3 c=p.c;UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));
                return fixed4(c,1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Cull Off ZWrite Off Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile_fwdadd
            fixed4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);float depth;
                Px p=Shade(i,0,2,depth);
                float3 c=p.c;UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));
                return fixed4(c,1);
            }
            ENDCG
        }
    }
}
