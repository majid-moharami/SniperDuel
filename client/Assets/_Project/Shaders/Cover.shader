// Textured cover (walls and the art pack's props) that shows every bullet: holes, charred rims and cracks.
Shader "SniperDuel/Cover"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _MetallicGlossMap ("Metal (R), occlusion (G), smoothness (A)", 2D) = "white" {}
        _Metallic ("Metal", Float) = 0
        _Smoothness ("Smoothness", Float) = 0.2
        _MaskOn ("Use the mask map", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Metallic, _Smoothness, _MaskOn, _Cull;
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
            #include "Pbr.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); TEXTURE2D(_MetallicGlossMap);
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            V vert (A v)
            {
                V o;
                o.w = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
                return o;
            }
            half4 frag (V i, bool front : SV_IsFrontFace) : SV_Target
            {
                ClipHoles(i.w);
                half3 n = normalize(i.n) * (front ? 1 : -1);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 t = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv));
                n = Bump(n, i.w, i.uv, t.xy / max(t.z, 0.2));
                half4 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, i.uv);
                half metal = lerp(_Metallic, m.r, _MaskOn), smooth = lerp(_Smoothness, m.a, _MaskOn), ao = lerp(1, m.g, _MaskOn);
                half3 dmg = Damage(i.w);
                albedo *= (1 - dmg.x * 0.85) * (1 - dmg.y * 0.8);
                albedo = lerp(albedo, albedo * 1.4 + 0.12, dmg.z * 0.35);
                smooth *= 1 - max(dmg.x, dmg.y) * 0.8;
                if (!front) { albedo *= 0.25; smooth = 0.05; }
                return Shade(i.pos, i.w, n, albedo, metal, smooth, ao, 0);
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
            half4 frag (V i) : SV_Target { ClipHoles(i.w); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V vert (float4 pos : POSITION) { V o; o.w = TransformObjectToWorld(pos.xyz); o.pos = TransformWorldToHClip(o.w); return o; }
            half4 frag (V i) : SV_Target { ClipHoles(i.w); return 0; }
            ENDHLSL
        }
    }
}
