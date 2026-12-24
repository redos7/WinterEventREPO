// A garland's bulb as a solid thing: a turned body (FestiveLights.Turn) hung from its wire. Every bulb of one part of the map is in
// one mesh: POSITION is the point of the wire it hangs from, the same for all its vertices; TEXCOORD1 the vertex from there in
// lengths of the bulb; TANGENT its axis, w what the vertex is of (0 lead, 1 brass, 2 glass); TEXCOORD0 its number (its light this
// frame, in _Levels), how far down the bulb the vertex is (0..1), and how large it may stand in the distance.
//
// Near by it is the size of a bulb. Farther off it grows by the angle it is seen under, never shrinking to nothing: from there on
// FestiveLights draws its sprite of the same outline over it. Half() and FestiveLights.Half are one and the same.
Shader "StarlightCabaret/Bulb"
{
    Properties { _Levels ("Light of every bulb", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Back ZWrite On ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"
            Texture2D<float4> _Levels;
            struct Vertex { float4 at:POSITION; float3 normal:NORMAL; float4 axis:TANGENT; float4 colour:COLOR; float3 own:TEXCOORD0; float3 offset:TEXCOORD1; };
            struct Pixel
            {
                float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; float4 heart:TEXCOORD2; // the middle of the glass, its radius
                float3 axis:TEXCOORD3; float3 more:TEXCOORD4; // what it is of, how far down, how near the eye
                float4 colour:COLOR0; // tint, light
            };
            float Half(float own,float d) { return max(min(max(.0436,.021*d),own),.0072*d); }
            Pixel vert(Vertex v)
            {
                Pixel o; int n=(int)(v.own.x+.5);
                float3 wire=mul(unity_ObjectToWorld,float4(v.at.xyz,1)).xyz;
                float d=unity_OrthoParams.w>.5?1:distance(wire,_WorldSpaceCameraPos)*saturate(2/abs(UNITY_MATRIX_P._m11));
                float size=1.72*Half(v.own.z,d);
                float3x3 turn=(float3x3)unity_ObjectToWorld;
                float far=length(v.offset); float3 out_=far>1e-5?normalize(mul(turn,v.offset))*far*size:0;
                o.world=wire+out_; o.pos=mul(UNITY_MATRIX_VP,float4(o.world,1));
                o.normal=normalize(mul(turn,v.normal)); o.axis=normalize(mul(turn,v.axis.xyz));
                o.heart=float4(wire+o.axis*.651*size,.349*size);
                o.more=float3(v.axis.w,v.own.y,1-smoothstep(1.4,3.4,d));
                o.colour=float4(v.colour.rgb,_Levels.Load(int3(n&63,n>>6,0)).r);
                return o;
            }
            float4 frag(Pixel i):SV_Target
            {
                float3 n=normalize(i.normal), tint=i.colour.rgb; float light=i.colour.a;
                float3 e=unity_OrthoParams.w>.5?UNITY_MATRIX_V[2].xyz:normalize(_WorldSpaceCameraPos-i.world);
                float facing=saturate(dot(n,e)); float3 seen=mul((float3x3)UNITY_MATRIX_V,n);
                float room=saturate(.16+dot(max(0,ShadeSH9(float4(n,1))),float3(.3,.5,.2)));
                float shine=pow(saturate(dot(seen,normalize(float3(-.42,.50,.76)))),46);
                if(i.more.x<.5) return float4(float3(.045,.060,.048)*(.5+room)+tint*light*.05,1);
                if(i.more.x<1.5)
                {
                    float thread=.5+.5*sin(i.more.y*28.6*3.14159);
                    float3 brass=float3(.80,.55,.24)*(room+.10)*(.55+.45*thread)*(.62+.38*facing);
                    brass+=tint*light*lerp(.10,.42,saturate(i.more.y*4.6))*(.5+.5*thread);
                    return float4(brass+float3(1,.86,.55)*shine*(.18+.4*room),1);
                }
                // Coloured glass: full in the middle, deeper to the rim where one looks through more of it.
                float3 from=i.world-i.heart.xyz; float q=length(cross(from,e))/i.heart.w;
                float rim=saturate((q-.60)*2.5);
                float3 c=tint*(.24+.86*light)*(.98-.34*rim)*(.90+.10*n.y);
                c+=float3(.60,.74,.95)*(pow(1-facing,3)*(.05+.30*room));
                // The light in it is a place in the bulb, not on its skin: it stays in the middle from every side.
                float glow=saturate(1.25*exp(-q*q*5.85)-.09)*.92*light*light*(3-2*light);
                c=lerp(c,lerp(tint,1,.72),glow);
                // Near by: the hot thread itself, a short bow across the bulb.
                float3 flat_=from-e*dot(from,e), along=normalize(cross(i.axis,float3(.81,.13,.57)));
                float3 bow=along-e*dot(along,e); float len=max(1e-4,dot(bow,bow)), at=clamp(dot(flat_,bow)/len,-.30*i.heart.w,.30*i.heart.w);
                float s=length(flat_-bow*at)/i.heart.w, hot=exp(-s*s*150)*i.more.z;
                c=lerp(c,lerp(float3(.10,.07,.05),float3(1.12,1.06,.92),saturate(light*2.4)),hot*(.35+.65*light));
                c+=shine*(.30+.35*room);
                return float4(c,1);
            }
            ENDCG
        }
    }
}
