// Billboards and flat map marks, read straight from a buffer that QuadBatch fills. Matches QuadBatch.Quad.
#ifndef RTS_QUADS_INCLUDED
#define RTS_QUADS_INCLUDED

struct Quad
{
    float3 position;
    float rotation;
    float2 size;
    float kind;
    float progress;
    float4 color;
    float3 axis;
    float seed;
};

StructuredBuffer<Quad> _Quads;

static const float2 QuadCorners[6] =
{
    float2(-1, -1), float2(-1, 1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(1, -1)
};
#endif
