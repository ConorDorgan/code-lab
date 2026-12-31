// What's past the cave: the haze it fades into, and daylight through the holes in its roof.
Shader "Rigger Run/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.8, 0.93, 1, 1)
        _Top ("Overhead", Color) = (0.2, 0.6, 0.95, 1)
        _Below ("Below", Color) = (0.6, 0.83, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Horizon, _Top, _Below;
            CBUFFER_END

            struct Varyings
            {
                float4 at : SV_POSITION;
                float3 way : TEXCOORD0;
            };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.at = TransformObjectToHClip(position.xyz);
                o.way = position.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 way = normalize(i.way);
                // The haze hides everything far away, so only what's well above shows the day outside.
                half3 sky = lerp(_Horizon.rgb, _Top.rgb, smoothstep(0.1, 0.42, way.y));
                sky = lerp(sky, _Below.rgb, saturate(-way.y * 1.6));
                // A little noise, or the gentle change of colour shows as bands.
                sky += (InterleavedGradientNoise(i.at.xy, 0) - 0.5) / 255;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
