#ifndef TEST3D_WIND_COMMON_INCLUDED
#define TEST3D_WIND_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Gio chung cho cay va co: cung huong, cung nhip manh / yeu
static const float3 WIND_DIRECTION = float3(0.94, 0, 0.34);

// 0.35..1, len xuong cham: luc gio nhe luc gio manh. Vat cach xa nhau lech pha -> gio nhu luot qua san
float GetWindGust(float3 originWS)
{
    float phase = dot(originWS.xz, WIND_DIRECTION.xz) * 0.06;
    float wave = sin(_Time.y * 0.45 - phase) * 0.6 + sin(_Time.y * 0.83 - phase * 1.7) * 0.4;
    return 0.675 + 0.325 * wave;
}

// Anh sang khuech tan don gian (khong bong loang): den mat troi + bong, ambient, den phu ban dem.
// translucency: phan sang xuyen qua tu mat sau (la, vai mong)
half3 ShadeDiffuse(half3 albedo, float3 positionWS, float4 positionCS, half3 normalWS, half translucency)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = normalWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);

    Light mainLight = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half facing = dot(normalWS, mainLight.direction);
    half diffuse = saturate(facing) + saturate(-facing) * translucency;
    half3 lighting = mainLight.color * (diffuse * mainLight.shadowAttenuation) + SampleSH(normalWS);

#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        half lightFacing = dot(normalWS, light.direction);
        half lightDiffuse = saturate(lightFacing) + saturate(-lightFacing) * translucency;
        lighting += light.color * (light.distanceAttenuation * light.shadowAttenuation * lightDiffuse);
    LIGHT_LOOP_END
#endif

    return albedo * lighting;
}

// ShadowCaster: URP dat _LightDirection cho mat troi, _LightPosition cho den cot (spot)
float3 _LightDirection;
float3 _LightPosition;

float4 GetShadowPositionCS(float3 positionWS, float3 normalWS)
{
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
}

#endif
