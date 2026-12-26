// The part of a ship, turret or structure that is still to be built: see-through, with bright outlines. Also a cloaked
// ship as its own side sees it: a faint shape of bent light. Drawn on top
// of RTS/Hull, which shows the finished part of the same mesh.
Shader "RTS/Hologram"
{
    Properties
    {
        _BaseMap ("Base Colour", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BuildMin ("Lowest Point", Float) = -3
        _BuildMax ("Highest Point", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Construction.hlsl"
            #include "Fog.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _BuildMin;
                float _BuildMax;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceTeamColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceState)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 state = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceState);
                float built = state.y;
                half3 team = UNITY_ACCESS_INSTANCED_PROP(Props, _InstanceTeamColor).rgb;
                float edge = BuildEdge(input.positionOS, built, _BuildMin, _BuildMax);
                bool cloaked = state.w > 0.0;
                clip(cloaked ? state.w - CloakEdge(input.positionOS) : -edge);

                float3 normal = normalize(input.normalWS);
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                half rim = pow(saturate(1.0 - abs(dot(normal, view))), 2.0);
                // Edges of the shape, and the seams between its plates
                half crease = smoothstep(0.12, 0.9, length(fwidth(normal)));
                half2 seam = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv)).xy;
                half plates = smoothstep(0.18, 0.6, length(seam));
                if (cloaked)
                {
                    half bend = 0.6 + 0.4 * sin(dot(input.positionWS, float3(1.7, 2.3, 1.1)) * 1.4 - _Time.y * 2.2);
                    half3 glass = lerp(half3(0.35, 0.7, 0.95), team, 0.45) * (0.035 + rim * 0.5 * bend + crease * 0.16 + plates * 0.05);
                    return half4(glass * RtsFogLight(input.positionWS.xz), 0.12 + rim * 0.12);
                }
                // A slow sweep of light upwards
                float height = saturate((input.positionOS.y - _BuildMin) / max(_BuildMax - _BuildMin, 0.001));
                half sweep = pow(saturate(1.0 - abs(frac(_Time.y * 0.35) * 1.4 - 0.2 - height) * 6.0), 2.0);
                half lines = 0.85 + 0.15 * sin(input.positionWS.y * 38.0 - _Time.y * 5.0);

                half3 color = lerp(half3(0.25, 0.68, 1.0), team, 0.35);
                half strength = (0.07 + rim * 0.55 + crease * 0.75 + plates * 0.22 + sweep * 0.25) * lines;
                strength *= saturate(0.25 + built * 14.0);
                half3 light = color * strength * 1.35 + half3(1.0, 0.62, 0.25) * (2.2 * saturate(1.0 + edge * 22.0));
                return half4(light * RtsFogLight(input.positionWS.xz), saturate(0.10 + strength * 0.35));
            }
            ENDHLSL
        }
    }
}
