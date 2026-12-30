// A clear sky: pale at the horizon, where the fog meets it, and deeper above, with a soft glow round the sun.
Shader "Rigger Run/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.8, 0.93, 1, 1)
        _Top ("Overhead", Color) = (0.2, 0.6, 0.95, 1)
        _Below ("Below", Color) = (0.6, 0.83, 1, 1)
        _Sun ("Sun", Color) = (1, 0.95, 0.8, 1)
        _SunWay ("Towards the sun", Vector) = (0, 1, 0, 0)
        _Fall ("How soon it deepens", Float) = 2.4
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
            half4 _Horizon, _Top, _Below, _Sun;
            float4 _SunWay;
            half _Fall;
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
                half up = saturate(way.y), down = saturate(-way.y * 1.6);
                half3 sky = lerp(_Top.rgb, _Horizon.rgb, pow(1 - up, _Fall));
                sky = lerp(sky, _Below.rgb, down);
                half near = saturate(dot(way, (half3)_SunWay.xyz));
                sky += _Sun.rgb * (0.22 * pow(near, 14) + smoothstep(0.9975, 0.9985, near));
                // A little noise, or the gentle change of colour shows as bands.
                sky += (InterleavedGradientNoise(i.at.xy, 0) - 0.5) / 255;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
