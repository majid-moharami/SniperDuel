// Editor only: draws a posed body into its own UV layout, storing where on the body every texel is.
Shader "Hidden/SniperDuel/PositionMap"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };
            V vert (float4 pos : POSITION, float2 uv : TEXCOORD0)
            {
                V o;
                uv = frac(uv);
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                o.pos = float4(uv * 2 - 1, 0.5, 1);
                o.p = (pos.xyz - float3(-1, 0, -0.5)) / float3(2, 2, 1);
                return o;
            }
            float4 frag (V i) : SV_Target { return float4(saturate(i.p), 1); }
            ENDHLSL
        }
    }
}
