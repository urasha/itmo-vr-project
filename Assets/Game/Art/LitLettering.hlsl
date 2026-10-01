#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Matte paint, no emission/specular. Both sides support existing double-sided lettering.
half3 LetterLight(Light light, half3 normalWS)
{
    return light.color * (light.distanceAttenuation * light.shadowAttenuation * abs(dot(normalWS, light.direction)));
}
half3 LetterLighting(float3 positionWS, half3 normalWS, float4 positionCS, half3 vertexLighting)
{
    half3 result = max(0, SampleSH(normalWS)) + LetterLight(GetMainLight(), normalWS);
    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        result += LetterLight(GetAdditionalLight(lightIndex, positionWS), normalWS);
    }
    #endif
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        result += LetterLight(GetAdditionalLight(lightIndex, positionWS), normalWS);
    LIGHT_LOOP_END
    #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    result += vertexLighting;
    #endif
    return result;
}
