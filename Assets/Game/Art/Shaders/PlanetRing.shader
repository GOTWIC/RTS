// The ring of a gas giant: a flat disc with procedural bands, in the shadow of its planet and hidden behind it.
Shader "RTS/PlanetRing"
{
    Properties
    {
        _Color ("Colour", Color) = (0.88, 0.83, 0.76, 1)
        _Brightness ("Brightness", Range(0, 2)) = 0.4
        _Radius ("Planet Radius on the Mesh", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-110" }
        Pass
        {
            Name "Ring"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Planet.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Brightness;
                float _Radius;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                float3 place = input.positionWS - PlanetCenter(), from = _WorldSpaceCameraPos - PlanetCenter();
                float radius = length(UNITY_MATRIX_M._m00_m10_m20) * _Radius, r = length(place) / radius;
                half density = RingDensity(r, fwidth(r));

                float3 toPlace = place - from;
                float reach = length(toPlace);
                float3 ray = toPlace / reach;
                float along = dot(from, ray), miss = length(from - ray * along);
                float enter = -along - sqrt(max(0, radius * radius - miss * miss));
                if (enter < reach) { density *= 1 - saturate((radius - miss) / max(fwidth(miss), 1e-3) + 0.5); }

                Light sun = GetMainLight();
                half3 sunColor = sun.color / max(0.01, max(sun.color.r, max(sun.color.g, sun.color.b)));
                float toward = dot(place, sun.direction), off = length(place - sun.direction * toward);
                half shadow = toward < 0 ? smoothstep(radius * 0.985, radius * 1.015, off) : 1;
                // Seen from the lit side it is brighter than against the light
                half side = dot(sun.direction, PlanetAxis()) * dot(-ray, PlanetAxis()) > 0 ? 1 : 0.45;
                half3 color = _Color.rgb * (lerp(0.45, 1.05, RingNoise(r * 17)) + 0.35 * (RingNoise(r * 61 + 3) - 0.5)) * sunColor * (shadow * side);
                half alpha = density * _Color.a;
                return half4(color * alpha * _Brightness, alpha);
            }
            ENDHLSL
        }
    }
}
