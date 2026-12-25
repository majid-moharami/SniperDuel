// Lit shader for the meshes built in code (rifles, cover, gear, scenery). One material draws many parts:
// vertex colour = albedo (alpha = ambient occlusion), uv0 = (metal, smoothness, glow, skin), skin 1 = painted with
// _Skin, uv1 = (u, v, detail layer). The detail sheet comes from tools/media/gen_details.js.
Shader "SniperDuel/Kit"
{
    Properties
    {
        [NoScaleOffset] _Details ("Surface details", 2DArray) = "" {}
        _DetailOn ("Details present", Float) = 0
        _Skin ("Skin colour", Color) = (0.9, 0.3, 0.2, 1)
        _Haze ("Haze", Color) = (0.78, 0.87, 0.94, 0)
        _HazeNear ("Haze start", Float) = 25
        _HazeFar ("Haze end", Float) = 150
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Skin, _Haze;
            float _HazeNear, _HazeFar, _DetailOn, _Cull;
            float4 _Holes[4], _HoleDirs[4];
        CBUFFER_END
        #include "Damage.hlsl"
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_local_fragment _ _HOLES
            #include "Pbr.hlsl"
            TEXTURE2D_ARRAY(_Details); SAMPLER(sampler_Details);
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; float4 m : TEXCOORD0; float4 d : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 c : COLOR; half4 m : TEXCOORD2; float3 d : TEXCOORD3; };
            V vert (A v)
            {
                V o;
                o.w = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.c = half4(SRGBToLinear(v.c.rgb), v.c.a); // mesh colours are written as they look
                o.m = v.m;
                o.d = v.d.xyz;
                return o;
            }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                #ifdef _HOLES
                ClipHoles(i.w);
                #endif
                half3 n = normalize(i.n);
                if (!front) n = -n;
                half3 albedo = i.c.rgb * lerp(half3(1, 1, 1), _Skin.rgb, i.m.w);
                half metal = i.m.x, smooth = i.m.y, glow = i.m.z;
                if (_DetailOn > 0.5)
                {
                    float layer = floor(i.d.z + 0.5);
                    half4 t = SAMPLE_TEXTURE2D_ARRAY(_Details, sampler_Details, i.d.xy, layer);
                    half tone = t.r * 2;
                    half far = saturate(1 - glow);
                    // Chipped paint shows rusty steel.
                    half rust = layer == 5 ? smoothstep(0.42, 0.3, t.r) : 0;
                    albedo *= lerp(1, tone * tone * 0.45 + tone * 0.55, far);
                    albedo = lerp(albedo, lerp(half3(0.13, 0.045, 0.02), half3(0.2, 0.19, 0.18), saturate(t.a * 2.4 - 0.2)), rust);
                    metal = lerp(metal, 0.55, rust);
                    smooth = saturate(smooth * (0.35 + t.a * 1.3));
                    n = Bump(n, i.w, i.d.xy, (t.gb * 2 - 1) * far);
                }
                half ao = i.c.a;
                #ifdef _HOLES
                half3 dmg = Damage(i.w);
                albedo *= (1 - dmg.x * 0.85) * (1 - dmg.y * 0.8);
                albedo = lerp(albedo, albedo * 1.4 + 0.12, dmg.z * 0.35);
                smooth *= 1 - max(dmg.x, dmg.y) * 0.8;
                if (!front) { albedo *= 0.25; smooth = 0.05; }
                #endif
                half3 shine = i.c.rgb * lerp(half3(1, 1, 1), _Skin.rgb, i.m.w) * glow * 2.6;
                half top = max(shine.r, max(shine.g, shine.b));
                if (top > 0.75) shine *= (0.75 + (top - 0.75) * 0.13) / top; // keeps its colour instead of burning out
                half4 col = Shade(i.pos, i.w, n, albedo * (0.55 + 0.45 * ao) * (1 - 0.8 * saturate(glow)), metal, smooth, ao, shine);
                float haze = _Haze.a * saturate((distance(i.w, _WorldSpaceCameraPos) - _HazeNear) / (_HazeFar - _HazeNear));
                return half4(lerp(col.rgb, _Haze.rgb, haze * (1 - saturate(glow) * 0.7)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _HOLES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V vert (float4 pos : POSITION, float3 n : NORMAL)
            {
                V o;
                o.w = TransformObjectToWorld(pos.xyz);
                o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.w, TransformObjectToWorldNormal(n), _LightDirection)));
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                #ifdef _HOLES
                ClipHoles(i.w);
                #endif
                return 0;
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
            #pragma multi_compile_local_fragment _ _HOLES
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V vert (float4 pos : POSITION) { V o; o.w = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(o.w); return o; }
            half4 frag (V i) : SV_Target
            {
                #ifdef _HOLES
                ClipHoles(i.w);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
