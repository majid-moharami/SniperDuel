// Two-sided alpha-clipped hair for the Built-in render pipeline. URP projects use the standard URP/Lit shader instead.
Shader "Breakline/HairCutout"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Colour (RGB) Alpha (A)", 2D) = "white" {}
        _MetallicGlossMap ("Metallic (R) Occlusion (G) Smoothness (A)", 2D) = "black" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        LOD 200
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow alphatest:_Cutoff
        #pragma target 3.0
        sampler2D _MainTex;
        sampler2D _MetallicGlossMap;
        fixed4 _Color;
        struct Input { float2 uv_MainTex; float facing : VFACE; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D (_MainTex, IN.uv_MainTex) * _Color;
            fixed4 m = tex2D (_MetallicGlossMap, IN.uv_MainTex);
            o.Albedo = c.rgb;
            o.Metallic = m.r;
            o.Occlusion = m.g;
            o.Smoothness = m.a;
            o.Normal = float3(0, 0, IN.facing > 0 ? 1 : -1);
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}
