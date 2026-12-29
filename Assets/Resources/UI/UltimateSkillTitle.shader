Shader "DivineField/UI/UltimateSkillTitle"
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
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _SpriteUV, _Shadow;
            float2 _Eyes;
            float4 _Face; // screen position, portrait width, sprite aspect
            float4 _Lens; // screen aspect (h/w), rotation in radians, blur, RGB split

            half3 samplePortrait(float2 uv)
            {
                half4 c = tex2D(_MainTex, lerp(_SpriteUV.xy, _SpriteUV.zw, saturate(uv)));
                return lerp(_Shadow.rgb * 0.06, c.rgb, c.a);
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float2 p = (i.uv - _Face.xy) * float2(1, _Lens.x);
                float s, c;
                sincos(_Lens.y, s, c);
                float2 ray = float2(c*p.x - s*p.y, s*p.x + c*p.y)
                           * float2(1, _Face.w) / _Face.z;
                float2 eyes = _Eyes;
                float2 split = (float2(0.75, 0) + ray) * _Lens.w / _Face.z;
                // Keep the eyes in focus. Sample each channel along the zoom direction.
                half3 sum = 0;
                [unroll] for (int k = 0; k < 7; k++)
                {
                    float2 uv = eyes + ray * (1 - k * (_Lens.z / 6.0));
                    sum += half3(samplePortrait(uv + split).r, samplePortrait(uv).g,
                                 samplePortrait(uv - split).b) * (7 - k);
                }
                return half4(sum / 28.0, 1);
            }
            ENDCG
        }
    }
}