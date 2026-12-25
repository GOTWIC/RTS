// Shared by a planet and its ring. Both are drawn on simple meshes; the exact shapes come from ray tracing.
#ifndef RTS_PLANET_INCLUDED
#define RTS_PLANET_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

Varyings Vert(float4 positionOS : POSITION)
{
    Varyings o;
    o.positionWS = TransformObjectToWorld(positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    return o;
}

float3 PlanetCenter() { return UNITY_MATRIX_M._m03_m13_m23; }
float3 PlanetAxis() { return normalize(UNITY_MATRIX_M._m01_m11_m21); }

float RingNoise(float x)
{
    float i = floor(x), f = frac(x);
    f = f * f * (3 - 2 * f);
    return lerp(frac(sin(i * 127.1) * 43758.5453), frac(sin((i + 1) * 127.1) * 43758.5453), f);
}

// How dense the ring is at a distance from the centre, both in planet radii. width: pixel size in the same unit
half RingDensity(float r, float width)
{
    float x = (r - 1.28) / (2.25 - 1.28);
    if (x < 0 || x > 1) { return 0; }
    half fine = saturate(1 - width * 60);
    half bands = 0.55 + 0.45 * RingNoise(x * 9) - 0.25 * RingNoise(x * 31 + 7);
    bands += fine * 0.35 * (RingNoise(x * 150) - 0.5) + fine * 0.2 * (RingNoise(x * 420) - 0.5);
    // The two gaps that make a ring system look like one
    bands *= 1 - 0.95 * smoothstep(0.018, 0.008, abs(x - 0.62));
    bands *= lerp(0.35, 1, smoothstep(0.10, 0.30, x));
    return saturate(bands) * smoothstep(0, 0.03, x) * smoothstep(1, 0.94, x);
}
#endif
