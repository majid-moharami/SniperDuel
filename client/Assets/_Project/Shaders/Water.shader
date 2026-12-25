// Water: moving waves in three sizes, a mirror image of the scene (PlanarReflection, or the probe without it), light
// shining through the crests, sun glitter and distance haze.
Shader "SniperDuel/Water"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.05, 0.26, 0.36, 1)
        _Shallow ("Towards the horizon", Color) = (0.4, 0.62, 0.7, 1)
        _Haze ("Haze", Color) = (0.78, 0.87, 0.94, 1)
        _Scale ("Wave size", Float) = 0.35
        _Speed ("Speed", Float) = 0.6
        _Rough ("Waves", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Haze;
                float _Scale, _Speed, _Rough;
            CBUFFER_END
            #include "Planar.hlsl"
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };
            V vert (float4 pos : POSITION)
            {
                V o;
                o.w = TransformObjectToWorld(pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                return o;
            }
            float2 wave (float2 p, float t)
            {
                p += (vnoise(p * 0.5 + t * 0.1) - 0.5) * 1.6; // no straight wave fronts
                float2 g = 0;
                g += float2(0.8, 0.6) * cos(dot(p, float2(0.8, 0.6)) * 2.1 + t * 1.3);
                g += float2(-0.5, 0.87) * cos(dot(p, float2(-0.5, 0.87)) * 3.3 - t * 1.7) * 0.7;
                g += float2(0.97, -0.26) * cos(dot(p, float2(0.97, -0.26)) * 5.7 + t * 2.3 + sin(p.y * 1.1)) * 0.5;
                g += float2(0.2, 0.98) * cos(dot(p, float2(0.2, 0.98)) * 9.1 - t * 2.9 + sin(p.x * 1.7)) * 0.35;
                g += float2(-0.7, -0.71) * cos(dot(p, float2(-0.7, -0.71)) * 17.3 + t * 4.1 + sin(p.x * 3.1)) * 0.22;
                return g;
            }
            half4 frag (V i) : SV_Target
            {
                float d = distance(i.w, _WorldSpaceCameraPos), t = _Time.y * _Speed;
                float calm = saturate(1 - d / 170);
                float2 g = wave(i.w.xz * _Scale, t) * 0.085 * _Rough * (0.2 + calm);
                half3 n = normalize(half3(-g.x, 1, -g.y));
                half3 view = normalize(_WorldSpaceCameraPos - i.w);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w));
                half nv = saturate(dot(n, view));
                half f = 0.04 + 0.96 * pow(1 - nv, 4);
                half3 r = reflect(-view, n);
                r.y = abs(r.y);
                half3 sky = GlossyEnvironmentReflection(r, 0.15, 1);
                half3 mirror = WaterMirror(i.w, g * float2(0.35, 0.5) * saturate(8 / d + 0.12), 0.7, lerp(sky, _Shallow.rgb, 0.35));
                half shade = lerp(0.6, 1, sun.shadowAttenuation);
                half3 body = _Deep.rgb * (0.55 + 0.45 * sun.color) * shade;
                body += _Shallow.rgb * saturate(g.x * 2.2 + g.y * 2.6) * 0.22 * shade;  // light through the crests
                half3 col = lerp(body, mirror, saturate(f * 1.1));
                half spark = pow(saturate(dot(n, normalize(sun.direction + view))), 220);
                col += sun.color * spark * 2.6 * sun.shadowAttenuation;
                return half4(lerp(col, _Haze.rgb, saturate((d - 40) / 190)), 1);
            }
            ENDHLSL
        }
    }
}
