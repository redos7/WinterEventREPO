// Which mark is on top (2.30, RED: «когда катишь снежный ком и линии на снегу пересекаются то получается z-fighting»).
// The marks (SnowPrint) are quads laid on the snow, a few millimetres off it; where two of them lie over each other (two lump
// tracks crossing, a track crossing itself or a line of steps) both stood at the same height and the depth buffer chose
// between them anew every frame: they flickered. Now, before the world is drawn (after the camera's depth texture, which
// the moon's shadows need anyway), this pass draws every mark's number into a screen-sized float target with the larger
// kept (BlendOp Max), hidden where the depth texture has something in front of it (a tree, a player, the snow of a bank:
// the marks themselves are not in it), and cut out exactly where SnowPrint cuts
// it out (the atlas cover, the crumbled edge, the snow mask's trodden paths: copied from SnowPrint.shader, keep them the
// same). SnowPrint then draws a pixel only for the mark whose number is kept there. A mark's number is its serial, with
// every hole, trough and dent above every halo and bang dish (SnowPrints.MarkId): the newest wins, as the later track cuts
// through the earlier one in real snow. No depth is written and none is fought over.
Shader "StarlightCabaret/SnowPrintId"
{
    Properties
    {
        _MainTex ("Mark atlas", 2D) = "black" {}
        _AtlasSize ("Atlas size (texels)", Vector) = (1024,512,0,0)
        _Cutoff ("Cut-out", Range(0,1)) = .5
        _Lift ("Height the quads stand off the snow (m)", Float) = .012
        _UseMask ("Use the map's snow mask", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Back
            BlendOp Max
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _AtlasSize; half _Cutoff, _UseMask; float _Lift;
            sampler2D _SnowMask; float4x4 _SnowFrame; float4 _SnowMaskRect, _SnowLevel;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 worldPos : TEXCOORD1; float3 worldNormal : TEXCOORD2; float2 id : TEXCOORD3; float4 screen : TEXCOORD4; };
            float hash13(float3 p) { p=frac(p*.1031); p+=dot(p,p.zyx+31.32); return frac((p.x+p.y)*p.z); }
            v2f vert(appdata_full v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; o.worldPos=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.worldNormal=UnityObjectToWorldNormal(v.normal); o.id=v.texcoord1.xy;
                o.screen=ComputeScreenPos(o.pos); COMPUTE_EYEDEPTH(o.screen.z); return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                // Behind something: not this mark here (half a centimetre and a thousandth of the distance to spare: the mark
                // stands a centimetre off the snow under it, which is in the depth texture).
                float scene=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                clip(scene-i.screen.z+.005+.001*i.screen.z);
                // (SnowPrint.shader surf, the cut: the same sums in the same order)
                half4 m=lerp(tex2D(_MainTex,i.uv),tex2D(_MainTex,i.uv+float2(0,1./8)),i.id.y);
                float2 tx=i.uv*_AtlasSize.xy, dx=ddx(tx), dy=ddy(tx);
                half lod=max(0,.5*log2(max(dot(dx,dx),dot(dy,dy))));
                m.a=saturate(m.a*(1+.28*lod));
                float3 flatN=normalize(i.worldNormal);
                float3 at=i.worldPos-flatN*_Lift;
                float3 local=mul(_SnowFrame,float4(at,1)).xyz;
                half4 mask=half4(1,0,.55,0);
                if (_UseMask>.5)
                {
                    float2 uv=(local.xz-_SnowMaskRect.xy)*_SnowMaskRect.zw;
                    half inside=step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1)*(1-smoothstep(_SnowLevel.y*.8,_SnowLevel.y,local.y-_SnowLevel.x));
                    mask=lerp(mask,tex2D(_SnowMask,uv),inside);
                }
                half trodden=mask.g;
                half kind=floor(i.uv.x*16);
                half soft=(kind==9||kind==12||kind==10)?1:0;
                half grain=hash13(floor(at*(soft>.5?84:42)));
                if (soft>.5)
                {
                    half density=saturate((m.a*lerp(1,.8,trodden)-.22)/.45);
                    clip(density-grain*.97-.015);
                }
                else clip(m.a*lerp(1,.8,trodden)-_Cutoff+(grain-.5)*.22);
                // (a hard mark's rim and margin rank below any mark's floor: SnowPrint makes the same test)
                return float4(i.id.x-((i.id.x>=2097152&&!(m.r>m.g&&m.r>.03))?1048576:0),0,0,0);
            }
            ENDCG
        }
    }
    Fallback Off
}
