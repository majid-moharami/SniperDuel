// Cheap water: two moving wave normals, sky colour by angle, a sun glitter path and distance haze.
Shader "SniperDuel/Water"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.05, 0.26, 0.36, 1)
        _Shallow ("Towards the horizon", Color) = (0.4, 0.62, 0.7, 1)
        _Haze ("Haze", Color) = (0.78, 0.87, 0.94, 1)
        _Scale ("Wave size", Float) = 0.35
        _Speed ("Speed", Float) = 0.6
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Haze;
                float _Scale, _Speed;
            CBUFFER_END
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
                float2 g = 0;
                g += float2(0.8, 0.6) * cos(dot(p, float2(0.8, 0.6)) * 2.1 + t * 1.3);
                g += float2(-0.5, 0.87) * cos(dot(p, float2(-0.5, 0.87)) * 3.3 - t * 1.7) * 0.7;
                g += float2(0.97, -0.26) * cos(dot(p, float2(0.97, -0.26)) * 5.7 + t * 2.3 + sin(p.y * 1.1)) * 0.5;
                g += float2(0.2, 0.98) * cos(dot(p, float2(0.2, 0.98)) * 9.1 - t * 2.9 + sin(p.x * 1.7)) * 0.35;
                return g;
            }
            half4 frag (V i) : SV_Target
            {
                float d = distance(i.w, _WorldSpaceCameraPos), t = _Time.y * _Speed;
                float calm = saturate(1 - d / 170);
                float2 g = wave(i.w.xz * _Scale, t) * 0.11 * (0.25 + calm);
                half3 n = normalize(half3(-g.x, 1, -g.y));
                half3 view = normalize(_WorldSpaceCameraPos - i.w);
                Light sun = GetMainLight();
                half f = pow(1 - saturate(dot(n, view)), 3);
                half3 col = lerp(_Deep.rgb, _Shallow.rgb, saturate(f * 0.9 + 0.08)) * (0.75 + 0.25 * sun.color);
                half spark = pow(saturate(dot(n, normalize(sun.direction + view))), 180);
                col += sun.color * spark * 1.6;
                col += smoothstep(0.62, 1.0, g.x * 4 + g.y * 3) * 0.05;
                return half4(lerp(col, _Haze.rgb, saturate((d - 40) / 190)), 1);
            }
            ENDHLSL
        }
    }
}
