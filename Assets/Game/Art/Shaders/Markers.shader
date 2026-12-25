// Interface marks in the world: selection rings, capture progress, health bars, order pings, rally lines and
// unit icons for the far zoom. Every shape is computed, so edges stay sharp at every distance.
Shader "RTS/Markers"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Markers"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Quads.hlsl"

            #define RING 0
            #define ARC 1
            #define BAR 2
            #define PING 3
            #define LINE_MARK 4
            #define DISC 5
            #define SELECTION 6
            #define ICON 7
            #define SECTOR 8

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float4 color : TEXCOORD1;
                nointerpolation float4 data : TEXCOORD2; // kind, progress, seed, rotation
                nointerpolation float2 size : TEXCOORD3;
            };

            Varyings Vert(uint vertex : SV_VertexID, uint instance : SV_InstanceID)
            {
                Quad q = _Quads[instance];
                float2 corner = QuadCorners[vertex];
                float3 world = q.position;
                if (q.kind == BAR || q.kind == ICON)
                {
                    world += UNITY_MATRIX_V[0].xyz * corner.x * q.size.x + UNITY_MATRIX_V[1].xyz * corner.y * q.size.y;
                }
                else if (q.kind == LINE_MARK)
                {
                    float3 along = normalize(q.axis);
                    float3 side = float3(along.z, 0, -along.x);
                    world += side * corner.x * q.size.x + along * corner.y * q.size.y;
                }
                else
                {
                    world += float3(corner.x, 0, corner.y) * q.size.x;
                }
                Varyings o;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = corner;
                o.color = q.color;
                o.data = float4(q.kind, q.progress, q.seed, q.rotation);
                o.size = q.size;
                return o;
            }

            // 1 inside a band of the given half width around zero, with a one pixel soft edge
            float Band(float distance, float halfWidth)
            {
                float pixel = fwidth(distance);
                // Never thinner than about a pixel and a half, dimmer instead
                float width = max(halfWidth, pixel * 0.75);
                return (1.0 - smoothstep(width - pixel * 0.5, width + pixel, abs(distance))) * saturate(halfWidth / width + 0.35);
            }

            float Triangle(float2 p, float size)
            {
                // Points up, slightly notched at the back
                float d = max(abs(p.x) * 1.9 + p.y * 0.85, -p.y - 0.55 + abs(p.x) * 0.7) - size;
                return d;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int kind = (int)(input.data.x + 0.5);
                float progress = input.data.y, seed = input.data.z;
                float2 uv = input.uv;
                float r = length(uv) * input.size.x;
                float angle = atan2(uv.x, uv.y);
                half4 color = input.color;

                if (kind == RING)
                {
                    float width = input.size.y;
                    color.a *= Band(r - (input.size.x - width * 2.0), width);
                    if (seed > 0.5) { color.a *= smoothstep(-0.1, 0.1, sin(angle * seed + _Time.y)); }
                }
                else if (kind == ARC)
                {
                    float width = input.size.y;
                    float band = Band(r - (input.size.x - width * 2.0), width);
                    float turn = frac(angle / TWO_PI);
                    color.a *= band * (turn <= progress ? 1.0 : 0.16);
                }
                else if (kind == BAR)
                {
                    float2 p = uv * input.size;
                    float2 pixel = fwidth(p);
                    float2 inside = input.size - abs(p);
                    float frame = saturate(min(inside.x / pixel.x, inside.y / pixel.y));
                    float inner = saturate(min(inside.x / pixel.x, inside.y / pixel.y) - 1.0);
                    float filled = step(uv.x * 0.5 + 0.5, progress);
                    half3 fill = color.rgb * (0.85 + 0.25 * uv.y);
                    color.rgb = lerp(half3(0.01, 0.012, 0.016), fill, inner * filled);
                    color.a *= frame * lerp(0.72, 1.0, inner * filled);
                }
                else if (kind == PING)
                {
                    // A circle that grows out of the spot, light at its middle, and fades
                    float t = 1.0 - pow(1.0 - progress, 2.2);
                    float radius = input.size.x * lerp(0.06, 0.93, t);
                    float ring = Band(r - radius, input.size.x * lerp(0.07, 0.022, t));
                    float inside = saturate(1.0 - r / max(radius, 0.001));
                    float veil = r < radius ? 0.10 + 0.22 * pow(1.0 - inside, 3.0) : 0.0;
                    float core = exp(-pow(r / (input.size.x * 0.10), 2.0)) * (1.0 - t);
                    color.a *= saturate(ring + veil + core) * (1.0 - progress * progress);
                }
                else if (kind == LINE_MARK)
                {
                    float along = (uv.y * 0.5 + 0.5) * input.size.y * 2.0;
                    float dash = smoothstep(0.42, 0.46, abs(frac((along - _Time.y * 14.0) / 12.0) - 0.5) + 0.2);
                    color.a *= dash * (1.0 - smoothstep(0.55, 1.0, abs(uv.x)));
                }
                else if (kind == DISC)
                {
                    float d = saturate(1.0 - length(uv));
                    color.a *= d * d * (3.0 - 2.0 * d);
                }
                else if (kind == SELECTION)
                {
                    float width = input.size.y;
                    float ring = Band(r - (input.size.x - width * 2.0), width);
                    float glow = exp(-abs(r - (input.size.x - width * 2.0)) / (width * 2.5)) * 0.2;
                    // Gone before the edge of the quad
                    glow *= saturate((1.0 - length(uv)) * input.size.x / max(width, 0.001));
                    color.a *= saturate(ring + glow);
                }
                else if (kind == ICON)
                {
                    float s, c;
                    sincos(input.data.w, s, c);
                    float2 p = float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
                    // Small ships are arrows, large ones diamonds, conquerors squares
                    float d = seed < 1.5 ? Triangle(p, 0.5) : seed < 3.5 ? abs(p.x) * 1.25 + abs(p.y) * 0.8 - 0.62 : max(abs(p.x), abs(p.y)) - 0.52;
                    float pixel = fwidth(d);
                    float shape = 1.0 - smoothstep(-pixel, pixel, d);
                    float outline = 1.0 - smoothstep(-pixel, pixel, d - 0.17);
                    color.rgb = lerp(half3(0.0, 0.0, 0.0), color.rgb * 1.15, shape);
                    color.a *= outline * lerp(0.7, 1.0, shape);
                }
                else if (kind == SECTOR)
                {
                    // Where a ship can shoot: progress = half the angle as a share of a half turn, seed = shortest range as a share
                    float width = input.size.y, reach = input.size.x - width * 2.0, nearest = seed * reach;
                    float half_ = progress * PI;
                    float away = abs(atan2(sin(angle - input.data.w), cos(angle - input.data.w)));
                    bool whole = progress > 0.995;
                    float side = whole ? -1e4 : r * sin(clamp(away - half_, -HALF_PI, HALF_PI));
                    bool inside = r < reach && r > nearest && side < 0.0;
                    float fill = inside ? 0.09 + 0.16 * smoothstep(0.6, 1.0, r / reach) : 0.0;
                    float lines = 0.0;
                    if (whole || away < half_) { lines = max(Band(r - reach, width), nearest > 0.0 ? Band(r - nearest, width) * 0.8 : 0.0); }
                    if (!whole && r < reach && r > nearest) { lines = max(lines, Band(side, width) * 0.7); }
                    color.a *= saturate(fill + lines);
                }
                clip(color.a - 0.003);
                return color;
            }
            ENDHLSL
        }
    }
}
