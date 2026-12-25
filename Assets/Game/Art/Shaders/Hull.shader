// Ships, turrets and stations: physically based surface from texture maps, plus per-instance team colour,
// battle damage and construction. Drawn with GPU instancing.
Shader "RTS/Hull"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Colour", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1
        _MaskMap ("Mask (R metal, G occlusion, B team, A smoothness)", 2D) = "white" {}
        [NoScaleOffset] _EmissionMap ("Emission", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Strength", Color) = (0, 0, 0, 1)
        _Metallic ("Metallic", Range(0, 1)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 1
        _OcclusionStrength ("Occlusion", Range(0, 1)) = 1
        _TeamStrength ("Team Colour Strength", Range(0, 1)) = 1

        [Header(Damage and construction)]
        _DamageScale ("Damage Pattern Size", Float) = 1.5
        _BuildMin ("Lowest Point", Float) = -3
        _BuildMax ("Highest Point", Float) = 3

        [Header(Without instancing)]
        _TeamColor ("Team Colour", Color) = (0.1, 0.55, 1, 1)
        _State ("Flash, Built, Damage", Vector) = (0, 1, 0, 0)

        // Imported models keep metal and occlusion in separate textures and have no team mask
        _RedIsTeam ("Red Parts Show the Team", Range(0, 1)) = 1
        [Toggle(_SEPARATE_MAPS)] _SeparateMaps ("Separate Metal and Occlusion Maps", Float) = 0
        [NoScaleOffset] _MetallicGlossMap ("Metal (R), Smoothness (A)", 2D) = "white" {}
        [NoScaleOffset] _OcclusionMap ("Occlusion (G)", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap);
        TEXTURE2D(_EmissionMap);
        TEXTURE2D(_MetallicGlossMap);
        TEXTURE2D(_OcclusionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _TeamColor;
            float4 _State;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _OcclusionStrength;
            half _TeamStrength;
            half _RedIsTeam;
            float _DamageScale;
            float _BuildMin;
            float _BuildMax;
        CBUFFER_END

        // Set per instance by the unit renderer
        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTeamColor) // a = 1 when set
            UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceState)     // x = hit flash, y = built, z = damage
        UNITY_INSTANCING_BUFFER_END(Props)

        half3 InstanceTeam()
        {
            #if defined(UNITY_INSTANCING_ENABLED)
                return UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceTeamColor).rgb;
            #else
                return _TeamColor.rgb;
            #endif
        }

        float3 InstanceState()
        {
            #if defined(UNITY_INSTANCING_ENABLED)
                return UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceState).xyz;
            #else
                return _State.xyz;
            #endif
        }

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

        // The ribs of a hull that has no plates yet: where the surface crosses a lattice.
        bool IsRib(float3 positionOS)
        {
            float cell = max((_BuildMax - _BuildMin) * 0.2, 0.5);
            float3 p = positionOS / cell + 0.13;
            float3 away = abs(frac(p) - 0.5);
            // A surface that lies inside a plane of the lattice would be filled completely
            float3 slope = fwidth(p);
            float3 rib = step(0.44, away) * step(max(slope.x, max(slope.y, slope.z)) * 0.12, slope);
            return rib.x + rib.y + rib.z > 0;
        }

        // Things under construction are plated from the bottom up along a ragged edge; above it only the ribs stand.
        // Returns the distance to that edge as a fraction of the height; clips what is not there yet.
        float ClipUnbuilt(float3 positionOS, float built)
        {
            if (built >= 1.0) { return 1.0; }
            float height = saturate((positionOS.y - _BuildMin) / max(_BuildMax - _BuildMin, 0.001));
            float edge = built * 1.1 - height - 0.1 * Noise(positionOS * 4.0);
            clip(edge < 0 && !IsRib(positionOS) ? -1 : 1);
            return edge;
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _SEPARATE_MAPS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #define _NORMALMAP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Fog.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = normals.normalWS;
                output.tangentWS = float4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 state = InstanceState();
                float edge = ClipUnbuilt(input.positionOS, state.y);
                half3 team = InstanceTeam();

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                half metallic, smoothness, occlusion, teamMask;
                #if defined(_SEPARATE_MAPS)
                    half4 metal = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, input.uv);
                    metallic = metal.r * _Metallic;
                    smoothness = metal.a * _Smoothness;
                    occlusion = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, input.uv).g;
                    teamMask = 0;
                #else
                    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, input.uv);
                    metallic = mask.r * _Metallic;
                    smoothness = mask.a * _Smoothness;
                    occlusion = mask.g;
                    teamMask = mask.b * _TeamStrength;
                #endif
                occlusion = lerp(1, occlusion, _OcclusionStrength);

                // Paint keeps the wear and dirt of the panel underneath
                half luminance = dot(albedo, half3(0.2126, 0.7152, 0.0722));
                albedo = lerp(albedo, team * saturate(luminance * 1.6 + 0.08), teamMask);

                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, input.uv).rgb * _EmissionColor.rgb;
                // Placeholder models have red paint and red lights: those show the owner's colour instead
                #if defined(_SEPARATE_MAPS)
                {
                    half painted = saturate((albedo.r - max(albedo.g, albedo.b) * 1.35) * 9.0) * _RedIsTeam;
                    albedo = lerp(albedo, team * (0.12 + 0.75 * albedo.r), painted);
                    half red = saturate((emission.r - max(emission.g, emission.b) * 1.35) * 6.0) * _RedIsTeam;
                    emission = lerp(emission, team * min(emission.r, 1.4), red);
                }
                #endif

                // Battle damage: soot spreads as hit points drop, with glowing metal in the deepest spots
                if (state.z > 0.01)
                {
                    float3 p = input.positionOS * _DamageScale;
                    float burn = Noise(p) * 0.6 + Noise(p * 2.7) * 0.28 + Noise(p * 7.1) * 0.12;
                    float amount = state.z * 0.75;
                    half soot = smoothstep(1.0 - amount - 0.12, 1.0 - amount + 0.1, burn);
                    // Glowing cracks run along the middle of the burnt areas
                    float crack = 1.0 - saturate(abs(Noise(p * 1.9 + 11.0) - 0.5) * 22.0);
                    half hot = soot * crack * smoothstep(0.25, 0.9, state.z) * smoothstep(0.35, 0.6, Noise(p * 0.8 + 5.0));
                    albedo *= lerp(1, 0.12, soot);
                    smoothness *= lerp(1, 0.35, soot);
                    emission = lerp(emission, 0, soot);
                    float flicker = 0.75 + 0.25 * sin(_Time.y * 7.0 + burn * 40.0);
                    emission += half3(1.0, 0.2, 0.03) * (hot * 2.6 * flicker);
                }

                if (edge < 0) { albedo = 0.3; metallic = 0.5; smoothness = 0.45; occlusion = 1; emission = team * 0.05; }

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                half3 normalWS = TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, input.normalWS));

                InputData lighting = (InputData)0;
                lighting.positionWS = input.positionWS;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = NormalizeNormalPerPixel(front ? normalWS : -normalWS);
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.shadowMask = half4(1, 1, 1, 1);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.preExposureMultiplier = GetPreExposureMultiplier();

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = metallic;
                surface.smoothness = smoothness;
                surface.occlusion = occlusion;
                surface.normalTS = normalTS;
                surface.alpha = 1;
                surface.emission = emission;

                half3 color = UniversalFragmentPBR(lighting, surface).rgb;
                // Navigation light along the outline, so the side is readable even on hulls without painted team areas
                half rim = pow(saturate(1.0 - dot(lighting.normalWS, lighting.viewDirectionWS)), 3.0);
                color += team * (rim * 0.32 + 0.015);
                color += half3(1.0, 0.85, 0.65) * state.x * 0.12;
                // Welding glow along the construction edge
                if (state.y < 1) { color += half3(1.0, 0.6, 0.2) * (3.0 * saturate(1.0 - abs(edge) * 25.0)); }
                return half4(color * RtsFogLight(input.positionWS.xz), 1);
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 direction = normalize(_LightPosition - positionWS);
                #else
                    float3 direction = _LightDirection;
                #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, direction)));
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipUnbuilt(input.positionOS, InstanceState().y);
                return 0;
            }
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

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipUnbuilt(input.positionOS, InstanceState().y);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // Read by ambient occlusion
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.positionOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ClipUnbuilt(input.positionOS, InstanceState().y);
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
