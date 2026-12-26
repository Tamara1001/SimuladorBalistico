// Contorno de pantalla completa. Compara cada píxel con sus vecinos en profundidad y normales,
// así cuesta lo mismo con 10 cajas que con 500.
Shader "Ballistic/Outline"
{
    Properties
    {
        _OutlineColor ("Color", Color) = (0.102, 0.129, 0.251, 1)
        _Thickness ("Grosor (px a 1080p)", Range(0.5, 4)) = 1.6
        _DepthThreshold ("Umbral de profundidad", Range(0.001, 0.2)) = 0.03
        _NormalThreshold ("Umbral de normales", Range(0.05, 1)) = 0.3
        _FadeStart ("Inicio del desvanecido (m)", Float) = 60
        _FadeEnd ("Fin del desvanecido (m)", Float) = 220
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Outline"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _Thickness;
                float _DepthThreshold;
                float _NormalThreshold;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            // 1/z varía en línea recta sobre cualquier plano, por eso su segunda diferencia es cero
            // en el piso aunque se lo mire muy inclinado, y solo salta en los bordes reales.
            float InvDepth(float2 uv) { return 1.0 / LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            float NormalTurn(float2 uv, float2 r, float2 u)
            {
                float3 nr = SampleSceneNormals(uv + r), nl = SampleSceneNormals(uv - r);
                float3 nu = SampleSceneNormals(uv + u), nd = SampleSceneNormals(uv - u);
                return max(1.0 - dot(nr, nl), 1.0 - dot(nu, nd));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 px = _Thickness * 0.5 * max(1.0, _ScreenParams.y / 1080.0) / _ScreenParams.xy;

                float2 r = float2(px.x, 0), u = float2(0, px.y);

                float c  = InvDepth(uv);
                float dr = InvDepth(uv + r), dl = InvDepth(uv - r);
                float du = InvDepth(uv + u), dd = InvDepth(uv - u);

                float bend  = abs(dr + dl - 2.0 * c) + abs(du + dd - 2.0 * c);
                float depth = smoothstep(_DepthThreshold, _DepthThreshold * 2.0, bend / max(c, 1e-5));

                // Un canto real se ve de cerca y de un poco más lejos. Un relieve más fino que un píxel
                // solo aparece en la primera medida, y sin este filtro deja puntos sueltos.
                float  turn   = min(NormalTurn(uv, r, u), NormalTurn(uv, r * 2.5, u * 2.5));
                float  normal = smoothstep(_NormalThreshold, _NormalThreshold + 0.15, turn);

                float nearest = 1.0 / max(max(c, max(dr, dl)), max(du, dd));
                float fade    = 1.0 - smoothstep(_FadeStart, _FadeEnd, nearest);

                return half4(_OutlineColor.rgb, saturate(max(depth, normal)) * fade * _OutlineColor.a);
            }
            ENDHLSL
        }
    }
}
