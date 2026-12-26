Shader "Ballistic/Trajectory Line"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Fill ("Parte dibujada del guion", Range(0.1, 1)) = 0.6
        _Dash ("Largo del guion (fracción de la línea)", Float) = 0.05
        _Speed ("Velocidad", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Fill;
                float _Dash;
                float _Speed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv         = i.uv;
                o.color      = i.color * _Color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t    = frac(i.uv.x / _Dash - _Time.y * _Speed);
                float w    = max(fwidth(i.uv.x / _Dash), 1e-4);
                float dash = _Fill >= 1.0 ? 1.0 : saturate((_Fill - t) / w) * saturate(t / w + 0.5);
                return half4(i.color.rgb, i.color.a * dash);
            }
            ENDHLSL
        }
    }
}
