// Gradient sky with soft drifting clouds and a sun glow. Used as a skybox.
Shader "SniperDuel/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.16, 0.42, 0.78, 1)
        _Horizon ("Horizon", Color) = (0.72, 0.85, 0.95, 1)
        _Bottom ("Bottom", Color) = (0.62, 0.72, 0.8, 1)
        _Cloud ("Cloud light", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud shade", Color) = (0.72, 0.8, 0.9, 1)
        _Cover ("Cloud cover", Range(0, 1)) = 0.5
        _Sun ("Sun", Color) = (1, 0.95, 0.8, 1)
        _SunDir ("Sun direction", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half4 _Top, _Horizon, _Bottom, _Cloud, _CloudShade, _Sun;
            float4 _SunDir;
            half _Cover;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }

            float hash (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise (float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm (float2 p)
            {
                float s = 0, a = 0.5;
                for (int i = 0; i < 4; i++) { s += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 col = d.y > 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(d.y), 0.55)) : lerp(_Horizon.rgb, _Bottom.rgb, saturate(-d.y * 6));
                float s = saturate(dot(d, normalize(_SunDir.xyz)));
                col += _Sun.rgb * (pow(s, 12) * 0.25 + smoothstep(0.9985, 0.9992, s));
                if (d.y > 0.005)
                {
                    float2 uv = d.xz / (d.y + 0.18) * 1.7 + _Time.x * 0.12;
                    float n = fbm(uv);
                    float edge = 1 - _Cover * 0.75;
                    float mask = smoothstep(edge, edge + 0.22, n) * smoothstep(0.0, 0.12, d.y);
                    float light = saturate((n - fbm(uv + _SunDir.xz * 0.18)) * 3 + 0.65);
                    col = lerp(col, lerp(_CloudShade.rgb, _Cloud.rgb, light), mask * 0.92);
                }
                return half4(col, 1);
            }
            ENDCG
        }
    }
}
