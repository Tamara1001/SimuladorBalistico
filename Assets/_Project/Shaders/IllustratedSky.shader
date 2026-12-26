Shader "Ballistic/Illustrated Sky"
{
    Properties
    {
        _Zenith ("Cenit", Color) = (0.114, 0.361, 0.659, 1)
        _High ("Cielo alto", Color) = (0.239, 0.624, 0.831, 1)
        _Low ("Cielo bajo", Color) = (0.639, 0.867, 0.902, 1)
        _Horizon ("Horizonte", Color) = (0.890, 0.957, 0.933, 1)
        _SunColor ("Sol", Color) = (1, 0.96, 0.80, 1)
        _SunSize ("Tamaño del sol", Range(0.005, 0.1)) = 0.035
        _CloudColor ("Nubes", Color) = (1, 1, 0.98, 1)
        _CloudShade ("Sombra de nubes", Color) = (0.76, 0.88, 0.94, 1)
        _CloudAmount ("Cantidad de nubes", Range(0, 1)) = 0.36
        _CloudSpeed ("Velocidad de nubes", Range(0, 0.1)) = 0.012
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "ToonCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _High;
                half4 _Low;
                half4 _Horizon;
                half4 _SunColor;
                half  _SunSize;
                half4 _CloudColor;
                half4 _CloudShade;
                half  _CloudAmount;
                half  _CloudSpeed;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.dir        = positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 dir   = normalize(i.dir);
                float  slope = dir.y / max(length(dir.xz), 1e-3);

                half3 color = lerp(_Horizon.rgb, _Low.rgb, smoothstep(0.02, 0.17, dir.y));
                color       = lerp(color, _High.rgb, smoothstep(0.12, 0.46, dir.y));
                color       = lerp(color, _Zenith.rgb, smoothstep(0.40, 1.0, dir.y));

                // Sol: disco plano con un halo escalonado.
                float sun = distance(dir, normalize(_MainLightPosition.xyz));
                color = lerp(color, _SunColor.rgb, 0.22 * (1.0 - CrispStep(_SunSize * 2.4, sun)));
                color = lerp(color, _SunColor.rgb, 1.0 - CrispStep(_SunSize, sun));

                // Nubes de dos tonos, proyectadas en un techo plano.
                if (dir.y > 0.03)
                {
                    float2 uv    = dir.xz / (dir.y + 0.18) * float2(1.1, 1.9) + _Time.y * _CloudSpeed;
                    float  shape = ValueNoise(uv) * 0.6 + ValueNoise(uv * 2.3 + 11.0) * 0.28 + ValueNoise(uv * 5.1 + 3.0) * 0.12;
                    float  limit = 1.0 - _CloudAmount;
                    half3  cloud = lerp(_CloudShade.rgb, _CloudColor.rgb, CrispStep(limit + 0.07, shape));
                    color = lerp(color, cloud, CrispStep(limit, shape) * smoothstep(0.03, 0.16, dir.y));
                }

                // Bajo el horizonte, el mismo color en el que se funde el suelo lejano.
                color = lerp(_HazeColor, color, smoothstep(-0.004, 0.022, slope));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
