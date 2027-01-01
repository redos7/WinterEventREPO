Shader "StarlightCabaret/Sentinel"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"

        // SUIT v2 layout from nutcracker_suit.py. The same KinDrive block goes
        // to the nine mounts, distance meshes, fitting room and display form.
        struct Tailor
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tint : COLOR;
            float4 finish : TEXCOORD0;
            float4 seam : TEXCOORD1;
            float4 fold : TEXCOORD2;
            float4 detail : TEXCOORD3;
        };
        float _Clock, _Flow, _Live, _Fill;
        float4 _Sway, _Hem, _Tuck, _Floor;
        #include "Seat.cginc"
        float4 _ChimeShow, _ChimeOrigin, _ChimeBurst, _ChimeHue;

        // Short, stiff split tails. Hinge at the waist, pin the embroidery
        // at exactly the same height as its cloth, and curl up when seated.
        float3 Skirt(float3 p, float t)
        {
            float w = t*t, free = 1 - .86*_Tuck.x;
            float si, co;
            sincos(_Sway.w*w*.74, si, co);
            p.xz = float2(p.x*co + p.z*si, p.z*co - p.x*si);
            float r = max(length(p.xz), .01);
            float2 outward = p.xz/r;
            float swing = sin(5*outward.x - t*4 + _Clock*1.8);
            float flutter = sin(9*outward.x - t*6 + _Clock*17);
            float drop = max(0, -.256-p.y); // 0.620 m belt, body socket at 0.876 m
            sincos(free * t * clamp(_Tuck.y,-.12,.78),si,co);
            p.y += drop*(1-co+.52*_Tuck.x) + w*free*swing*_Hem.w*.48;
            p.xz += outward*(drop*si + w*(free*(_Hem.w*swing + _Tuck.z*flutter) - _Tuck.x*.127));
            p += w*free*(.45*_Sway.xyz + (.46*t)*_Hem.xyz);
            float radius = max(length(p.xz),.001);
            p.xz *= max(1, (.307+.023*t)/radius);
            float lift = max(0, .018 - dot(p,_Floor.xyz) - _Floor.w);
            p += lift * _Floor.xyz;
            return SeatFold(p, .25 + .75*t, _Tuck.w);
        }

        void Fit(inout Tailor v)
        {
            if (v.seam.w < .5) return;
            float3 p = v.vertex.xyz;
            float t = v.fold.w;
            v.vertex.xyz = Skirt(p,t);
            // Carry the tangent plane through the fold, including the change
            // of weight over the 44 cm from the belt to the points.
            float3 u = normalize(cross(v.normal,abs(v.normal.y)<.9 ? float3(0,1,0) : float3(1,0,0)));
            float3 q = cross(v.normal,u);
            float3 a = Skirt(p+.008*u, saturate(t-u.y*(.008/.44))) - v.vertex.xyz;
            float3 b = Skirt(p+.008*q, saturate(t-q.y*(.008/.44))) - v.vertex.xyz;
            float3 n = cross(a,b);
            if (dot(n,n)>1e-13) v.normal = normalize(n);
        }

        #if !defined(UNITY_PASS_SHADOWCASTER)
        #include "Lighting.cginc"
        #include "AutoLight.cginc"
        #include "UnityImageBasedLighting.cginc"

        struct Varyings
        {
            float4 pos : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 axis : TEXCOORD1;
            nointerpolation float3 finish : TEXCOORD2;
            float3 local : TEXCOORD3;
            float2 uv : TEXCOORD4;
            UNITY_LIGHTING_COORDS(5,6)
            UNITY_FOG_COORDS(7)
            float4 tint : COLOR0;
            #if defined(VERTEXLIGHT_ON)
                half3 extra : TEXCOORD8;
            #endif
        };

        Varyings TailorVert(Tailor v)
        {
            Varyings o;
            UNITY_INITIALIZE_OUTPUT(Varyings,o);
            o.local = v.vertex.xyz;
            Fit(v);
            o.pos = UnityObjectToClipPos(v.vertex);
            o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
            o.axis = UnityObjectToWorldNormal(v.normal);
            o.tint = v.tint;
            o.finish = v.finish.xyz;
            o.uv = v.detail.xy;
            UNITY_TRANSFER_LIGHTING(o,v.seam.xy);
            UNITY_TRANSFER_FOG(o,o.pos);
            #if defined(VERTEXLIGHT_ON)
                o.extra = Shade4PointLights(unity_4LightPosX0,unity_4LightPosY0,unity_4LightPosZ0,
                    unity_LightColor[0].rgb,unity_LightColor[1].rgb,unity_LightColor[2].rgb,unity_LightColor[3].rgb,
                    unity_4LightAtten0,o.world,o.axis);
            #endif
            return o;
        }

        float3 UnitVector(float3 a) { return a*rsqrt(max(1e-9,dot(a,a))); }
        float Fifth(float a) { float b = a*a; return a*b*b; }
        float3 SceneLinear(float3 c)
        {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return GammaToLinearSpace(max(0,c));
            #else
                return max(0,c);
            #endif
        }

        struct Surface
        {
            float3 n, v, base, f0;
            float nv, rough, metal, nap, gem, feather, lit;
        };

        Surface Finish(Varyings i)
        {
            Surface s;
            s.v = UnitVector(lerp(UnityWorldSpaceViewDir(i.world), UNITY_MATRIX_V[2].xyz, unity_OrthoParams.w));
            s.n = UnitVector(i.axis);
            s.n *= dot(s.n,s.v)<0 ? -1 : 1;
            s.metal = i.finish.x;
            s.base = GammaToLinearSpace(i.tint.rgb);
            float kind = i.finish.z; // velvet 2, plume 7, jewel 8, luminous inlay 9
            float velvet = 1-step(.5,abs(kind-2));
            s.feather = 1-step(.5,abs(kind-7));
            s.gem = 1-step(.5,abs(kind-8));
            s.lit = step(8.5,kind);
            float cloth = saturate(1-s.metal-s.gem-s.lit);
            s.nap = cloth*(.32+.68*velvet+.34*s.feather);

            // The nap is in rest coordinates. Filter both sets of threads
            // before they become smaller than a pixel on the wardrobe card.
            float2 thread = float2(dot(i.local,float3(123,48,89)),dot(i.local,float3(-31,151,-54)));
            float2 attenuation = 1-smoothstep(.18,.52,fwidth(thread));
            float2 weave = sin(thread*6.2831853)*attenuation;
            float grain = weave.x*weave.y;
            float barb = 21*i.uv.y-2.6*abs(i.uv.x);
            float quill = sin(6.2831853*barb)*(1-smoothstep(.14,.49,fwidth(barb)));
            s.base *= 1 + grain*.063*s.nap + quill*.145*s.feather;
            // Lacquer, wool and boot leather keep separate black points.
            float ink = cloth*(1-smoothstep(.065,.20,max(s.base.g,s.base.r)));
            s.base += ink * float3(.008,.013,.031);
            // Aqua and ruby stones keep their cut when reduced to a few pixels.
            float3 facet = UnitVector(cross(ddy(i.world),ddx(i.world)));
            facet *= dot(facet,s.n)<0 ? -1 : 1;
            s.n = UnitVector(lerp(s.n,facet,.44*s.gem));
            s.nv = max(.025,saturate(dot(s.n,s.v)));

            // Gold is a conductor. Move the stock lacquer's sRGB tint toward
            // gold reflectance, retaining the darker brass of the recesses.
            float3 gold = lerp(s.base,float3(1,.715,.30),.61)*(.87+.13*s.base.g);
            s.f0 = lerp(.038 + .031*s.gem, gold, s.metal);
            s.rough = max(.21,1-i.finish.y) - .074*cloth*(1-velvet) + .04*weave.x*s.metal;
            s.rough += .05*grain*s.nap;
            // Specular anti-aliasing on thin braid, tassels and the key's rim.
            float3 dx = ddx(s.n), dy = ddy(s.n);
            float variance = min(.043, .046*(dot(dx,dx)+dot(dy,dy)));
            float alpha = s.rough*s.rough;
            s.rough = sqrt(sqrt(alpha*alpha + variance));
            return s;
        }

        // GGX distribution, height-correlated Smith visibility and Schlick
        // Fresnel. Broaden the lobe for area sources, leaving its energy fixed.
        float3 Illuminate(Surface s, float3 l, float3 radiance, float spread)
        {
            float3 h = UnitVector(s.v+l);
            float nl = dot(s.n,l), nh = saturate(dot(s.n,h)), vh = saturate(dot(s.v,h));
            float a = s.rough*s.rough;
            float a2 = max(.002, a*a + spread*spread);
            float d = nh*nh*(a2-1)+1;
            float distribution = a2/(d*d);
            float cosine = saturate(nl);
            float g = cosine*sqrt(a2+(1-a2)*s.nv*s.nv) + s.nv*sqrt(a2+(1-a2)*cosine*cosine);
            float visibility = .5/max(.0001,g);
            float3 f = s.f0 + (1-s.f0)*Fifth(1-vh);
            float3 spec = f*(distribution*visibility*cosine);
            // A small, normalised wrap for wool fibres at the terminator.
            float wrap = .34*s.nap;
            float diffuse = max(nl+wrap,0)/((1+wrap)*(1+wrap));
            float3 albedo = (1-s.metal)*(1-f)*s.base;
            float retro = s.nap*Fifth(1-vh)*1.45;
            // Unity's direct-light intensity includes the Lambert pi factor.
            return radiance * (albedo*(diffuse + retro*cosine) + spec);
        }

        // Reflection of the tall windows between the brass clock supports.
        // The broader the lobe, the more the dark mullions disappear.
        float3 Windows(float3 r, float rough, float phase)
        {
            float a = atan2(r.x, r.z+.00001);
            float band = .5+.5*cos(5*a+.65);
            float warm = band*band; warm *= warm;
            float clear = 1-rough;
            float top = smoothstep(-.12,.87,r.y);
            float pane = exp2(-6*(r.y-.18)*(r.y-.18))*smoothstep(-.56,-.11,r.y);
            float bar = exp2(-161*(r.y-.58)*(r.y-.58));
            float sweep = saturate(dot(r,UnitVector(float3(sin(phase),.24,cos(phase)))));
            sweep *= sweep; sweep *= sweep; sweep *= sweep; sweep *= sweep;
            float3 room = lerp(float3(.135,.108,.105),float3(.50,.66,.95),top);
            room += float3(1,.84,.60)*pane*lerp(.26,1.52*warm,clear);
            room += clear*(float3(.73,.83,1)*bar + float3(1,.85,.55)*sweep*sweep*1.8);
            return room;
        }

        float3 Indirect(Surface s, Varyings i)
        {
            float ao = saturate(i.tint.a);
            float active = saturate(_Live);
            float3 p = i.world-_ChimeOrigin.xyz;
            float plaza = saturate(_ChimeShow.z)*(1-smoothstep(14,18,length(p)));
            float fire = plaza*saturate(_ChimeShow.x);
            float bell = plaza*saturate(_ChimeShow.w);
            float t = _Clock > 0 ? _Clock : _Time.y;
            float3 refl = reflect(-s.v,s.n);
            float rim = 1-s.nv;
            float3 ambient = SceneLinear(ShadeSH9(float4(s.n,1)));
            #if defined(VERTEXLIGHT_ON)
                ambient += SceneLinear(i.extra);
            #endif
            // Keep the blue dusk in the shade. An orthographic fitting camera
            // sits far below the map and only sees its own three fill lamps.
            float sky = .5 + .5*s.n.y;
            float3 bounce = lerp(float3(.115,.083,.089),float3(.24,.315,.45),sky);
            float fill = 1+.25*saturate(_Fill) + .10*unity_OrthoParams.w;
            float3 light = bounce*fill + ambient/(1+.65*ambient);
            float3 diffuse = s.base*(1-s.metal)*(1-s.f0);
            float3 c = light*diffuse;
            float3 edge = lerp(s.base,float3(.48,.62,.94),.36);
            c += edge*(rim*rim*s.nap*(.22+.29*sky));

            Unity_GlossyEnvironmentData env;
            env.roughness = s.rough;
            env.reflUVW = refl;
            float3 probe = SceneLinear(Unity_GlossyEnvironment(UNITY_PASS_TEXCUBE(unity_SpecCube0),unity_SpecCube0_HDR,env));
            float3 glass = Windows(refl,s.rough,t*.51);
            float3 room = glass*(.72+.17*active) + probe/(1+.62*probe);
            float3 fresnel = s.f0 + max(0,1-s.rough-s.f0)*Fifth(rim);
            c += room*fresnel/(1+pow(s.rough,4));
            // Broad key and a cooler edge. Even at rest there is a gradient
            // across the epaulettes and a soft area reflection in the tunic.
            float3 key = UnitVector(s.v+float3(.62,.91,.13));
            c += Illuminate(s,key,float3(1,.90,.80)*(.29+.15*active)*fill,.36);
            c += Illuminate(s,UnitVector(float3(-.85,.49,-.36)),float3(.16,.22,.33),.28);

            // In the clock square the moving hand is a line source. Project
            // onto its lit part, so a jump really changes the reflection.
            [branch] if (plaza>.001)
            {
                float2 axis;
                sincos(6.2831853*_ChimeShow.y,axis.x,axis.y);
                float2 foot = axis*clamp(dot(axis,p.xz),.45,9.6);
                float3 lamp = float3(foot.x,.32,foot.y)-p;
                float reach = plaza*(.57+.88*bell)/(1+.9*dot(lamp,lamp));
                c += Illuminate(s,UnitVector(lamp),float3(1,.50,.145)*reach,.22);
                float3 burst = UnitVector(lerp(float3(0,6.8,25),_ChimeBurst.xyz,fire>0 ? 1 : 0)-p);
                c += Illuminate(s,burst,_ChimeHue.rgb*1.23*fire+float3(1,.61,.25)*.18*bell,.19);
            }

            // Enamel cabochons and luminous minute markers. The colour lives
            // under the curved surface and the moving pinpoint sits above it.
            float glint = saturate(dot(refl,UnitVector(float3(.58,.74,.41))));
            float pulse = .5+.5*sin(3*t + dot(i.local,float3(6,8,12)));
            c += s.gem*(s.base*(.19+.39*rim+.1*pulse+.22*bell) + pow(glint,58)*.94);
            c += s.lit*s.base*(.42+.45*active+.28*bell+.25*fire+.12*pulse);
            c += s.feather*float3(.17,.116,.069)*(rim+.5)*(.71+.29*active);
            return c*ao;
        }

        half4 TailorFrag(Varyings i) : SV_Target
        {
            Surface s = Finish(i);
            UNITY_LIGHT_ATTENUATION(falloff,i,i.world);
            float3 direct = SceneLinear(_LightColor0.rgb)*falloff;
            float3 c = Illuminate(s,UnitVector(UnityWorldSpaceLightDir(i.world)),direct,.085);
            #if !defined(UNITY_PASS_FORWARDADD)
                c += Indirect(s,i);
            #endif
            // Soft shoulder for stage spots and for the LDR fitting camera.
            float3 hot = max(0,c-.66);
            c = min(.66,c) + hot/(1+1.75*hot);
            #if defined(UNITY_COLORSPACE_GAMMA)
                c = LinearToGammaSpace(c);
                #if defined(UNITY_PASS_FORWARDADD)
                    // Additive passes also blend in gamma in the LDR game.
                    // Reserve headroom on the ivory and gilt for the next lamp.
                    c *= .45;
                #endif
            #endif
            half4 outputColour = half4(c,1);
            UNITY_APPLY_FOG(i.fogCoord,outputColour);
            return outputColour;
        }
        #endif
        ENDCG

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex TailorVert
            #pragma fragment TailorFrag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap
            #pragma multi_compile_fog
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            ColorMask RGB
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex TailorVert
            #pragma fragment TailorFrag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex CastVert
            #pragma fragment CastFrag
            #pragma multi_compile_shadowcaster
            struct Caster { V2F_SHADOW_CASTER; };
            Caster CastVert(Tailor v)
            {
                Fit(v);
                Caster o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 CastFrag(Caster i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback Off
}
