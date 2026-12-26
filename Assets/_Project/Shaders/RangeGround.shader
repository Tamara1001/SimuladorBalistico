Shader "Ballistic/Range Ground"
{
    Properties
    {
        _Salt ("Sal", Color) = (0.957, 0.949, 0.925, 1)
        _SaltShade ("Manchas", Color) = (0.914, 0.929, 0.941, 1)
        _Crack ("Grietas", Color) = (0.804, 0.835, 0.875, 1)
        _Ink ("Marcas de distancia", Color) = (0.153, 0.188, 0.290, 1)
        _LineA ("Línea, primer tramo", Color) = (0.086, 0.639, 0.580, 1)
        _LineB ("Línea, segundo tramo", Color) = (1.000, 0.780, 0.173, 1)
        _LineC ("Línea, tercer tramo", Color) = (0.937, 0.310, 0.290, 1)
        _LineD ("Línea, cuarto tramo", Color) = (0.184, 0.435, 0.816, 1)
        _ShadowTint ("Tinte de sombra", Color) = (0.553, 0.616, 0.839, 1)
        [NoScaleOffset] _CrackMap ("Distancia a la grieta (0 a 0,5 m)", 2D) = "white" {}
        _CrackTile ("Tamaño del mosaico de grietas (m)", Vector) = (27.2, 23.5552, 0, 0)
        _Spacing ("Distancia entre marcas (m)", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "ToonCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Salt;
            half4 _SaltShade;
            half4 _Crack;
            half4 _Ink;
            half4 _LineA;
            half4 _LineB;
            half4 _LineC;
            half4 _LineD;
            half4 _ShadowTint;
            float4 _CrackTile;
            float _Spacing;
        CBUFFER_END

        // Posición de la boca del cañón: desde ahí se cuentan los metros.
        float4 _RangeOrigin;   // xyz
        float4 _CannonPosition; // xyz
        float4 _RangeLane;      // medio ancho junto al cañón, medio ancho en la pared, inicio y fin del ensanche
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN

            TEXTURE2D(_CrackMap); SAMPLER(sampler_CrackMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // Franja de ancho fijo en metros, que se desvanece cuando mide menos de un píxel.
            float Stripe(float distanceToCenter, float halfWidth)
            {
                float fw = max(fwidth(distanceToCenter), 1e-4);
                return (1.0 - smoothstep(halfWidth - fw, halfWidth + fw, distanceToCenter)) * saturate(halfWidth * 2.0 / fw);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 world = i.positionWS.xz;
                float  x     = world.x - _RangeOrigin.x;
                float  z     = world.y - _RangeOrigin.z;

                // Sal: manchas amplias, apenas más frías, y grietas entre placas.
                float patches = ValueNoise(world * 0.05) * 0.65 + ValueNoise(world * 0.17) * 0.35;
                half3 color   = lerp(_Salt.rgb, _SaltShade.rgb, CrispStep(0.55, patches));
                float width   = 0.014 + 0.03 * ValueNoise(world * 0.35);
                float border  = SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, world / _CrackTile.xy).r * 0.5;
                float crack   = Stripe(border, width);
                crack        *= 1.0 - smoothstep(35.0, 90.0, distance(i.positionWS, _WorldSpaceCameraPos));
                color         = lerp(color, _Crack.rgb, crack);

                // Campo de tiro: dos líneas que cambian de color cada _Spacing metros, y una marca en cada cambio.
                float section = floor(x / _Spacing);
                float turn    = section - 4.0 * floor(section / 4.0);
                half3 side    = turn < 0.5 ? _LineA.rgb : turn < 1.5 ? _LineB.rgb : turn < 2.5 ? _LineC.rgb : _LineD.rgb;
                float lane    = lerp(_RangeLane.x, _RangeLane.y, smoothstep(_RangeLane.z, _RangeLane.w, x));
                color = lerp(color, side, Stripe(abs(abs(z) - lane), 0.09) * step(0.0, x));

                float toMark = abs(frac(x / _Spacing + 0.5) - 0.5) * _Spacing;
                float inside = step(abs(z), lane) * step(lane - 1.7, abs(z));
                color = lerp(color, _Ink.rgb, Stripe(toMark, 0.05) * inside * step(1.0, x));

                // Zona de seguridad: círculo de trazos alrededor del lanzador.
                float2 toCannon = world - _CannonPosition.xz;
                float  dash     = step(frac(atan2(toCannon.y, toCannon.x) * 14.0 / TWO_PI), 0.6);
                color = lerp(color, _LineB.rgb, Stripe(abs(length(toCannon) - 2.9), 0.1) * dash);

                color = ToonLighting(color, i.positionWS, float3(0, 1, 0), _ShadowTint.rgb, 1, 0);
                return half4(ApplyHaze(color, i.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
