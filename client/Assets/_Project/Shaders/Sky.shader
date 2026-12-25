// Gradient sky with soft drifting clouds and a sun glow; at night also stars, northern lights and a moon or the Earth.
// Used as a skybox.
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
        _Stars ("Stars", Range(0, 1)) = 0
        _Aurora ("Northern lights", Range(0, 1)) = 0
        _Body ("Nothing, moon or Earth", Range(0, 2)) = 0
        _BodyDir ("Where it stands", Vector) = (0, 0.5, 1, 0.1)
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
            half _Cover, _Stars, _Aurora, _Body;
            float4 _BodyDir; // w = angular radius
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
            // Moon or Earth: a lit ball pasted on the sky. Returns colour and coverage.
            half4 ball (float3 d)
            {
                float3 c = normalize(_BodyDir.xyz), x = normalize(cross(float3(0, 1, 0), c)), y = cross(c, x);
                float2 q = float2(dot(d, x), dot(d, y)) / _BodyDir.w;
                float r2 = dot(q, q);
                if (dot(d, c) < 0 || r2 > 2.2) return 0;
                float3 n = float3(q, -sqrt(saturate(1 - r2)));
                float light = saturate(dot(n, normalize(float3(0.75, 0.45, -0.55))) * 1.25);
                half cover = smoothstep(1.0, 0.97, r2);
                half3 col;
                if (_Body < 1.5)
                {
                    float2 s = q * (1.3 + 0.4 * r2);
                    float sea = smoothstep(0.42, 0.62, fbm(s * 1.7 + 4.2)), grain = fbm(s * 7 + 1.7);
                    col = lerp(half3(0.93, 0.93, 0.88), half3(0.62, 0.65, 0.7), sea) * (0.78 + grain * 0.4) * (0.1 + 0.9 * light);
                    return half4(col * cover, cover) + half4(_Sun.rgb * exp(-max(sqrt(r2) - 1, 0) * 5) * 0.16 * (1 - cover), 0);
                }
                float2 s = float2(atan2(n.x, -n.z), asin(clamp(n.y, -1, 1))) * 1.5 + float2(_Time.x * 0.06, 0);
                float land = smoothstep(0.5, 0.56, fbm(s * 1.5 + 2.9)), dry = fbm(s * 3.7 + 8.2), ice = smoothstep(1.05, 1.25, abs(n.y) * 1.3 + dry * 0.3);
                col = lerp(half3(0.03, 0.16, 0.42), lerp(half3(0.12, 0.33, 0.12), half3(0.5, 0.4, 0.22), dry), land);
                col = lerp(col, half3(0.92, 0.95, 1), max(ice, smoothstep(0.52, 0.78, fbm(s * float2(2, 3.4) + _Time.x * 0.1 + 5.5)) * 0.9));
                col = col * (0.03 + 1.25 * light) + half3(0.25, 0.5, 1) * pow(saturate(sqrt(r2)), 5) * light * 0.7;
                return half4(col * cover, cover) + half4(half3(0.2, 0.45, 1) * exp(-max(sqrt(r2) - 1, 0) * 16) * 0.5 * light * (1 - cover) , 0);
            }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half most = max(_Top.r, max(_Top.g, _Top.b));
                half3 pale = lerp(lerp(_Horizon.rgb, _Top.rgb, 0.5), _Top.rgb * 0.62 + most * 0.36, smoothstep(0.12, 0.45, most)); // by day through light blue, not grey
                half3 col = d.y > 0 ? lerp(lerp(_Horizon.rgb, pale, smoothstep(0, 0.17, d.y)), _Top.rgb, smoothstep(0.08, 0.55, d.y)) : lerp(_Horizon.rgb, _Bottom.rgb, saturate(-d.y * 6));
                float s = saturate(dot(d, normalize(_SunDir.xyz)));
                if (_Body < 0.5) col += _Sun.rgb * (pow(s, 12) * 0.25 + smoothstep(0.9985, 0.9992, s) * 2);
                if (_Stars > 0 && d.y > -0.3)
                {
                    float3 a = abs(d);
                    float2 q = (a.y > a.x && a.y > a.z ? d.xz / a.y : a.x > a.z ? d.yz / a.x + 3 : d.xy / a.z + 7) * 58;
                    float2 c = floor(q), f = frac(q) - 0.5;
                    float h = hash(c);
                    float2 o = (float2(hash(c + 3.3), hash(c + 7.7)) - 0.5) * 0.7;
                    float star = step(0.83, h) * smoothstep(0.11, 0.0, length(f - o)) * (0.35 + 0.65 * frac(h * 57.3)) * (0.75 + 0.25 * sin(_Time.y * (1 + h * 3) + h * 60));
                    col += lerp(half3(1, 0.86, 0.7), half3(0.75, 0.86, 1), frac(h * 31.7)) * star * _Stars * 1.5 * saturate(d.y * 3 + 0.9);
                    col += half3(0.32, 0.3, 0.5) * smoothstep(0.35, 0.9, fbm(d.xy * 3 + d.z * 2.3)) * exp(-pow((d.y - 0.35 - d.x * 0.5) * 3.2, 2)) * 0.13 * _Stars;
                }
                if (_Aurora > 0 && d.y > 0.04)
                {
                    float2 q = d.xz / (d.y + 0.25);
                    float band = q.y * 0.8 + fbm(q * 0.9 + _Time.x * 0.5) * 2.2;
                    float curtain = pow(saturate(1 - abs(frac(band * 0.55) - 0.5) * 3.4), 2) * (0.55 + 0.45 * noise(float2(q.x * 9 + _Time.y * 0.35, 2)));
                    col += lerp(half3(0.1, 0.95, 0.5), half3(0.45, 0.25, 0.95), saturate(d.y * 1.5 - 0.1)) * curtain * smoothstep(0.04, 0.22, d.y) * smoothstep(0.95, 0.45, d.y) * _Aurora;
                }
                if (_Body > 0.5) { half4 b = ball(d); col = col * (1 - saturate(b.a)) + b.rgb; }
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
