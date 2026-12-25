// Repaints a hero's outfit texture into another style. The position map says where on the body a texel is, so
// camouflage flows over seams and stripes run down the chest. Pass 0 = colour, pass 1 = glow. Alpha tells the caller
// whether both source textures could really be read.
Shader "Hidden/SniperDuel/OutfitPaint"
{
    Properties { _MainTex ("Outfit", 2D) = "white" {} _PosMap ("Where on the body", 2D) = "gray" {} }
    HLSLINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _PosMap;
    float4 _Top, _Legs, _Boots, _Trim, _Alt1, _Alt2, _Alt3, _Glow;
    float _Pattern, _Scale, _Dust;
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
        float valid = step(0.003, dot(wide, w)) * step(0.25, tex2Dlod(_PosMap, float4(i.uv, 0, 0)).a);

        float3 c = p.y > 0.97 ? _Top.rgb : p.y > 0.16 ? _Legs.rgb : _Boots.rgb;
        if (_Pattern < 0.5) { }
        else if (_Pattern < 1.5) // camouflage
        {
            float3 q = p * _Scale;
            float n = noise(q) * 0.6 + noise(q * 2.3 + 7) * 0.4, m = noise(q * 1.4 + 19) * 0.65 + noise(q * 3.1 + 3) * 0.35;
            c = lerp(c, _Alt1.rgb, smoothstep(0.50, 0.53, n));
            c = lerp(c, _Alt2.rgb, smoothstep(0.57, 0.60, m));
            float k = noise(q * 1.8 + 41) * 0.6 + noise(q * 3.7 + 13) * 0.4;
            c = lerp(c, _Alt3.rgb, smoothstep(0.64, 0.66, k));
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
        else if (_Pattern > 7.5) // seven-colour multi-terrain: soft clouds, then crisp dark twigs and pale specks
        {
            float3 q = p * _Scale;
            float a = noise(q * 0.8) * 0.65 + noise(q * 1.9 + 5) * 0.35, b = noise(q * 0.9 + 31) * 0.6 + noise(q * 2.2 + 17) * 0.4;
            c = lerp(c, _Alt1.rgb, smoothstep(0.40, 0.62, a));
            c = lerp(c, lerp(_Alt1.rgb, _Alt2.rgb, 0.5), smoothstep(0.50, 0.66, b));
            float3 t = float3(p.x * 1.7, p.y * 0.75, p.z * 1.7) * _Scale;
            float twig = noise(t * 2.6 + 3) * 0.6 + noise(t * 5.2 + 11) * 0.4;
            c = lerp(c, _Alt2.rgb, smoothstep(0.605, 0.63, twig));
            float bark = noise(t.zyx * 2.9 + 43) * 0.6 + noise(t.zyx * 6.1 + 29) * 0.4;
            c = lerp(c, _Alt3.rgb, smoothstep(0.66, 0.68, bark));
            float speck = noise(q * 4.4 + 71) * 0.55 + noise(q * 8.7 + 13) * 0.45;
            c = lerp(c, _Trim.rgb, smoothstep(0.715, 0.735, speck));
        }
        else if (_Pattern > 6.5) // tiger stripes: brush strokes round the body
        {
            float3 q = p * _Scale;
            float bend = (noise(q * 0.6) - 0.5) * 0.9 + (noise(q * 1.7 + 9) - 0.5) * 0.35;
            float3 t = float3(p.x * 5.5, p.y * 27 + bend * 7, p.z * 5.5);
            float a = noise(t) * 0.7 + noise(t * 2.1 + 7) * 0.3, b = noise(t * 0.9 + 21) * 0.7 + noise(t * 2.3 + 3) * 0.3;
            c = lerp(c, _Alt2.rgb, smoothstep(0.52, 0.55, b));
            c = lerp(c, _Alt1.rgb, smoothstep(0.55, 0.58, a));
        }
        else if (_Pattern > 4.5) // digital: the same clouds cut into small squares
        {
            float3 g = floor(p * 78 + 0.5) / 78;
            float3 q = g * _Scale;
            float a = noise(q) * 0.55 + noise(q * 2.4 + 7) * 0.30 + hash(g * 7.3) * 0.15;
            float b = noise(q * 1.3 + 19) * 0.55 + noise(q * 2.9 + 3) * 0.30 + hash(g * 5.1 + 3) * 0.15;
            float d = noise(q * 1.7 + 47) * 0.55 + noise(q * 3.7 + 23) * 0.30 + hash(g * 9.7 + 5) * 0.15;
            c = lerp(c, _Alt1.rgb, step(0.50, a));
            c = lerp(c, _Alt2.rgb, step(0.57, b));
            c = lerp(c, _Alt3.rgb, step(0.65, d));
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
        // Cloth: thread by thread variation, and dust from the ground up.
        c *= 0.95 + 0.1 * hash(floor(p * 900) * 0.37);
        float dust = _Dust * saturate(0.75 - p.y * 1.1) * (0.45 + 0.9 * noise(p * 13));
        c = lerp(c, float3(0.56, 0.50, 0.41), saturate(dust) * 0.55);
        c = saturate(c);
        #ifndef UNITY_COLORSPACE_GAMMA
        c = GammaToLinearSpace(c);
        #endif
        return float4(c, valid);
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
