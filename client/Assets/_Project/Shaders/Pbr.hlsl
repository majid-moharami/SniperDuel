// The common lighting of our own shaders: URP's PBR with sun shadows, point lights and the arena's reflection probe.
#ifndef SD_PBR
#define SD_PBR
half4 Shade(float4 pos, float3 w, half3 n, half3 albedo, half metal, half smooth, half ao, half3 glow)
{
    InputData d = (InputData)0;
    d.positionWS = w;
    d.normalWS = n;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(w);
    d.shadowCoord = TransformWorldToShadowCoord(w);
    d.bakedGI = SampleSH(n);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(pos);
    d.shadowMask = half4(1, 1, 1, 1);
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = metal;
    s.smoothness = smooth;
    s.occlusion = ao;
    s.emission = glow;
    s.alpha = 1;
    s.normalTS = half3(0, 0, 1);
    half4 c = UniversalFragmentPBR(d, s);
    return half4(min(c.rgb, 12), c.a); // glints stay glints, see the bloom limit in GraphicsQuality.cs
}

/// Normal map without vertex tangents: the frame comes from how the uv changes on screen.
half3 Bump(half3 n, float3 w, float2 uv, half2 t)
{
    float3 px = ddx(w), py = ddy(w);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 a = cross(py, n), b = cross(n, px);
    float side = dot(px, a) < 0 ? -1 : 1; // the screen can be upside down
    float3 T = a * ux.x + b * uy.x, B = a * ux.y + b * uy.y;
    float k = max(dot(T, T), dot(B, B));
    if (k < 1e-20) return n;
    k = rsqrt(k);
    return normalize(n + (T * t.x + B * t.y) * (k * side));
}
#endif
