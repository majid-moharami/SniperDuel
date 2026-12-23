// Lit shader for the meshes built in code (rifles, armour, gear, scenery). One material draws many parts:
// vertex colour = albedo, uv0 = (metal, smoothness, glow, skin), skin 1 = painted with _Skin.
Shader "SniperDuel/Kit"
{
    Properties
    {
        _Skin ("Skin colour", Color) = (0.9, 0.3, 0.2, 1)
        _Wear ("Edge light", Range(0, 1)) = 0.35
        _Haze ("Haze", Color) = (0.78, 0.87, 0.94, 0)
        _HazeNear ("Haze start", Float) = 25
        _HazeFar ("Haze end", Float) = 150
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Skin, _Haze;
            half _Wear;
            float _HazeNear, _HazeFar;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; float4 m : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 c : COLOR; half4 m : TEXCOORD2; };
            V vert (A v)
            {
                V o;
                o.w = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.c = half4(SRGBToLinear(v.c.rgb), 1); // mesh colours are written as they look
                o.m = v.m;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                half3 n = normalize(i.n);
                half3 view = GetWorldSpaceNormalizeViewDir(i.w);
                half3 albedo = i.c.rgb * lerp(half3(1, 1, 1), _Skin.rgb, i.m.w);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w));
                half metal = i.m.x, smooth = i.m.y;
                half3 diffuse = albedo * (1 - metal * 0.75);
                half3 spec = lerp(half3(0.04, 0.04, 0.04), albedo + 0.12, metal);
                half ndl = saturate(dot(n, sun.direction));
                half3 h = normalize(sun.direction + view);
                half power = exp2(smooth * 9 + 1);
                half3 lit = sun.color * (sun.shadowAttenuation * ndl);
                half3 col = diffuse * (lit + SampleSH(n)) + spec * lit * pow(saturate(dot(n, h)), power) * (power + 8) * 0.05;
                // Cheap reflection: sky light from the mirrored direction, stronger at the edges.
                half fres = pow(1 - saturate(dot(n, view)), 4);
                col += SampleSH(reflect(-view, n)) * lerp(spec, half3(1, 1, 1), fres * smooth) * (0.25 + smooth) * _Wear * 1.6;
                col += albedo * i.m.z * 2.2;
                float haze = _Haze.a * saturate((distance(i.w, _WorldSpaceCameraPos) - _HazeNear) / (_HazeFar - _HazeNear));
                return half4(lerp(col, _Haze.rgb, haze * (1 - saturate(i.m.z) * 0.7)), 1);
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
            float4 vert (float4 pos : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(n), _LightDirection));
                return ApplyShadowClamping(p);
            }
            half4 frag () : SV_Target { return 0; }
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
