// Lava: dark plates of crust drifting over bright melt. One small pattern picture does all the work, so it's cheap to draw.
Shader "Rigger Run/Lava"
{
    Properties
    {
        _Pattern ("Pattern (r edges, g clouds, b plates, a grain)", 2D) = "gray" {}
        _Crust ("Crust", Color) = (0.2, 0.05, 0.04, 1)
        _Deep ("Cooling", Color) = (0.8, 0.13, 0.02, 1)
        _Melt ("Melt", Color) = (1, 0.42, 0.05, 1)
        _White ("Hottest", Color) = (1, 0.8, 0.3, 1)
        _Glow ("How far past white", Float) = 1.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            CBUFFER_START(UnityPerMaterial)
            half4 _Crust, _Deep, _Melt, _White;
            half _Glow;
            CBUFFER_END
            float _RigPlain; // 1 with the Low poly setting. See Plainer.cs

            struct Attributes
            {
                float3 at : POSITION;
                float2 flow : TEXCOORD0; // x is 1 on a lavafall, y is how hot it is as well
            };

            struct Varyings
            {
                float4 at : SV_POSITION;
                float2 slow : TEXCOORD0;
                float2 plates : TEXCOORD1;
                half3 more : TEXCOORD2; // extra heat, fog, falling
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(i.at);
                bool falls = i.flow.x > 0.5;
                if (!falls) at.y += 0.22 * (sin(at.x * 0.21 + _Time.y * 0.9) + sin(at.z * 0.17 - _Time.y * 0.7));
                o.at = TransformWorldToHClip(at);
                float2 on = falls ? float2(at.x + at.z, at.y * 0.35 + _Time.y * 2.6) : at.xz;
                o.slow = on * 0.0125 + _Time.y * float2(0.0035, -0.006);
                o.plates = on * 0.034 + _Time.y * float2(-0.002, -0.011);
                o.more = half3(i.flow.y, ComputeFogFactor(o.at.z), falls);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                [branch] if (_RigPlain > 0.5) return half4(MixFog(lerp(_Deep.rgb, _Melt.rgb, saturate(0.45 + i.more.x + i.more.z * 0.2)), i.more.y), 1);
                half4 slow = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.slow);
                half2 push = (slow.ga - 0.5) * 0.16;
                half4 plate = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.plates + push);
                half crack = 1 - smoothstep(0.02, 0.34, plate.r);
                half pool = smoothstep(0.5, 0.72, slow.g + (plate.a - 0.5) * 0.25);
                half beat = 0.5 + 0.5 * sin(_Time.y * 0.8 + plate.b * 6.28 + slow.g * 9);
                half heat = saturate(0.1 + plate.b * 0.16 + beat * 0.08 + crack * 0.62 + pool * 0.6 + i.more.x + i.more.z * 0.02);
                heat *= 0.86 + 0.28 * plate.a;
                half3 colour = lerp(_Crust.rgb, _Deep.rgb, smoothstep(0.08, 0.4, heat));
                colour = lerp(colour, _Melt.rgb, smoothstep(0.35, 0.68, heat));
                colour = lerp(colour, _White.rgb * _Glow, smoothstep(0.68, 1.05, heat));
                return half4(MixFog(colour, i.more.y), 1);
            }
            ENDHLSL
        }
    }
}
