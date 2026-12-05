#ifndef ISLAND_WILLOWFORD_SKY_INCLUDED
#define ISLAND_WILLOWFORD_SKY_INCLUDED
TEXTURE2D(_SkyMap);
SAMPLER(sampler_SkyMap);

// Red and green contain the cloud mask and its light. Blue contains two stationary ridgelines.
half3 WillowfordSky(float3 direction, float seconds)
{
    float u = atan2(direction.z, direction.x) * 0.15915494 + 0.5;
    float v = clamp(direction.y * 1.14 + 0.165, 0.002, 0.998);
    half2 cloud = SAMPLE_TEXTURE2D(_SkyMap, sampler_SkyMap, float2(u + seconds * (0.20 / 360.0), v)).rg;
    half ridge = SAMPLE_TEXTURE2D(_SkyMap, sampler_SkyMap, float2(u, v)).b;
    half3 sky = lerp(half3(.69,.84,.89), half3(.22,.56,.82), smoothstep(.02,.71,direction.y));
    half3 cloudColor = lerp(half3(.70,.79,.84), half3(1,.965,.87), cloud.g);
    sky = lerp(sky, cloudColor, cloud.r * .94);
    sky = lerp(sky, half3(.49,.68,.75), saturate(ridge / .46));
    sky = lerp(sky, half3(.34,.53,.58), saturate((ridge - .46) / .54));
    return sky;
}
#endif
