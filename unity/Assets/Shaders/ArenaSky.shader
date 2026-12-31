// The sky round an arena: a glow along the horizon, a sun or moon, drifting cloud and stars. How much of each is up to the arena.
Shader "Rigger Run/Arena Sky"
{
    Properties
    {
        _Pattern ("Pattern (g clouds)", 2D) = "gray" {}
        _Horizon ("Horizon", Color) = (0.8, 0.5, 0.4, 1)
        _Top ("Overhead", Color) = (0.1, 0.1, 0.3, 1)
        _Below ("Below", Color) = (0.1, 0.1, 0.15, 1)
        [HDR] _Sun ("Sun, and the glow round it", Color) = (2, 1.4, 0.8, 1)
        _SunWay ("Which way it is, and its size", Vector) = (0, 0.2, 1, 0.03)
        _Cloud ("Cloud, and how much", Color) = (1, 0.6, 0.5, 0.6)
        _Stars ("Stars", Range(0, 1)) = 0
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

            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            CBUFFER_START(UnityPerMaterial)
            half4 _Horizon, _Top, _Below, _Sun, _Cloud;
            float4 _SunWay;
            half _Stars;
            CBUFFER_END
            float _RigPlain; // 1 with the Low poly setting. See Plainer.cs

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
                float3 way = normalize(i.way);
                half up = saturate(way.y), toSun = saturate(dot(way, _SunWay.xyz));
                half3 sky = lerp(_Horizon.rgb, _Top.rgb, 1 - pow(1 - up, 2.6));
                [branch] if (_RigPlain > 0.5) return half4(lerp(sky, _Below.rgb, saturate(-way.y * 3)), 1);
                sky += _Sun.rgb * (0.1 * pow(toSun, 6) + 0.22 * pow(toSun, 60));
                float2 on = way.xz / (up + 0.13);
                half stars = 0;
                [branch] if (_Stars > 0)
                {
                    float2 cell = way.xz / (1 + up) * 90, at = frac(cell) - 0.5;
                    half luck = frac(sin(dot(floor(cell), float2(12.9898, 78.233))) * 43758.5453);
                    stars = step(0.955, luck) * saturate(1 - length(at) * 5) * _Stars * saturate(up * 5) * (0.7 + 0.3 * sin(_Time.y * 2 + luck * 900));
                }
                half disc = smoothstep(1 - _SunWay.w * _SunWay.w * 0.5, 1 - _SunWay.w * _SunWay.w * 0.4, dot(way, _SunWay.xyz));
                sky += stars + _Sun.rgb * disc;
                half thick = SAMPLE_TEXTURE2D_LOD(_Pattern, sampler_Pattern, on * 0.045 + _Time.y * 0.0006, 0).g * 0.7 + SAMPLE_TEXTURE2D_LOD(_Pattern, sampler_Pattern, on * 0.14 - _Time.y * 0.0009, 0).g * 0.3;
                half cloud = smoothstep(0.46, 0.74, thick) * saturate(up * 7) * _Cloud.a;
                half3 lit = _Cloud.rgb * (0.75 + 0.5 * thick) + _Sun.rgb * (0.25 * pow(toSun, 8));
                sky = lerp(sky, lit, cloud);
                sky = lerp(sky, _Below.rgb, saturate(-way.y * 3));
                sky += (InterleavedGradientNoise(i.at.xy, 0) - 0.5) / 255; // or the gentle change of colour shows as bands
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
