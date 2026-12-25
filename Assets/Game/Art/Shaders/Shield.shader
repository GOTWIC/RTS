// The dome over a base: nearly invisible until something hits it, then waves run over its cells.
Shader "RTS/Shield"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "Shield"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Fog.hlsl"

            float4 _ShieldColor;    // a = strength at rest
            float4 _ShieldHits[6];  // Direction from the middle of the dome, seconds since the hit
            float _ShieldPower;     // Share of hit points left

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dome : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.dome = positionOS.xyz;
                return o;
            }

            // Distance to the nearest edge of a hexagon (0 at the edge, 0.5 in the middle), and an id per cell
            float3 Cells(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 middle = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - middle.xy * s, p - (middle.zw + 0.5) * s);
                bool first = dot(h.xy, h.xy) < dot(h.zw, h.zw);
                float2 inside = abs(first ? h.xy : h.zw);
                return float3(0.5 - max(dot(inside, s * 0.5), inside.x), first ? middle.xy : middle.zw + 0.5);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = normalize(input.dome);
                clip(p.y + 0.02);
                float3 cell = Cells(p.xz / (1.0 + p.y) * 13.0);
                float pixel = max(fwidth(cell.x), 1e-4);
                half web = 1.0 - smoothstep(0.03, 0.03 + pixel * 1.5, cell.x);
                half inner = pow(saturate(1.0 - cell.x * 2.0), 3.0);
                half random = frac(sin(dot(cell.yz, float2(12.99, 78.23))) * 43758.5);

                half rim = pow(saturate(1.0 - abs(dot(normalize(input.normalWS), normalize(_WorldSpaceCameraPos - input.positionWS)))), 3.0);
                half foot = pow(saturate(1.0 - p.y), 10.0);
                half rest = (rim * 0.55 + foot * 0.5) * (0.35 + 0.65 * web) + 0.05 * web;
                rest *= 0.8 + 0.2 * sin(_Time.y * 1.3 + random * 6.28);

                half waves = 0;
                for (int i = 0; i < 6; i++)
                {
                    float age = _ShieldHits[i].w;
                    if (age > 1.2) { continue; }
                    float away = acos(clamp(dot(p, normalize(_ShieldHits[i].xyz)), -1.0, 1.0));
                    float fade = 1.0 - age / 1.2;
                    float front = away - age * 0.75;
                    half wave = exp(-front * front * 160.0) * fade * fade * 0.7;
                    half burn = exp(-away * away * 90.0) * fade * fade * fade * 2.2;
                    waves += (wave + burn) * (0.25 + web * 1.1 + inner * 0.6) * (0.7 + 0.6 * random);
                }
                half3 color = _ShieldColor.rgb * (rest * _ShieldColor.a * (0.4 + 0.6 * _ShieldPower) + waves);
                color += waves * waves * 0.12;
                return half4(color * RtsFogLight(input.positionWS.xz), 0);
            }
            ENDHLSL
        }
    }
}
