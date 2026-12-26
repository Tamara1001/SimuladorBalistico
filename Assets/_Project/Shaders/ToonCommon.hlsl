#ifndef BALLISTIC_TOON_COMMON_INCLUDED
#define BALLISTIC_TOON_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
}

// Escalón con el borde suavizado al ancho de un píxel: tono plano sin dientes de sierra.
float CrispStep(float edge, float value)
{
    float w = max(fwidth(value), 1e-4);
    return smoothstep(edge - w, edge + w, value);
}

// Tres tonos: sombra, medio y luz. La sombra proyectada se suma como un tono más.
half3 ToonLighting(half3 albedo, float3 positionWS, float3 normalWS, half3 shadowTint, half midTone, half specular)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light  light       = GetMainLight(shadowCoord);

    half ndl    = dot(normalWS, light.direction);
    half lit    = CrispStep(0.05, ndl) * step(0.5, light.shadowAttenuation);
    half bright = CrispStep(0.55, ndl) * lit;

    half3 shadowColor = albedo * shadowTint;
    half3 midColor    = albedo * lerp(shadowTint, half3(1, 1, 1), midTone);
    half3 color       = lerp(shadowColor, midColor, lit);
    color             = lerp(color, albedo, bright);

    half3 viewDir = GetWorldSpaceNormalizeViewDir(positionWS);
    half3 halfDir = normalize(light.direction + viewDir);
    half  spec    = CrispStep(0.96, dot(normalWS, halfDir)) * lit * specular;

    return color * light.color + spec * light.color;
}

// Bruma: funde lo lejano con el color del horizonte. Mismos valores en todos los materiales.
half3  _HazeColor;
float4 _HazeRange; // x = inicio, y = fin, z = máximo

half3 ApplyHaze(half3 color, float3 positionWS)
{
    float d = distance(positionWS, _WorldSpaceCameraPos);
    float t = saturate((d - _HazeRange.x) / max(_HazeRange.y - _HazeRange.x, 1.0)) * _HazeRange.z;
    return lerp(color, _HazeColor, t);
}

#endif
