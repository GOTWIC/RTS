// A plane under the battlefield: a faint grid for orientation, the map edge, and the dark of the unexplored.
Shader "RTS/MapOverlay"
{
    Properties
    {
        _GridColor ("Grid", Color) = (0.45, 0.62, 0.85, 0.05)
        _BorderColor ("Border", Color) = (0.9, 0.55, 0.25, 0.7)
        _GridSize ("Grid Cell", Float) = 100
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }
        Pass
        {
            Name "Overlay"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Fog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GridColor;
                half4 _BorderColor;
                float _GridSize;
            CBUFFER_END
            float _RtsMapHalf;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Lines(float2 p, float cell)
            {
                float2 q = p / cell;
                float2 width = fwidth(q);
                float2 d = abs(frac(q - 0.5) - 0.5) / max(width, 1e-5);
                // Fades out before the lines get closer than a few pixels
                return saturate(1.2 - min(d.x, d.y)) * saturate(1.0 - max(width.x, width.y) * 9.0);
            }

            half4 Over(half4 top, half4 bottom)
            {
                half a = top.a + bottom.a * (1 - top.a);
                return half4((top.rgb * top.a + bottom.rgb * bottom.a * (1 - top.a)) / max(a, 1e-4), a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float outside = max(abs(p.x), abs(p.y)) - _RtsMapHalf;
                half2 fog = RtsFogAt(clamp(p, -_RtsMapHalf, _RtsMapHalf));
                half seen = smoothstep(0.15, 0.85, fog.x);
                half dark = lerp(lerp(0.66, 0.42, fog.y), 0.0, seen);
                half4 color = half4(0.002, 0.004, 0.008, max(dark, saturate(outside / 60.0) * 0.8));

                if (outside < 0)
                {
                    float grid = max(Lines(p, _GridSize), Lines(p, _GridSize * 5) * 1.6);
                    color = Over(half4(_GridColor.rgb, _GridColor.a * grid * lerp(0.6, 1, seen)), color);
                }
                float edge = 1.0 - smoothstep(0.8, 0.8 + fwidth(outside) * 1.5, abs(outside));
                float glow = exp(-abs(outside) / 14.0) * 0.25;
                color = Over(half4(_BorderColor.rgb, _BorderColor.a * saturate(edge + glow)), color);
                return color;
            }
            ENDHLSL
        }
    }
}
