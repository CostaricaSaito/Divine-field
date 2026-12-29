Shader "DivineField/UI/ChantRadialBlur"
{
    Properties { [PerRendererData] _MainTex ("Portrait", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float2 _Focus;
            float _Blur;

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Interpolator
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            Interpolator vert(Vertex v)
            {
                Interpolator o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 portrait(float2 uv)
            {
                half4 sampleColor = tex2D(_MainTex, uv);
                sampleColor.rgb *= sampleColor.a;
                return sampleColor;
            }

            half4 frag(Interpolator i) : SV_Target
            {
                half4 color = portrait(i.uv);
                UNITY_BRANCH if (_Blur > 0.001)
                {
                    float2 delta = (_Focus - i.uv) * (_Blur * 0.25);
                    color *= 5;
                    [unroll] for (int k = 1; k <= 4; k++)
                        color += portrait(i.uv + k * delta) * (5 - k);
                    color /= 15;
                }
                // UIFX distributes opacity across its motion samples.
                return color * half4(i.color.rgb, 1) * i.color.a;
            }
            ENDCG
        }
    }
}
