// Soft particles drawn without a texture: smoke, steam, mist (_Lumpy 1) and motes, sparks, snowflakes (_Lumpy 0).
// _Add 0 covers what is behind, 1 only adds light.
Shader "SniperDuel/Puff"
{
    Properties
    {
        _Lumpy ("Lumpy", Range(0, 1)) = 1
        _Add ("Adds light", Range(0, 1)) = 0
        _Power ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Lumpy, _Add, _Power;
            CBUFFER_END
            #include "Planar.hlsl"
            struct A { float4 pos : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float2 seed : TEXCOORD1; };
            V vert (A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.c = i.c;
                // A speck right in front of the lens would be a glowing ball. The stronger the scope, the further away that is.
                if (_Lumpy < 0.5) o.c.a *= smoothstep(3, 8, o.pos.w * 2.6 / abs(UNITY_MATRIX_P._m11));
                o.uv = i.uv * 2 - 1;
                o.seed = i.c.a * 3; // drifts as the puff fades
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float r = length(i.uv);
                half a, light = 1;
                if (_Lumpy > 0.5)
                {
                    float n = fbm3(i.uv * 1.9 + i.seed + 9.1);
                    a = smoothstep(1.0, 0.25, r + (n - 0.5) * 1.1) * smoothstep(1.0, 0.8, r);
                    light = 0.78 + 0.3 * saturate(i.uv.y * 0.6 + n * 0.8);
                }
                else a = pow(saturate(1 - r * r), 2);
                a *= i.c.a;
                return half4(i.c.rgb * _Power * light * a, a * (1 - _Add));
            }
            ENDHLSL
        }
    }
}
