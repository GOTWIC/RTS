// Turns the fog texture (red = visible, green = explored) into the background of the minimap.
Shader "Hidden/Rts/MinimapFog"
{
    Properties { _MainTex ("Fog", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(appdata_img v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                // A small blur hides the cells of the fog grid
                float2 d = _MainTex_TexelSize.xy * 0.75;
                float2 fog = tex2D(_MainTex, i.uv).rg * 0.36
                    + (tex2D(_MainTex, i.uv + float2(d.x, 0)).rg + tex2D(_MainTex, i.uv - float2(d.x, 0)).rg
                    + tex2D(_MainTex, i.uv + float2(0, d.y)).rg + tex2D(_MainTex, i.uv - float2(0, d.y)).rg) * 0.16;
                float seen = smoothstep(0.25, 0.75, fog.r), known = smoothstep(0.2, 0.8, max(fog.r, fog.g));
                float3 color = lerp(float3(0.0030, 0.0042, 0.0062), float3(0.0100, 0.0145, 0.0205), known);
                color = lerp(color, float3(0.0290, 0.0430, 0.0600), seen);
                // A faint line where sight ends
                float edge = 1 - abs(fog.r * 2 - 1);
                color += float3(0.020, 0.032, 0.044) * edge * edge;
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
