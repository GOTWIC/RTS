// One end of a wormhole: a whirl of glowing gas around a funnel that leads out of this space.
Shader "RTS/Wormhole"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Wormhole"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Construction.hlsl"
            #include "Fog.hlsl"

            float4 _WormholeState; // x = how far it is open, y = seed

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 plane : TEXCOORD0; // 1 at the edge of the funnel
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.plane = positionOS.xz;
                return o;
            }

            float Layers(float3 p) { return Noise(p) * 0.55 + Noise(p * 2.3 + 7.0) * 0.3 + Noise(p * 5.1 + 3.0) * 0.15; }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.plane), time = _Time.y, seed = _WormholeState.y;
                float open = _WormholeState.x, depth = -log(max(r, 0.02)); // 0 at the edge, grows into the funnel
                // Everything turns, faster the further in, and is drawn into the hole
                float angle = atan2(input.plane.y, input.plane.x) + depth * 2.1 - time * (0.55 + 0.25 * saturate(depth));
                float2 around = float2(cos(angle), sin(angle));
                float flow = depth * 1.6 - time * 0.9;
                float gas = Layers(float3(around * 2.2, flow + seed));
                float fine = Layers(float3(around * 6.0, flow * 2.4 + seed + 20.0));
                half threads = pow(saturate(1.0 - abs(fine * 2.0 - 1.0) * 1.7), 3.0);
                half arms = smoothstep(0.42, 0.72, gas);

                half outside = 1.0 - smoothstep(1.0, 1.42, r);
                half inside = smoothstep(1.02, 0.86, r);
                half edge = exp(-pow((r - 0.98) * 13.0, 2.0));
                half core = exp(-r * r * 90.0);

                half3 violet = half3(0.30, 0.07, 0.95), cyan = half3(0.12, 0.62, 1.0);
                half3 tone = lerp(violet, cyan, saturate(gas * 1.6 - 0.45));
                half3 light = tone * (arms * arms * 0.34 + threads * 0.42) * lerp(outside * outside, 0.12 + 0.88 * r * r, inside);
                light += lerp(violet, half3(0.75, 0.85, 1.0), 0.6) * edge * (0.10 + 0.55 * threads * arms + 0.16 * arms);
                // Light from the other side
                light += lerp(cyan, 1.0, 0.55) * (core * 1.3 + exp(-r * 8.0) * 0.32 * (0.4 + 1.2 * threads));
                half alpha = saturate(inside * 0.96 + outside * (arms * 0.35 + edge * 0.5));

                half shown = saturate(open * 1.5);
                light *= shown + 2.2 * (1.0 - open) * step(0.01, open);
                return half4(light * RtsFogLight(input.positionWS.xz), alpha * shown);
            }
            ENDHLSL
        }
    }
}
