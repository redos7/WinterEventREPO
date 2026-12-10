"""Write Assets/LetteringText.shader: TextMeshPro's own "Distance Field" shader (from the Unity editor's TMP Essential Resources,
not kept in this repo) with the lettering's life added - one effect per treatment chosen by _Fx, the shared clock, the sign's swing
(merged lettering carries its sign index in uv2.w) - and underlay/glow as local variants the mod switches on.
usage: make_text_shader.py <TMP_SDF.shader> <out dir>   (build.py runs it)"""
import sys, pathlib
src, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
s = src.read_text()

def sub(old, new, count=1):
    global s
    assert s.count(old) >= 1, old[:60]
    s = s.replace(old, new, count)

sub('Shader "TextMeshPro/Distance Field" {', 'Shader "StarlightCabaret/LetteringText" {')
sub('Properties {', 'Properties {\n\t_Fx\t\t\t\t("Lettering effect", Float) = 0\n\t_FxStrength\t\t("Effect strength", Range(0,2)) = 1')
sub('#pragma shader_feature __ BEVEL_ON', '')
sub('#pragma shader_feature __ UNDERLAY_ON UNDERLAY_INNER', '#pragma multi_compile_local __ UNDERLAY_ON')
sub('#pragma shader_feature __ GLOW_ON', '#pragma multi_compile_local __ GLOW_ON')
sub('#pragma multi_compile __ UNITY_UI_CLIP_RECT', '')
sub('#pragma multi_compile __ UNITY_UI_ALPHACLIP', '')
sub('#include "TMPro.cginc"', '#include "TMPro.cginc"\n\t\t#include "Lettering.cginc"\n\t\tfloat _Fx, _FxStrength;')
sub('float2\ttexcoord1\t\t: TEXCOORD1;', 'float2\ttexcoord1\t\t: TEXCOORD1;\n\t\t\tfloat4\ttexcoord2\t\t: TEXCOORD2;')
sub('float4 textures\t\t\t: TEXCOORD5;', 'float4 textures\t\t\t: TEXCOORD5;\n\t\t    float3 wpos\t\t\t\t: TEXCOORD6;\n\t\t    float4 local\t\t\t: TEXCOORD7;\t// object xy, world normal xy')
# the sign's swing, before the position is projected
sub('float4 vPosition = UnityObjectToClipPos(vert);',
    'float3 wposS = mul(unity_ObjectToWorld, vert).xyz; float3 wnS = UnityObjectToWorldNormal(input.normal);\n'
    '\t\t\tRedSignSwing(wposS, wnS, input.texcoord2.w);\n'
    '\t\t\tfloat4 vPosition = UnityWorldToClipPos(float4(wposS, 1));')
sub('output.textures = float4(faceUV, outlineUV);',
    'output.textures = float4(faceUV, outlineUV);\n\t\t\toutput.wpos = wposS;\n\t\t\toutput.local = float4(vert.xy, wnS.xz);')
# the effects, on the face and outline colours before they are mixed, then on the mixed colour
sub('faceColor = GetColor(sd, faceColor, outlineColor, outline, softness);', r'''
			int fx = (int)round(_Fx);
			float3 V = normalize(_WorldSpaceCameraPos - input.wpos);
			float2 lp = input.local.xy;
			if (fx == 2)        // painted: the brush's streaks along the stroke
				faceColor.rgb *= 1 - _FxStrength * .16 * (RedNoise(float2(lp.x * 9, lp.y * 70)) * .7 + RedNoise(float2(lp.x * 31, lp.y * 160)) * .3);
			else if (fx == 6)   // chalk: grain of the stick, dust in the pores of the slate and a hand that presses unevenly
			{
				float grain = smoothstep(.18, .62, RedNoise(lp * 260) * .65 + RedNoise(lp * 90) * .35);
				float press = .86 + .14 * RedNoise(float2(lp.x * 2.3, lp.y * 4.1));
				faceColor.rgb *= lerp(1, (.55 + .45 * grain) * press, .5 * _FxStrength);
				outlineColor *= lerp(1, grain, .5 * _FxStrength);
			}
			else if (fx == 3)   // gilt: the sweep of light running along
				faceColor.rgb += float3(1, .85, .55) * RedGlint(input.wpos) * .9 * _FxStrength;
			else if (fx == 4)   // frost: hoar crystals catching the light
				faceColor.rgb += float3(.7, .85, 1) * RedSparkle(input.wpos, V, 140) * 1.5 * _FxStrength;
			faceColor = GetColor(sd, faceColor, outlineColor, outline, softness);
			if (fx == 1 || fx == 3 || fx == 7)   // relief from the distance field: carved, gilded, piped icing
			{
				float3 dxy = float3(0.5 / _TextureWidth, 0.5 / _TextureHeight, 0);
				float3 n = GetSurfaceNormal(input.atlas, weight, dxy);
				float3 L = normalize(float3(-.45, .65, -1));
				float lit = saturate(dot(n, L));
				float flicker = fx == 1 ? .88 + .12 * RedNoise(float2(_RedLT * 1.7, input.wpos.x * .3)) : 1;
				faceColor.rgb *= lerp(1, (.62 + .55 * lit) * flicker, _FxStrength);
				float3 H = normalize(L + float3(0, 0, -1));
				float spec = pow(saturate(dot(n, H)), fx == 7 ? 28 : 18) * (fx == 1 ? .15 : .45);
				faceColor.rgb += spec * faceColor.a * _FxStrength;
				if (fx == 7) faceColor.rgb += RedSparkle(input.wpos, V, 160) * faceColor.a * .8 * _FxStrength;
			}
			else if (fx == 0)   // enamel: a wet sheen that moves with the eye
			{
				float3 N = normalize(float3(input.local.z, 0, input.local.w) + float3(0, 1e-3, 0));
				float3 H = normalize(normalize(float3(0, 1, 0) + N * .3) + V);
				faceColor.rgb += pow(saturate(dot(N, H)), 30) * .25 * faceColor.a * _FxStrength;
			}''')
# the glow breathes (frost), pulses with the marquee
sub('faceColor.rgb += glowColor.rgb * glowColor.a;',
    'float glowLife = fx == 4 ? .6 + .4 * sin(_RedLT * .9) : fx == 5 ? (.7 + .3 * sin(_RedLT * 1.3)) * max(.5, _RedMarquee.x) : 1;\n'
    '\t\t\tfaceColor.rgb += glowColor.rgb * glowColor.a * glowLife;')
sub('Fallback "TextMeshPro/Mobile/Distance Field"', '')
sub('CustomEditor "TMPro.EditorUtilities.TMP_SDFShaderGUI"', '')
out.joinpath('LetteringText.shader').write_text(s)
print('LetteringText.shader', len(s))
