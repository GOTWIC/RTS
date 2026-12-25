// All combat effects in one draw call: volumetric fire and smoke, glows, tracers, beams, exhausts and shock waves.
// Colours are premultiplied, so fire adds light while smoke covers what is behind it.
Shader "RTS/Effects"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Tiling Noise", 3D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Effects"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Quads.hlsl"

            #define GLOW 0
            #define FIRE 1
            #define SMOKE 2
            #define TRACER 3
            #define SHOCK 4
            #define BEAM 5
            #define EXHAUST 6

            TEXTURE3D(_Noise); SAMPLER(sampler_Noise);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float4 color : TEXCOORD1;
                nointerpolation float4 data : TEXCOORD2; // kind, progress, seed, softness
                nointerpolation float aspect : TEXCOORD3;
            };

            Varyings Vert(uint vertex : SV_VertexID, uint instance : SV_InstanceID)
            {
                Quad q = _Quads[instance];
                float2 corner = QuadCorners[vertex];
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 world = q.position;

                if (dot(q.axis, q.axis) > 1e-6)
                {
                    // Long side along the axis, turned towards the camera
                    float3 along = normalize(q.axis);
                    float3 side = cross(along, normalize(_WorldSpaceCameraPos - q.position));
                    side = normalize(dot(side, side) > 1e-6 ? side : right);
                    world += side * corner.x * q.size.x + along * corner.y * q.size.y;
                }
                else
                {
                    float s, c;
                    sincos(q.rotation, s, c);
                    float2 turned = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
                    world += (right * turned.x + up * turned.y) * q.size.x;
                }

                Varyings o;
                o.positionCS = TransformWorldToHClip(world);
                o.uv = corner;
                o.color = q.color;
                o.data = float4(q.kind, q.progress, q.seed, max(q.size.x, 0.05));
                o.aspect = q.size.y / max(q.size.x, 1e-4);
                return o;
            }

            float Fbm(float3 p)
            {
                float4 a = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, p, 0);
                float4 b = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, p * 2.7 + 0.31, 0);
                return a.r * 0.68 + b.g * 0.32;
            }

            // Colour of glowing gas, 0 = cold to 1 = white hot
            half3 Heat(half t)
            {
                half3 color = half3(smoothstep(0.08, 0.62, t), smoothstep(0.12, 1.05, t) * 0.72, smoothstep(0.55, 1.4, t) * 0.5);
                // Glowing soot is never pure red, and it goes dark before it would be
                color.g = max(color.g, color.r * 0.42);
                color.b = max(color.b, color.r * 0.16);
                return color * color * (0.05 + 3.9 * t * t);
            }

            // Marches through a unit sphere of noise. Fire turns to soot as it cools.
            half4 Cloud(float2 uv, float progress, float seed, half4 tint, bool fire, float jitter)
            {
                float r2 = dot(uv, uv);
                if (r2 >= 1.0) { return 0; }
                const int steps = 14;
                float depth = sqrt(1.0 - r2);
                float stepSize = 2.0 * depth / steps;
                float3 offset = float3(seed * 7.13, seed * 3.71 - progress * 0.35, seed * 5.37);
                float3 sun = mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz);

                float erosion = fire ? lerp(0.30, 0.86, pow(progress, 1.1)) : lerp(0.30, 0.82, progress);
                half3 light = 0;
                half through = 1;
                for (int i = 0; i < steps; i++)
                {
                    float3 p = float3(uv, depth - (i + 0.25 + jitter * 0.5) * stepSize);
                    float edge = dot(p, p);
                    float n = Fbm(p * 0.21 + offset);
                    float density = saturate((n * 1.9 - erosion - edge * 1.15) * 3.2);
                    if (density <= 0.001) { continue; }

                    // A second sample towards the sun tells how much smoke is in the way
                    float3 lit3 = p + sun * 0.3;
                    float shade = saturate((Fbm(lit3 * 0.21 + offset) * 1.9 - erosion - dot(lit3, lit3) * 1.15) * 3.2);
                    half lit = exp(-2.4 * shade);
                    half3 color = tint.rgb * (0.10 + 0.95 * lit) * _MainLightColor.rgb * 0.32;
                    float absorb = density * stepSize * (fire ? 3.4 : 2.3) * tint.a;
                    if (fire)
                    {
                        half cooling = 1.0 - smoothstep(0.0, 0.8, progress);
                        // Hot in the folds of the cloud, cooler where it bulges outwards
                        half heat = saturate((1.0 - n) * 0.55 + (1.0 - edge) * 0.6 + density * 0.1) * cooling;
                        color = color * 0.35 + Heat(heat * 1.1) * (0.8 + 0.9 * cooling * cooling);
                    }
                    half alpha = 1.0 - exp(-absorb);
                    light += through * alpha * color;
                    through *= 1.0 - alpha;
                }
                half fade = 1.0 - smoothstep(0.72, 1.0, progress);
                return half4(light, 1.0 - through) * fade;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                int kind = (int)(input.data.x + 0.5);
                float progress = saturate(input.data.y), seed = input.data.z;
                float2 uv = input.uv;
                float r = length(uv);
                half4 color = 0;

                if (kind == GLOW)
                {
                    half f = saturate(1.0 - r);
                    half core = f * f * f;
                    color.rgb = input.color.rgb * (core * core * 3.0 + core * 0.55) * input.color.a;
                }
                else if (kind == FIRE || kind == SMOKE)
                {
                    float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);
                    color = Cloud(uv, progress, seed, input.color, kind == FIRE, jitter);
                }
                else if (kind == TRACER)
                {
                    float across = saturate(1.0 - abs(uv.x));
                    // Bright head, fading tail
                    float along = smoothstep(-1.0, 0.75, uv.y) * (1.0 - smoothstep(0.82, 1.0, uv.y));
                    float body = across * across * along;
                    color.rgb = (input.color.rgb * body * 2.0 + pow(across, 6) * along * 2.5) * input.color.a;
                }
                else if (kind == SHOCK)
                {
                    float radius = lerp(0.15, 0.96, 1.0 - pow(1.0 - progress, 2.5));
                    float width = lerp(0.07, 0.016, progress);
                    float offset = (r - radius) / width;
                    float ring = exp(-offset * offset);
                    ring *= 0.6 + 0.8 * SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, float3(uv * 0.6, seed), 0).r;
                    color.rgb = input.color.rgb * ring * pow(1.0 - progress, 1.6) * input.color.a;
                }
                else if (kind == BEAM)
                {
                    float x = abs(uv.x);
                    float core = exp(-x * x * 120.0), glow = exp(-x * 5.0) * saturate(1.0 - x);
                    float flicker = 0.85 + 0.3 * SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, float3(uv.y * input.aspect * 0.02 - _Time.y * 3.0, seed, 0.5), 0).r;
                    float ends = smoothstep(1.0, 0.985, abs(uv.y));
                    color.rgb = (input.color.rgb * glow * 1.6 + (0.35 + 0.65 * input.color.rgb) * core * 7.0) * flicker * ends * input.color.a * (1.0 - progress);
                }
                else if (kind == EXHAUST)
                {
                    // Starts at the nozzle (uv.y = 1) and thins out behind the ship
                    // Clamped, because rounding at the edge can leave 0 to 1 and a negative base makes pow invalid
                    float t = saturate((1.0 - uv.y) * 0.5);
                    float turbulence = SAMPLE_TEXTURE3D_LOD(_Noise, sampler_Noise, float3(uv.x * 0.25, t * 0.7 - _Time.y * 2.2, seed), 0).r;
                    float width = lerp(0.62, 0.16, t) * (0.75 + 0.5 * turbulence);
                    float body = exp(-uv.x * uv.x / (width * width) * 2.6) * pow(1.0 - t, 2.2);
                    float core = exp(-uv.x * uv.x / (width * width * 0.1444) * 2.6) * pow(saturate(1.0 - t * 1.9), 2.0);
                    float start = smoothstep(0.0, 0.05, t);
                    color.rgb = (input.color.rgb * body * 1.5 + core * 3.2) * start * input.color.a;
                }

                // Fades where it meets a hull, so billboards never show a hard cut
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                float behind = scene - input.positionCS.w;
                clip(behind);
                color *= saturate(behind / (input.data.w * (kind == FIRE || kind == SMOKE ? 0.6 : 0.15)));
                // One invalid pixel would become a huge white spot in the bloom
                return min(max(color, 0.0), 60.0);
            }
            ENDHLSL
        }
    }
}
