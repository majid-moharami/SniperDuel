// Repaints a hero's outfit texture into another style. The position map says where on the body a texel is, so
// camouflage flows over seams and stripes run down the chest. Pass 0 = colour, pass 1 = glow.
Shader "Hidden/SniperDuel/OutfitPaint"
{
    Properties { _MainTex ("Outfit", 2D) = "white" {} _PosMap ("Where on the body", 2D) = "gray" {} }
    HLSLINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _PosMap;
    float4 _Top, _Legs, _Boots, _Trim, _Alt1, _Alt2, _Glow;
    float _Pattern, _Scale;
    struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    V vert (float4 pos : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = UnityObjectToClipPos(pos); o.uv = uv; return o; }

    float hash (float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
    float noise (float3 x)
    {
        float3 i = floor(x), f = frac(x);
        f = f * f * (3 - 2 * f);
        return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
    }
    float3 body (float2 uv) { return tex2Dlod(_PosMap, float4(uv, 0, 0)).xyz * float3(2, 2, 1) + float3(-1, 0, -0.5); }
    float band (float v, float at, float width) { float d = abs(v - at) - width; return saturate(0.5 - d / 0.008); }

    // Seams of light: collar to belt, round the arms and down the legs.
    float lines (float3 p)
    {
        float x = abs(p.x), l = 0;
        float torso = step(0.95, p.y) * step(x, 0.24);
        l = max(l, band(x, 0.115 + (p.y - 1.1) * 0.12, 0.006) * torso);
        l = max(l, band(p.y, 1.30 - x * 0.7, 0.006) * step(0, p.z) * step(x, 0.12));
        l = max(l, band(p.y, 1.0, 0.007) * step(x, 0.26));
        float arm = step(0.24, x);
        l = max(l, max(band(x, 0.33, 0.007), band(x, 0.47, 0.007)) * arm);
        float leg = step(p.y, 0.92) * step(x, 0.3);
        l = max(l, band(p.z, 0.0, 0.006) * leg * step(0.14, x) * step(0.2, p.y));
        l = max(l, band(p.y, 0.5, 0.007) * leg);
        return l;
    }

    float4 paint (V i) : SV_Target
    {
        float3 src = tex2Dlod(_MainTex, float4(i.uv, 0, 0)).rgb;
        #ifdef UNITY_COLORSPACE_GAMMA
        #else
        src = LinearToGammaSpace(src);
        #endif
        float3 wide = tex2Dlod(_MainTex, float4(i.uv, 0, 5)).rgb;
        #ifndef UNITY_COLORSPACE_GAMMA
        wide = LinearToGammaSpace(wide);
        #endif
        const float3 w = float3(0.299, 0.587, 0.114);
        float lum = dot(src, w), mean = max(dot(wide, w), 0.06);
        float hi = max(src.r, max(src.g, src.b)), lo = min(src.r, min(src.g, src.b)), sat = (hi - lo) / max(hi, 0.02);
        float3 p = body(i.uv);

        float3 c = p.y > 0.97 ? _Top.rgb : p.y > 0.16 ? _Legs.rgb : _Boots.rgb;
        if (_Pattern < 0.5) { }
        else if (_Pattern < 1.5) // camouflage
        {
            float3 q = p * _Scale;
            float n = noise(q) * 0.6 + noise(q * 2.3 + 7) * 0.4, m = noise(q * 1.4 + 19) * 0.65 + noise(q * 3.1 + 3) * 0.35;
            c = lerp(c, _Alt1.rgb, smoothstep(0.50, 0.53, n));
            c = lerp(c, _Alt2.rgb, smoothstep(0.57, 0.60, m));
        }
        else if (_Pattern < 2.5) // racing stripes
        {
            float x = abs(p.x);
            float s = p.y > 0.97 && x < 0.24 ? max(band(x, 0.045, 0.022), 0) : 0;
            if (x >= 0.24) s = band(frac(x * 7), 0.5, 0.16);
            if (p.y <= 0.97 && p.y > 0.16) s = band(p.z, 0.0, 0.03) * step(0.1, x);
            c = lerp(c, _Alt1.rgb, s);
            float edge = p.y > 0.97 && x < 0.24 ? band(x, 0.083, 0.007) : 0;
            c = lerp(c, _Alt2.rgb, edge);
        }
        else if (_Pattern < 3.5) // light lines on dark weave
        {
            float weave = step(0.5, frac((p.x + p.y) * 60)) * step(0.5, frac((p.x - p.y) * 60));
            c = lerp(c, _Alt1.rgb, weave * 0.35);
        }
        else // brocade with gold borders
        {
            float2 g = frac(float2(p.x + p.z * 0.6, p.y) * 11) - 0.5;
            float d = abs(g.x) + abs(g.y);
            c = lerp(c, _Alt1.rgb, (smoothstep(0.03, 0.0, abs(d - 0.36)) + smoothstep(0.1, 0.06, d)) * 0.55);
            float x = abs(p.x);
            float gold = max(max(band(p.y, 1.02, 0.014), band(x, 0.03, 0.007) * step(0.97, p.y) * step(0, p.z)), max(band(x, 0.50, 0.016), band(p.y, 0.2, 0.014)));
            c = lerp(c, _Alt2.rgb, gold);
        }

        // Straps, soles and pouches stay dark; bright trims and buckles take the trim colour.
        float dark = smoothstep(0.17, 0.07, lum) * smoothstep(0.75, 0.4, sat);
        c = lerp(c, _Boots.rgb * 0.75, dark * 0.85);
        float trim = smoothstep(0.62, 0.8, lum) * smoothstep(1.25, 1.6, lum / mean);
        c = lerp(c, _Trim.rgb, trim);
        // Folds, stitches and wear come from the original texture.
        float detail = clamp(lum / mean, 0.45, 1.6);
        c *= lerp(1, detail, 0.62) * lerp(0.82, 1.08, saturate(lum * 1.6));
        c = saturate(c);
        #ifndef UNITY_COLORSPACE_GAMMA
        c = GammaToLinearSpace(c);
        #endif
        return float4(c, 1);
    }

    float4 glow (V i) : SV_Target
    {
        float l = _Pattern > 2.5 && _Pattern < 3.5 ? lines(body(i.uv)) : 0;
        return float4(_Glow.rgb * l, 1);
    }
    ENDHLSL
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment paint
            #pragma target 3.0
            ENDHLSL }
        Pass { HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment glow
            #pragma target 3.0
            ENDHLSL }
    }
}
