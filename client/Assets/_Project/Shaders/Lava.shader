// Slow lava: a dark crust that tears open over glowing rock.
Shader "SniperDuel/Lava"
{
    Properties
    {
        _Hot ("Hot", Color) = (1, 0.78, 0.25, 1)
        _Glow ("Glow", Color) = (1, 0.22, 0.03, 1)
        _Crust ("Crust", Color) = (0.05, 0.03, 0.03, 1)
        _Haze ("Haze", Color) = (0.2, 0.08, 0.06, 1)
        _Scale ("Size", Float) = 0.35
        _Flow ("Flow", Vector) = (0.5, 0.05, 0, 0)
        _Power ("Brightness", Float) = 2.2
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Hot, _Glow, _Crust, _Haze;
                float4 _Flow;
                float _Scale, _Power;
            CBUFFER_END
            #include "Planar.hlsl"
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert (float4 pos : POSITION, float3 n : NORMAL)
            {
                V o;
                o.w = TransformObjectToWorld(pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(n);
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float t = _Time.y;
                bool falls = abs(i.n.y) < 0.5;
                float2 p = falls ? float2(i.w.x + i.w.z, i.w.y * 0.35 + t * 0.9) : i.w.xz + _Flow.xy * t;
                p *= _Scale;
                float2 warp = float2(fbm3(p * 1.3 + t * 0.03), fbm3(p * 1.3 + 9.1 - t * 0.025)) - 0.5;
                float a = fbm3(p * 2.2 + warp * 2.4), b = fbm3(p * 5.1 - warp * 1.8 + 4.2);
                float cracks = 1 - smoothstep(0.0, 0.13, abs(a - 0.5)) * (0.7 + 0.3 * smoothstep(0.02, 0.2, abs(b - 0.5)));
                float heat = saturate(cracks * 0.85 + smoothstep(0.52, 0.75, b) * 0.35 + (falls ? 0.45 : 0));
                heat *= 0.85 + 0.15 * sin(t * 1.7 + a * 14);
                half3 col = lerp(_Crust.rgb, _Glow.rgb, smoothstep(0.1, 0.6, heat));
                col = lerp(col, _Hot.rgb, smoothstep(0.62, 1, heat)) * lerp(1, _Power, smoothstep(0.15, 0.9, heat));
                float d = distance(i.w, _WorldSpaceCameraPos);
                return half4(lerp(col, _Haze.rgb, saturate((d - 30) / 150)), 1);
            }
            ENDHLSL
        }
    }
}
