// Mirror images made by PlanarReflection.cs: one for the ground, one for water. The picture is found with the camera
// that took it, so an image that is a frame old still sits in the right place.
#ifndef SD_PLANAR
#define SD_PLANAR
TEXTURE2D(_PlanarGround); TEXTURE2D(_PlanarWater);
SAMPLER(sampler_trilinear_clamp);
float4x4 _PlanarGroundVP, _PlanarWaterVP;
float _PlanarGroundOn, _PlanarWaterOn;

half3 MirrorOr(TEXTURE2D_PARAM(tex, smp), float4x4 vp, float on, float3 w, float2 bend, float blur, half3 elsewhere)
{
    if (on < 0.5) return elsewhere;
    float4 c = mul(vp, float4(w, 1));
    float2 uv = c.xy / max(c.w, 1e-4) * 0.5 + 0.5 + bend;
    return SAMPLE_TEXTURE2D_LOD(tex, smp, saturate(uv), blur).rgb;
}
half3 GroundMirror(float3 w, float2 bend, float blur, half3 elsewhere) { return MirrorOr(TEXTURE2D_ARGS(_PlanarGround, sampler_trilinear_clamp), _PlanarGroundVP, _PlanarGroundOn, w, bend, blur, elsewhere); }
half3 WaterMirror(float3 w, float2 bend, float blur, half3 elsewhere) { return MirrorOr(TEXTURE2D_ARGS(_PlanarWater, sampler_trilinear_clamp), _PlanarWaterVP, _PlanarWaterOn, w, bend, blur, elsewhere); }

float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
// Random numbers on a grid, ready made by NoiseTexture.cs: one look-up instead of four hashes.
TEXTURE2D(_SdNoise); SAMPLER(sampler_linear_repeat);
float vnoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3 - 2 * f);
    return SAMPLE_TEXTURE2D_LOD(_SdNoise, sampler_linear_repeat, (i + f + 0.5) / 256, 0).r;
}
float fbm3(float2 p) { return vnoise(p) * 0.55 + vnoise(p * 2.13 + 7.3) * 0.29 + vnoise(p * 4.41 + 3.1) * 0.16; }
#endif
