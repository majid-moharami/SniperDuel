// The floors of the arenas: a tiling material laid out in metres, broken up so it never looks repeated, with puddles or
// polish that mirror the scene (PlanarReflection). As an overlay it draws only the wet patches on top of another floor.
Shader "SniperDuel/Ground"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Colour", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Scale ("Repeats per metre", Float) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.15
        _Metallic ("Metal", Range(0, 1)) = 0
        _Bump ("Bumps", Range(0, 2)) = 1
        _Gloss ("Mirror when dry", Range(0, 1)) = 0
        _Blur ("Blur when dry", Range(0, 6)) = 3
        _Puddles ("Puddles", Range(0, 1)) = 0
        _PuddleSize ("Puddle size", Float) = 0.33
        _WetTint ("Wet colour", Color) = (0.55, 0.56, 0.6, 1)
        _Rain ("Rain rings", Range(0, 1)) = 0
        _Dirt ("Second colour", Color) = (0.6, 0.55, 0.45, 0)
        _Overlay ("Only the wet patches", Float) = 0
        [HideInInspector] _Src ("", Float) = 1
        [HideInInspector] _Dst ("", Float) = 0
        [HideInInspector] _ZW ("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _WetTint, _Dirt;
            float _Scale, _PuddleSize;
            half _Smoothness, _Metallic, _Bump, _Gloss, _Blur, _Puddles, _Rain, _Overlay;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite [_ZW]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Pbr.hlsl"
            #include "Planar.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert (float4 pos : POSITION, float3 n : NORMAL)
            {
                V o;
                o.w = TransformObjectToWorld(pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(n);
                return o;
            }
            // Rings of falling drops.
            float2 rings (float2 p, float t)
            {
                float2 g = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 q = p * (2.1 + k * 1.3) + k * 13.7, c = floor(q);
                    float h = hash21(c), age = frac(t * 0.9 + h);
                    float2 d = frac(q) - 0.5 - (float2(frac(h * 17.3), frac(h * 41.9)) - 0.5) * 0.4;
                    float r = length(d), w = r - age * 0.45;
                    g += d / max(r, 0.01) * sin(w * 46) * exp(-abs(w) * 20) * (1 - age);
                }
                return g;
            }
            half4 frag (V i) : SV_Target
            {
                half3 up = normalize(i.n);
                bool flat_ = up.y > 0.7;
                float2 p = flat_ ? i.w.xz : float2(abs(up.x) > 0.5 ? i.w.z : i.w.x, i.w.y);
                float2 uv = p * _Scale;
                float view = distance(i.w, _WorldSpaceCameraPos);

                half pond = 0, wet = 0;
                if (flat_ && _Puddles > 0)
                {
                    float f = fbm3(p * _PuddleSize + 3.7);
                    float edge = lerp(0.86, 0.22, _Puddles);
                    pond = smoothstep(edge, edge + 0.05, f);
                    wet = smoothstep(edge - 0.13, edge + 0.02, f);
                }
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 mean = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 9).rgb;
                half3 broad = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv.yx * 0.231 + 0.37).rgb;
                base *= lerp(1, clamp(broad / max(mean, 0.02), 0.5, 1.6), 0.4);
                float mott = fbm3(p * 0.21 + 11.3);
                base *= 0.86 + mott * 0.3;
                base = lerp(base, base * _Dirt.rgb * 1.6, _Dirt.a * smoothstep(0.45, 0.7, fbm3(p * 0.47 + 5.1)));
                half3 albedo = base * _BaseColor.rgb;
                half3 t = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uv));
                half2 bump = t.xy / max(t.z, 0.3) * _Bump * saturate(1.3 - view / 45);
                half3 n = Bump(up, i.w, uv, bump * (1 - pond));

                albedo *= lerp(half3(1, 1, 1), _WetTint.rgb, wet * 0.85);
                half smooth = lerp(_Smoothness, 0.9, wet * 0.75);
                half4 col = Shade(i.pos, i.w, n, albedo, _Metallic * (1 - pond), lerp(smooth, 0.55, pond), 1, 0);

                // Mirror: sharp in puddles, soft on polished floors, stronger the flatter one looks at it.
                half3 v = normalize(_WorldSpaceCameraPos - i.w);
                half gloss = max(pond, _Gloss * saturate(0.5 + t.z * 0.6) * (0.75 + 0.5 * mott));
                half3 add = 0;
                half k = 0;
                if (flat_ && gloss > 0.01)
                {
                    float2 drops = _Rain > 0 ? rings(p, _Time.y) * _Rain : 0;
                    half2 bend = bump * (1 - pond) * 0.02 + drops * 0.012;
                    half blur = lerp(_Blur, 0.4, pond);
                    half3 m = normalize(half3(-drops.x * 0.12, 1, -drops.y * 0.12));
                    half3 mirror = GroundMirror(i.w, bend, blur, GlossyEnvironmentReflection(reflect(-v, m), lerp(0.45, 0.12, pond), 1));
                    half fres = 0.09 + 0.91 * pow(1 - saturate(dot(v, m)), 4);
                    k = saturate(fres * 1.15) * gloss * 0.9;
                    add = mirror * k;
                }
                if (_Overlay > 0.5)
                {
                    // Darkens what is below and adds the mirror image.
                    half dark = wet * 0.42;
                    return half4(add + col.rgb * 0, 1 - (1 - dark) * (1 - k));
                }
                return half4(col.rgb * (1 - k) + add, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert (float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
