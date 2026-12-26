// How far something under construction has come. Shared by the finished hull and the outline of what is still missing.
#ifndef RTS_CONSTRUCTION_INCLUDED
#define RTS_CONSTRUCTION_INCLUDED

float Hash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float Noise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                     lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                     lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

// Things are plated from the bottom up along a ragged edge. Positive below that edge, as a share of the height.
float BuildEdge(float3 positionOS, float built, float lowest, float highest)
{
    if (built >= 1.0) { return 1.0; }
    float height = saturate((positionOS.y - lowest) / max(highest - lowest, 0.001));
    return built * 1.1 - height - 0.1 * Noise(positionOS * 4.0);
}

// Where a cloak is through first. It covers everything at 1.
float CloakEdge(float3 positionOS) { return 0.03 + 0.94 * (Noise(positionOS * 1.6) * 0.7 + Noise(positionOS * 6.0) * 0.3); }
#endif
