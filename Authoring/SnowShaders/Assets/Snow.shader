// The estate's lying snow (2.25 drifts-b): the ground, the drifts, the embankment and the snow on roofs and caps.
// Stylised, in the estate's low-fi way: no photo noise, only what an eye picks out of snow at night.
//  - wind ripples (sastrugi) across the wind, strong on exposed windward ground, gone on lee faces and trodden paths
//    (a Unity AI PATINA normal map, projected from above in the wind's frame, two scales so it never visibly repeats);
//  - glints: one crystal facet in each small cell of the surface, lit only when it mirrors a light (the moon, a lamp)
//    into the eye, so they twinkle as one walks; they fade out with distance before they could shimmer;
//  - light that soaks into the snow: a wrapped diffuse with a cold blue edge, and the sky's light tinted blue in shade;
//  - a soft rim on crests seen against the sky; compacted snow darker and duller; contact darkening where snow meets
//    walls, posts and trunks. The last three come from the map's snow mask (Authoring/snow_grounds.py bakes it from
//    the same model the drifts are made of), sampled in the venue's own frame so it does not care where the venue is.
//  - (2.25 drifts-c) warm pools: a soft orange glow round fires, lamps and lit windows, flickering with their light
//    (the mod passes the nearest eight: Mod/SnowShed.cs WarmLights), soaking a little round the snow's curves;
//  - (drifts-c) shed spots: where a snowball knocked the snow off a spruce's boughs, a ragged bare patch that grows
//    back about a minute later (the _SNOW_SHED variant, on the boughs' paint only, so nothing else pays for the clip).
Shader "StarlightCabaret/Snow"
{
    Properties
    {
        _Color ("Snow", Color) = (.4,.5,.62,1)
        _Glossiness ("Smoothness", Range(0,1)) = .3
        [NoScaleOffset] _Ripples ("Wind ripples (normal)", 2D) = "bump" {}
        _RippleTile ("Ripple tile (m)", Float) = 2.2
        _RippleRelief ("Ripple relief", Range(0,2)) = 1
        _Sparkle ("Glints", Range(0,4)) = 1.4
        _SparkleCell ("Glint cell (m)", Float) = .065
        _Shade ("Cold in shade", Color) = (.80,.92,1.18,1)
        _Wrap ("Light soaking in", Range(0,1)) = .45
        _Rim ("Crest rim", Range(0,2)) = .7
        _UseMask ("Use the map's snow mask", Float) = 1
        _Steep ("Ripples on slopes (0 roofs .. 1 ground)", Range(0,1)) = 1
        _EmissionColor ("Sky glow (keeps the shade from going black)", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 250
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Snow fullforwardshadows addshadow exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_local __ _SNOW_SHED
        #include "UnityPBSLighting.cginc"

        sampler2D _Ripples;
        fixed4 _Color, _Shade; half4 _EmissionColor;
        half _Glossiness, _RippleRelief, _Sparkle, _Wrap, _Rim, _UseMask, _Steep;
        float _RippleTile, _SparkleCell;
        // Set once by the mod: the map's snow mask (R contact shade, G trodden, B exposed to the wind, A crest),
        // the venue's world-to-local matrix, the mask's rectangle (x0, z0, 1/width, 1/depth) in that frame, the wind
        // (where it blows to, xz, unit) and the plain's height (local y) with the height above it the mask still holds.
        sampler2D _SnowMask;
        float4x4 _SnowFrame;
        float4 _SnowMaskRect, _SnowWind, _SnowLevel;
        // warm pools (xyz world, radius; rgb light, w how much of a pool it lays) and shed spots (xyz world, when)
        float4 _SnowLights[8], _SnowLightColor[8], _SnowShed[6];
        float _SnowClock;

        struct Input { float3 worldPos; float3 worldNormal; float3 viewDir; INTERNAL_DATA };
        struct SurfaceOutputSnow
        {
            fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha;
            float3 Bent; float3 Glint; half Glitter; half Rim;
        };

        float hash13(float3 p) { p=frac(p*.1031); p+=dot(p,p.zyx+31.32); return frac((p.x+p.y)*p.z); }
        float3 hash33(float3 p)
        {
            p=frac(p*float3(.1031,.1030,.0973)); p+=dot(p,p.yxz+33.33);
            return frac((p.xxy+p.yxx)*p.zyx);
        }
        half3 rippleAt(float2 uv)
        {
            half4 n=tex2D(_Ripples,uv);
            half3 t; t.xy=n.ag*2-1;          // BC5/DXT5nm (the bundle imports it as a normal map)
            if (n.a>.99h) t.xy=n.rg*2-1;     // (an uncompressed RGB one)
            t.z=sqrt(saturate(1-dot(t.xy,t.xy)));
            return t;
        }

        void surf(Input i, inout SurfaceOutputSnow o)
        {
            float3 N=normalize(WorldNormalVector(i,float3(0,0,1)));
            float3 local=mul(_SnowFrame,float4(i.worldPos,1)).xyz;
        #ifdef _SNOW_SHED
            // knocked off: ragged at the edge, the patch closing up from its rim 55..80 s after the hit
            {
                float3 q=floor(i.worldPos*6);
                half rag=.7+.6*hash13(q);
                for (int k=0;k<6;k++)
                {
                    float age=_SnowClock-_SnowShed[k].w;
                    float r=1.15*(1-smoothstep(55,80,age))*step(0,age);
                    clip(length(i.worldPos-_SnowShed[k].xyz)-r*rag);
                }
            }
        #endif
            // the mask: neutral off its rectangle and above the drifts (roofs, caps)
            half4 mask=half4(1,0,.55,0);
            if (_UseMask>.5)
            {
                float2 uv=(local.xz-_SnowMaskRect.xy)*_SnowMaskRect.zw;
                half inside=step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1)*(1-smoothstep(_SnowLevel.y*.8,_SnowLevel.y,local.y-_SnowLevel.x));
                mask=lerp(mask,tex2D(_SnowMask,uv),inside);
            }
            half contact=mask.r, trodden=mask.g, exposed=mask.b, crest=mask.a;

            // wind ripples in the wind's frame: crests run across it
            float2 w=_SnowWind.xy; float2 across=float2(-w.y,w.x);
            float2 p=float2(dot(local.xz,across),dot(local.xz,w));
            half dist=length(_WorldSpaceCameraPos-i.worldPos);
            half3 a=rippleAt(p/_RippleTile), t=a;
            [branch] if (dist<30)                                // the long swell only where it can be told from the short one
            {
                half3 b=rippleAt(float2(p.x*.83+p.y*.21,p.y*.83-p.x*.21)/(_RippleTile*2.7)+.37);
                t=normalize(half3(a.xy+b.xy*.6*(1-smoothstep(20,30,dist)),a.z));
            }
            half level=_RippleRelief*lerp(.25,1.25,exposed)*(1-.8*trodden)*lerp(_Steep,1,saturate((N.y-.55)/.3));
            t.xy*=level;
            // back from the wind's frame to the world (x across, y along the wind, z up), then onto the surface
            float3 dw=float3(t.x*across.x+t.y*w.x, 0, t.x*across.y+t.y*w.y);
            dw=mul(transpose((float3x3)_SnowFrame),dw);          // (local to world: the venue frame is a rotation and a move)
            float3 bent=normalize(N+dw-N*dot(dw,N));
            o.Bent=bent;

            fixed3 snow=_Color.rgb;
            snow*=lerp(1.28,.78,trodden);                        // fluffy bright drifts, darker compacted paths
            snow*=lerp(.62,1,contact);                           // where snow meets walls, posts, trunks
            snow*=lerp(.94,1.04,saturate(.5+t.y*2));             // the ripples' lee side a touch darker
            o.Albedo=snow;
            o.Occlusion=lerp(.55,1,contact);
            o.Smoothness=_Glossiness*lerp(1,.6,trodden);
            o.Metallic=0;
            o.Alpha=1;
            o.Emission=_EmissionColor.rgb*lerp(.5,1,contact)*(1-.3*trodden);
            // warm pools: falls off softly with distance, a little light wrapping round the side turned away
            half3 warm=0;
            [unroll] for (int k=0;k<4;k++)                       // (the four nearest: the cost was measured)
            {
                float3 d=_SnowLights[k].xyz-i.worldPos; float far=length(d);
                half f=saturate(1-far/_SnowLights[k].w); f=f*(.35+.65*f);
                warm+=_SnowLightColor[k].rgb*(_SnowLightColor[k].w*f*saturate(dot(N,d/max(far,.001))*.6+.4));
            }
            o.Emission+=saturate(snow*1.6)*warm*lerp(.55,1,contact)*1.5;
            o.Rim=_Rim*(.35+.65*crest);

            // glints: a facet per cell, its normal near the surface's, near cells only
            o.Glint=bent; o.Glitter=0;
            [branch] if (dist<34)
            {
            float3 cell=floor(local/_SparkleCell);
            float3 r=hash33(cell);
            float3 f=frac(local/_SparkleCell)-.5;
            half round_=saturate(1-dot(f,f)*7);                  // a point, not a square
            float3 jitter=(r-.5)*2;
            o.Glint=normalize(bent*1.6+jitter);
            o.Glitter=_Sparkle*round_*step(.6,hash13(cell+17.1))*(1-smoothstep(14,34,dist))*(1-.75*trodden);
            }
        }

        half4 LightingSnow(SurfaceOutputSnow s, half3 viewDir, UnityGI gi)
        {
            SurfaceOutputStandard st=(SurfaceOutputStandard)0;
            st.Albedo=s.Albedo; st.Normal=s.Bent; st.Metallic=0; st.Smoothness=s.Smoothness; st.Occlusion=s.Occlusion; st.Alpha=1;
            half4 c=LightingStandard(st,viewDir,gi);
            half3 L=gi.light.dir; half nl=dot(s.Bent,L);
            // light soaking in: past the terminator, and bluer the deeper it goes
            half wrap=saturate((nl+_Wrap)/(1+_Wrap))-saturate(nl);
            c.rgb+=s.Albedo*gi.light.color*wrap*half3(.55,.78,1.15)*.9;
            // a glint: the facet mirrors this light into the eye
            half3 h=normalize(L+viewDir);
            half g=s.Glitter>0?pow(saturate(dot(s.Glint,h)),160)*s.Glitter:0;
            c.rgb+=gi.light.color*g*10*saturate(nl*4+.15);
            // a crest against the sky: a little of the light coming round it
            half rim=pow(1-saturate(dot(s.Bent,viewDir)),4)*s.Rim;
            c.rgb+=rim*(gi.light.color*.25*saturate(nl+.3)+gi.indirect.diffuse*.55)*s.Albedo*2;
            return c;
        }
        void LightingSnow_GI(SurfaceOutputSnow s, UnityGIInput data, inout UnityGI gi)
        {
            Unity_GlossyEnvironmentData g=UnityGlossyEnvironmentSetup(s.Smoothness,data.worldViewDir,s.Bent,half3(.04,.04,.04));
            gi=UnityGlobalIllumination(data,s.Occlusion,s.Bent,g);
            gi.indirect.diffuse*=_Shade.rgb;                     // the sky's light in shade: cold blue
        }
        ENDCG
    }
    FallBack "Standard"
}
