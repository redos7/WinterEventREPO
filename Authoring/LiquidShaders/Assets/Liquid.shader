// A drink in an opaque vessel (mug, cup): only its surface is ever seen. Lit like the game's own things: the probes' ambient
// (the cup's custom light probe), the main light and every pixel light, the reflection probe by Fresnel.
Shader "StarlightCabaret/Liquid"
{
    Properties
    {
        _PaintTex ("The drink seen from above", 2D) = "white" {}
        _Body ("Colour in it", Color) = (.4,.2,.1,1)
        _Absorb ("Absorption per metre (rgb), glass (w)", Vector) = (40,60,80,0)
        _Shape ("Axis, bottom, lip, widest", Vector) = (0,0,.1,.05)
        _Ambient ("The room's ambient light on the drinks", Color) = (.055,.045,.075,1)
        _Finish ("Smooth, foam, fizz, paint", Vector) = (.9,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+5" "DisableBatching"="True" }
        CGINCLUDE
        #include "Liquid.cginc"
        // Shared by both passes: what the pixel shows, lit by one light (the main one in the base pass, another in an added pass).
        float3 Shade(v2f i,float facing,bool basePass,out float depth)
        {
            float4 plane=UNITY_ACCESS_INSTANCED_PROP(LiquidPerCup,_Plane);
            float3 eyeO;Seen s=Look(i,0,plane,eyeO);
            float3 objPos=s.at+float3(_Shape.x,0,0);
            depth=s.cap?DepthOf(objPos):i.pos.z;
            float3 wpos=mul(unity_ObjectToWorld,float4(objPos,1)).xyz;
            float3 V=normalize(_WorldSpaceCameraPos-wpos);
            float3 N,albedo;float smooth=_Finish.x,edge=0;
            if(s.cap)
            {
                N=WorldN(s.n);
                albedo=Paint(s.at,plane.w/max(plane.y,.2),edge);
                // Froth: finer, matter, a little brighter at the grain.
                float grain=Hash(floor(s.at.xz*2600));
                albedo*=1+_Finish.y*(grain-.5)*.12;
                smooth=lerp(_Finish.x,.38,_Finish.y);
                // The meniscus: the drink climbs the wall and darkens there (it is thinner over the cup's own colour).
                albedo*=1-.3*edge*(1-_Finish.y);
            }
            else
            {
                float3 side=float3(s.at.x,0,s.at.z);N=WorldN(normalize(side+float3(0,1e-4,0)));albedo=_Body.rgb;
            }
            float nv=saturate(dot(N,V));
            float3 L;float atten;
            if(basePass){L=_WorldSpaceLightPos0.xyz;atten=1;}
            else
            {
                L=normalize(_WorldSpaceLightPos0.xyz-wpos*_WorldSpaceLightPos0.w);
                UNITY_LIGHT_ATTENUATION(a,0,wpos);atten=a;
            }
            float nl=saturate(dot(N,L));
            float3 lit=_LightColor0.rgb*atten;
            float3 c=albedo*lit*nl+lit*nl*Spec(N,V,L,smooth)*(.04+.5*Fresnel(nv))*(1-.5*_Finish.y);
            if(basePass)
            {
                c+=albedo*_Ambient.rgb;
                float f=Fresnel(nv);
                c+=Env(N,V,smooth)*f*(s.cap?1:.3)*(1-.55*_Finish.y);
                // The meniscus's rim catches the room's light as a thin bright line.
                c+=Env(N,V,.6)*edge*edge*.18*(1-_Finish.y);
                // Fizz: points that catch the light and go.
                if(s.cap&&_Finish.z>0){float2 cell=floor(s.at.xz*700);float g=step(.988,Hash(cell+floor(_Time.y*7+Hash(cell)*7)));c+=g*_Finish.z*(.4+_Ambient.rgb*6);}
            }
            return c;
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            fixed4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);float depth;
                float3 c=Shade(i,0,true,depth);
                UNITY_APPLY_FOG(i.fogCoord,c);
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
                float3 c=Shade(i,0,false,depth);
                UNITY_APPLY_FOG_COLOR(i.fogCoord,c,fixed4(0,0,0,0));
                return fixed4(c,1);
            }
            ENDCG
        }
    }
}
