// Asteroids: a scanned rock surface projected from three sides, so no texture seams on any shape.
Shader "RTS/Rock"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Colour", 2D) = "gray" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _MaskMap ("Mask (G occlusion, B roughness)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (0.62, 0.58, 0.55, 1)
        _Tiling ("Repeats per Unit", Float) = 0.045
        _BumpScale ("Normal Strength", Range(0, 3)) = 1.4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Tiling;
            half _BumpScale;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Fog.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 rock : TEXCOORD2;    // Object space at world scale, so the texture sticks to the rock
                float3 normalOS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                output.rock = input.positionOS.xyz * scale * _Tiling;
                output.normalOS = input.normalOS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalOS);
                float3 weight = pow(abs(n), 5);
                weight /= weight.x + weight.y + weight.z;
                float2 x = input.rock.zy, y = input.rock.xz, z = input.rock.xy;

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, x).rgb * weight.x
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, y).rgb * weight.y
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, z).rgb * weight.z;
                // A second, larger layer hides the repetition
                half3 large = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, y * 0.23 + 0.37).rgb;
                albedo *= lerp(1, saturate(dot(large, half3(0.33, 0.33, 0.33)) * 2.2), 0.55);
                half2 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, x).gb * weight.x
                           + SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, y).gb * weight.y
                           + SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, z).gb * weight.z;

                half3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, x), _BumpScale);
                half3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, y), _BumpScale);
                half3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, z), _BumpScale);
                float3 bumped = normalize(
                    float3(n.x, nx.y + n.y, nx.x + n.z) * weight.x +
                    float3(ny.x + n.x, n.y, ny.y + n.z) * weight.y +
                    float3(nz.x + n.x, nz.y + n.y, n.z) * weight.z);

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = normalize(TransformObjectToWorldNormal(bumped));
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.shadowMask = half4(1, 1, 1, 1);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * _BaseColor.rgb;
                surface.smoothness = (1 - mask.y) * 0.7;
                surface.occlusion = mask.x;
                surface.normalTS = half3(0, 0, 1);
                surface.alpha = 1;
                return half4(UniversalFragmentPBR(lighting, surface).rgb * RtsFogLight(input.positionWS.xz), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
