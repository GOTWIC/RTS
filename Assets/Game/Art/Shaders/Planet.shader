// A planet far below the battlefield, from real surface maps. Drawn on a slightly larger ball: the surface itself is
// found by ray tracing, so the edge is round and smooth at any size, and there is room for the glow of the air.
Shader "RTS/Planet"
{
    Properties
    {
        [MainTexture] _BaseMap ("Surface (equirectangular)", 2D) = "gray" {}
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Air ("Air Colour, Thickness in Alpha", Color) = (0.4, 0.6, 1, 0.02)
        _Relief ("Relief Strength", Range(0, 2)) = 1
        _Gas ("Gas Giant", Range(0, 1)) = 0
        _Brightness ("Brightness", Range(0, 2)) = 0.4
        _Ring ("Has Ring", Range(0, 1)) = 0
        _Radius ("Radius on the Mesh", Float) = 0.8
    }
    SubShader
    {
        // After the sky and all solid things, before the fog of war and the grid
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-120" }
        Pass
        {
            Name "Planet"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Planet.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint, _Air;
                half _Relief, _Gas, _Brightness, _Ring;
                float _Radius;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                float3 center = PlanetCenter(), ray = normalize(input.positionWS - _WorldSpaceCameraPos);
                float radius = length(UNITY_MATRIX_M._m00_m10_m20) * _Radius;
                float3 from = _WorldSpaceCameraPos - center;
                float along = dot(from, ray);
                float3 closest = from - ray * along;
                float miss = length(closest);
                float pixel = max(fwidth(miss), 1e-3);
                half cover = saturate((radius - miss) / pixel + 0.5);

                Light sun = GetMainLight();
                half3 sunColor = sun.color / max(0.01, max(sun.color.r, max(sun.color.g, sun.color.b)));

                float3 hit = from + ray * (-along - sqrt(max(0, radius * radius - miss * miss)));
                float3 n = normalize(hit);
                float3 o = normalize(mul((float3x3)UNITY_MATRIX_I_M, n));

                // Longitude jumps by one turn somewhere. Measured from two sides, one of the two slopes is right
                float2 uv = float2(atan2(o.z, o.x) * INV_TWO_PI, asin(clamp(o.y, -1, 1)) * INV_PI + 0.5);
                float other = frac(uv.x);
                float2 dx = float2(abs(ddx(uv.x)) < abs(ddx(other)) ? ddx(uv.x) : ddx(other), ddx(uv.y));
                float2 dy = float2(abs(ddy(uv.x)) < abs(ddy(other)) ? ddy(uv.x) : ddy(other), ddy(uv.y));
                half3 albedo = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx, dy).rgb * _Tint.rgb;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BaseMap, uv, dx, dy), _Relief);
                float3 east = normalize(mul((float3x3)UNITY_MATRIX_M, float3(-o.z, 0, o.x)) + 1e-5), north = normalize(cross(east, n));
                north *= sign(dot(north, PlanetAxis()) + 1e-5);
                float3 surface = normalize(n + east * bump.x + north * bump.y);

                float height = dot(n, sun.direction);
                // Air scatters light past the edge of the night; bare rock turns dark at once
                half soft = lerp(0.02, 0.22, saturate(_Air.a * 25 + _Gas));
                half lit = saturate((dot(surface, sun.direction) + soft) / (1 + soft)) * smoothstep(-soft, soft, height);
                if (_Ring > 0.5)
                {
                    float3 axis = PlanetAxis();
                    float t = -dot(hit, axis) / dot(sun.direction, axis);
                    if (t > 0) { lit *= 1 - 0.75 * RingDensity(length(hit + sun.direction * t) / radius, pixel / radius); }
                }
                half facing = saturate(dot(n, -ray));
                half3 color = albedo * sunColor * lit * lerp(1, sqrt(facing), _Gas * 0.8);
                half haze = pow(1 - facing, 3) * saturate(_Air.a * 40);
                color = lerp(color, _Air.rgb * sunColor * saturate(height + 0.25), haze * 0.75);

                // The air beyond the edge
                float3 rim = closest / max(miss, 1e-3);
                half glow = exp(-max(0, miss - radius) / (radius * max(_Air.a, 1e-3))) * saturate(dot(rim, sun.direction) * 0.8 + 0.35);
                glow *= saturate(_Air.a * 40) * saturate((radius / _Radius * 0.97 - miss) / (radius * 0.1));
                half3 air = _Air.rgb * sunColor * glow * 0.75;
                return half4((color * cover + air * (1 - cover)) * _Brightness, cover);
            }
            ENDHLSL
        }
    }
}
