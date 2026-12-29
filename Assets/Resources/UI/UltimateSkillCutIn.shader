Shader "DivineField/UI/UltimateSkillCutIn"
{
    Properties { [PerRendererData] _MainTex ("Summon", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _SpriteUV, _Frame;
            float4 _Accent, _Shadow, _Focus;
            float2 _View;
            float _SpriteAspect;

            float hash(float x)
            {
                x = frac(x * 0.1031);
                x *= x + 33.33;
                return frac(x * (x + x));
            }

            float noise(float x)
            {
                return lerp(hash(floor(x)), hash(floor(x) + 1), frac(x)) - 0.5;
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float sweep = _Frame.x, opening = _Frame.y, t = _View.y;
                float2 p = (i.uv - 0.5) * float2(1, _View.x);
                float y = p.y + p.x * 0.21;
                float edge = abs(y) - opening * 0.315;
                float head = sweep * 1.12 - i.uv.x;
                float lit = smoothstep(-0.045, 0.04, head);
                float dim = saturate(sweep * 2.5);
                half3 rgb = _Shadow.rgb * 0.18;
                half alpha = 0.84 * dim;

                // Work in screen widths so the portrait stays upright behind the sloped aperture.
                if (edge < 0 && opening > 0)
                {
                    float2 uv = (p - float2(_Frame.z, 0)) * float2(1, _SpriteAspect) / _Focus.z
                                + _Focus.xy;
                    half4 portrait = tex2D(_MainTex, lerp(_SpriteUV.xy, _SpriteUV.zw, saturate(uv)));
                    #ifndef UNITY_COLORSPACE_GAMMA
                    portrait.rgb = LinearToGammaSpace(portrait.rgb);
                    #endif
                    float row = floor(y * 390);
                    float streak = pow(frac(hash(row) + p.x * 0.55 + t * 2.6), 6);
                    half3 backdrop = lerp(_Accent.rgb, _Shadow.rgb, abs(y) * 3);
                    backdrop += (_Accent.rgb + 0.3) * streak * hash(row + 15);
                    rgb = lerp(backdrop, portrait.rgb, portrait.a * step(abs(uv.x - 0.5), 0.5));
                    alpha = 1;
                }

                // One travelling discharge splits into two independently flickering arcs.
                float seed = floor(t * 24) * 19 + sign(y) * opening * 7;
                float jitter = noise(p.x * 17 + seed) * 0.047 + noise(p.x * 69 + seed) * 0.016;
                float d = abs(edge - jitter * (1 - 0.78 * opening));
                float strand = abs(edge - jitter - 0.021);
                float halo = exp2(-abs(edge) * 28);
                float core = 1 - smoothstep(0.003, 0.009, d);
                float wire = 1 - smoothstep(0.0007, 0.0025, strand);
                float spark = exp2(-length(float2(head, y)) * 23) * (1 - step(1, sweep));
                rgb += lit * (_Accent.rgb * halo + (_Accent.rgb + 0.17) * exp2(-d * 100)
                            + core + (_Accent.rgb + 0.34) * wire) + spark * 2;
                alpha = max(alpha, saturate(lit * (halo + core + wire) + spark));
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = GammaToLinearSpace(saturate(rgb));
                #endif
                return half4(rgb, alpha * _Frame.w);
            }
            ENDCG
        }
    }
}
