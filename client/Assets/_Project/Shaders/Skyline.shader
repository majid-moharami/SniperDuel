// Distant buildings: flat light, a window grid from world position and distance haze. Unlit on purpose (cheap).
// Vertex colour: rgb = tint, a = 0..1 window seed, a > 1.5 = street (no windows).
Shader "SniperDuel/Skyline"
{
    Properties
    {
        _BaseColor ("Wall", Color) = (0.78, 0.76, 0.74, 1)
        _Window ("Window", Color) = (0.42, 0.55, 0.68, 1)
        _Lit ("Lit window", Color) = (1, 0.82, 0.5, 1)
        _LitAmount ("Lit windows", Range(0, 1)) = 0.05
        _Haze ("Haze", Color) = (0.78, 0.87, 0.94, 1)
        _HazeNear ("Haze start", Float) = 25
        _HazeFar ("Haze end", Float) = 150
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
                half4 _BaseColor, _Window, _Lit, _Haze;
                half _LitAmount;
                float _HazeNear, _HazeFar;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; half4 c : COLOR; };
            V vert (A v)
            {
                V o;
                o.w = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.c = v.c;
                return o;
            }
            float h21 (float2 p) { p = frac(p * float2(233.34, 851.73)); p += dot(p, p + 23.45); return frac(p.x * p.y); }
            half4 frag (V i) : SV_Target
            {
                Light sun = GetMainLight();
                half3 n = normalize(i.n);
                half3 light = sun.color * saturate(dot(n, sun.direction)) * 0.55 + SampleSH(n) * 0.75 + 0.1;
                half3 col = _BaseColor.rgb * i.c.rgb * light;
                if (abs(n.y) < 0.5 && i.c.a < 1.5)
                {
                    float2 uv = float2(abs(n.x) > 0.5 ? i.w.z : i.w.x, i.w.y) / float2(2.4, 3.1);
                    float2 f = frac(uv), id = floor(uv);
                    float2 fw = fwidth(uv) * 0.7 + 0.01;
                    float2 e = smoothstep(0.22 - fw, 0.22 + fw, f) * smoothstep(0.82 + fw, 0.82 - fw, f);
                    half m = e.x * e.y * saturate(1.6 - max(fw.x, fw.y) * 3);
                    half lit = step(1 - _LitAmount, h21(id + floor(i.c.a * 63 + 0.5) * 3.7));
                    col = lerp(col, lerp(_Window.rgb * (light * 0.7 + 0.3), _Lit.rgb, lit), m * 0.8);
                }
                float d = distance(i.w, _WorldSpaceCameraPos);
                float haze = saturate((d - _HazeNear) / (_HazeFar - _HazeNear));
                haze = max(haze, saturate(-i.w.y / 42) * 0.7); // the street fades out too
                return half4(lerp(col, _Haze.rgb, haze * 0.92), 1);
            }
            ENDHLSL
        }
    }
}
