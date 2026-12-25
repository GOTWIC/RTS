// Fog of war as seen by the player. FogView sets the globals; without it everything is visible.
#ifndef RTS_FOG_INCLUDED
#define RTS_FOG_INCLUDED

TEXTURE2D(_RtsFogTexture); SAMPLER(sampler_RtsFogTexture);
float4 _RtsFog; // x = 1 / map size, w = 1 when active

// x = visible now, y = explored
half2 RtsFogAt(float2 xz)
{
    if (_RtsFog.w < 0.5) { return half2(1, 1); }
    return SAMPLE_TEXTURE2D_LOD(_RtsFogTexture, sampler_RtsFogTexture, xz * _RtsFog.x + 0.5, 0).rg;
}

// How brightly something outside the player's sight is shown
half RtsFogLight(float2 xz)
{
    half2 fog = RtsFogAt(xz);
    return lerp(lerp(0.12, 0.34, fog.y), 1, smoothstep(0.15, 0.85, fog.x));
}
#endif
