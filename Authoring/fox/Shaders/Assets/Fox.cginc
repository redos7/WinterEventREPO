// The coat of the fox. Every moment comes from the room (_T): two people see the same hair move.
#ifndef STARLIGHT_FOX
#define STARLIGHT_FOX
#include "UnityCG.cginc"
#include "Lighting.cginc"
sampler2D _MainTex, _Strand; half4 _Color; float _Layer, _Fur, _T, _Puff, _Density; half _Snow, _Glow; float4 _Wind;
struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Input { float2 uv_MainTex; float3 viewDir; float3 worldPos; float3 lie; float3 face; float len; };
// tangent: which way the hair lies, and how long it is there (0 bare, 1 the longest). The skeleton turns it with the skin.
void hair(inout appdata v, out Input o)
{
    UNITY_INITIALIZE_OUTPUT(Input, o); float h = _Layer, len = v.tangent.w * _Fur * (1 + .35 * _Puff); float3 lie = v.tangent.xyz;
    // Up from the skin first, then over with the lie; standing on end when she shakes or is afraid.
    float3 up = v.normal * (h * (.74 + .22 * _Puff)) + lie * (h * h * (.78 - .55 * _Puff));
    float3 at = mul(unity_ObjectToWorld, v.vertex).xyz; float wave = sin(at.x * 7 + at.y * 5 + _T * 5.1) * .5 + sin(at.z * 9 - _T * 3.3) * .5; float3 air = mul((float3x3)unity_WorldToObject, _Wind.xyz * (1 + .55 * wave) + float3(0, -.16, 0));
    v.vertex.xyz += (up + air * (h * h * .60)) * len; o.lie = normalize(mul((float3x3)unity_ObjectToWorld, lie + 1e-5)); o.face = UnityObjectToWorldNormal(v.normal); o.len = v.tangent.w;
}
struct SurfaceOutputFur { fixed3 Albedo; fixed3 Normal; half3 Emission; half Specular; fixed Gloss; fixed Alpha; half3 Lie; half Depth; };
// Light wraps round soft fur, glints along the hair and comes through its tips from behind.
half4 LightingFur(SurfaceOutputFur s, half3 l, half3 view, half atten)
{
    half nl = dot(s.Normal, l); half soft = saturate((nl + .42) / 1.42); soft *= soft * .55 + .45; half3 hv = normalize(l + view); half th = dot(s.Lie, hv); half ridge = sqrt(saturate(1 - th * th));
    half shine = pow(ridge, 38) * .20 + pow(ridge, 9) * .055; half through = pow(saturate(dot(view, -normalize(l + s.Normal * .35))), 3) * .55 * s.Depth; half4 c;
    c.rgb = (s.Albedo * (soft + through) + shine * s.Gloss * lerp(half3(1, 1, 1), s.Albedo * 2.2, .55) * saturate(nl * 2 + .55)) * _LightColor0.rgb * atten; c.a = 1; return c;
}
float2 cell(float2 p) { return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453); }
#endif
