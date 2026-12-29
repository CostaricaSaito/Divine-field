Shader "Hidden/DivineField/ChantAura"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _SpriteUV;
        float _Aspect;
        half4 _Tint;

        // Independent Gaussian widths for the hot rim, halo and drop shadow.
        float3 weights(float k)
        {
            return exp2(-k * k * float3(0.54, 0.009, 0.032));
        }

        half4 horizontal(v2f_img i) : SV_Target
        {
            float2 p = (i.uv - 0.5) * 1.16 + 0.5;
            float3 sum = 0, norm = 0;
            [unroll] for (int k = -18; k <= 18; k++)
            {
                float2 uv = p + float2(k * 0.002, 0);
                float3 w = weights(k);
                half a = tex2D(_MainTex, lerp(_SpriteUV.xy, _SpriteUV.zw, saturate(uv))).a;
                sum += w * (all(uv >= 0) && all(uv <= 1) ? a : 0);
                norm += w;
            }
            return half4(sum / norm, 1);
        }

        half4 vertical(v2f_img i) : SV_Target
        {
            float3 sum = 0, norm = 0;
            [unroll] for (int k = -18; k <= 18; k++)
            {
                float3 w = weights(k);
                // Offset only the shadow kernel downward, leaving the rim centered.
                w.b = weights(k - 11).b;
                float2 uv = i.uv + float2(0, k * 0.002 / (1.16 * _Aspect));
                sum += w * tex2D(_MainTex, uv).rgb;
                norm += w;
            }
            float3 mask = sum / norm;
            half rim = saturate(mask.r * 2.7);
            half halo = saturate(mask.g * 2.1);
            half shadow = saturate(mask.b * 1.6);
            half light = rim + halo * (1 - rim);
            half alpha = light + 0.84 * shadow * (1 - light);
            half3 rgb = lerp(_Tint.rgb, 1, 0.68 * rim);
            return half4(rgb * light / max(alpha, 0.001), alpha);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment horizontal
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment vertical
            ENDCG
        }
    }
}
