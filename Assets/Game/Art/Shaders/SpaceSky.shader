// Skybox from NASA's star map, with soft coloured gas clouds on top. The camera of a strategy game looks down,
// so the map is turned to put the Milky Way below the battlefield.
Shader "RTS/SpaceSky"
{
    Properties
    {
        _StarMap ("Star Map (equirectangular)", 2D) = "black" {}
        _Exposure ("Star Brightness", Range(0, 8)) = 0.8
        _CloudColorA ("Gas Colour A", Color) = (0.05, 0.16, 0.30, 1)
        _CloudColorB ("Gas Colour B", Color) = (0.28, 0.08, 0.16, 1)
        _CloudStrength ("Gas Strength", Range(0, 1)) = 0.35
        _Seed ("Gas Seed", Float) = 3
        _Tilt ("Map Rotation", Vector) = (62, 25, 20, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_StarMap); SAMPLER(sampler_StarMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _StarMap_TexelSize;
                half4 _CloudColorA, _CloudColorB;
                float4 _Tilt;
                half _Exposure, _CloudStrength;
                float _Seed;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            float3 Turn(float3 v, float3 degrees)
            {
                float3 s, c;
                sincos(radians(degrees), s, c);
                v = float3(v.x, v.y * c.x - v.z * s.x, v.y * s.x + v.z * c.x);
                v = float3(v.x * c.y + v.z * s.y, v.y, -v.x * s.y + v.z * c.y);
                return float3(v.x * c.z - v.y * s.z, v.x * s.z + v.y * c.z, v.z);
            }

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float Fractal(float3 p)
            {
                float sum = 0, size = 0.5;
                for (int i = 0; i < 5; i++) { sum += size * Noise(p); p = p * 2.03 + 11.7; size *= 0.5; }
                return sum;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.direction);
                float3 m = Turn(d, _Tilt.xyz);
                float2 uv = float2(atan2(m.z, m.x) * INV_TWO_PI + 0.5, asin(clamp(m.y, -1, 1)) * INV_PI + 0.5);
                // One fixed level: derivatives jump where the map wraps around
                half3 stars = SAMPLE_TEXTURE2D_LOD(_StarMap, sampler_StarMap, uv, 0).rgb * _Exposure;

                float3 p = d * 1.7 + _Seed;
                float warp = Fractal(p * 1.3);
                float gas = smoothstep(0.42, 0.85, Fractal(p + warp * 1.6));
                float dust = smoothstep(0.35, 0.7, Fractal(p * 2.1 - warp));
                half3 color = lerp(_CloudColorA.rgb, _CloudColorB.rgb, saturate(warp * 1.7 - 0.35));
                stars *= 1 - 0.6 * gas * dust;
                return half4(stars + color * (gas * (1 - 0.7 * dust) * _CloudStrength), 1);
            }
            ENDHLSL
        }
    }
}
