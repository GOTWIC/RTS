// The bubble around a base or a shield ship. A faint outline shows that it is there; where something hits it,
// energy flares up around the point of contact and runs outwards.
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
            #include "Construction.hlsl"
            #include "Fog.hlsl"

            #define HITS 16
            float4 _ShieldColor;       // a = strength at rest
            float4 _ShieldHits[HITS];  // Direction from the middle, as long as the hit is strong; seconds since the hit
            float4 _ShieldState;       // x = share of hit points left, y = radius, z = number of hits

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                o.local = positionOS.xyz;
                return o;
            }

            // Distance to the nearest edge of a hexagon: 0 at the edge, 0.5 in the middle
            float CellEdge(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float4 middle = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
                float4 h = float4(p - middle.xy * s, p - (middle.zw + 0.5) * s);
                float2 inside = abs(dot(h.xy, h.xy) < dot(h.zw, h.zw) ? h.xy : h.zw);
                return 0.5 - max(dot(inside, s * 0.5), inside.x);
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 p = normalize(input.local);
                float radius = _ShieldState.y;
                half facing = abs(dot(normalize(input.normalWS), normalize(_WorldSpaceCameraPos - input.positionWS)));
                half rim = pow(saturate(1.0 - facing), 3.5);
                // Slow currents in the film, like on a soap bubble
                float drift = Noise(p * 3.0 + float3(0.0, _Time.y * 0.12, _Time.y * 0.07));
                half rest = rim * (0.55 + 0.5 * drift) + 0.035 * drift * drift;

                half3 light = 0;
                for (int i = 0; i < (int)_ShieldState.z; i++)
                {
                    float age = _ShieldHits[i].w;
                    if (age > 1.3) { continue; }
                    float strength = length(_ShieldHits[i].xyz);
                    float3 d = _ShieldHits[i].xyz / max(strength, 1e-4);
                    float away = acos(clamp(dot(p, d), -1.0, 1.0)) * radius; // In world units along the surface
                    float reach = 7.0 + 6.0 * strength;
                    if (away > reach * 3.6) { continue; }
                    float fade = 1.0 - age / 1.3;

                    // A flat piece of the surface around the contact
                    float3 t = normalize(cross(d, abs(d.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), b = cross(d, t);
                    float2 plane = float2(dot(p, t), dot(p, b)) * radius;
                    float edge = CellEdge(plane / 1.9);
                    half web = 1.0 - smoothstep(0.02, 0.05 + fwidth(edge) * 1.2, edge);
                    float wander = Noise(float3(plane * 0.24, age * 2.2 + i * 3.7));
                    half threads = pow(saturate(1.0 - abs(wander * 2.0 - 1.0) * 1.5), 5.0);

                    float x = away / reach;
                    half spot = exp(-x * x * 2.6) * fade * fade;
                    float front2 = (away - age * reach * 2.7) / (1.3 + age * 2.2);
                    half wave = exp(-front2 * front2) * fade * fade * exp(-x * 0.8);
                    half burst = exp(-away * away * 0.09) * pow(fade, 9.0);
                    half glow = spot * (0.16 + 0.55 * web + 0.9 * threads) + wave * (0.22 + 0.5 * web + 0.3 * threads);
                    light += _ShieldColor.rgb * glow * (0.5 + 0.7 * strength) * 1.5 + lerp(_ShieldColor.rgb, 1.0, 0.65) * burst * (0.8 + strength);
                }
                half3 color = _ShieldColor.rgb * (rest * _ShieldColor.a * (0.45 + 0.55 * _ShieldState.x)) + light;
                // The far side shows through the near one
                color *= front ? 1.0 : 0.45;
                return half4(color * RtsFogLight(input.positionWS.xz), 0);
            }
            ENDHLSL
        }
    }
}
