// Water under an arena: moving ripples, the sky in it at a slant, sunlight glittering, and foam where the mesh says something meets it.
Shader "Rigger Run/Sea"
{
    Properties
    {
        _Pattern ("Pattern (r edges, g clouds, a grain)", 2D) = "gray" {}
        _Deep ("Looking down", Color) = (0.01, 0.12, 0.2, 1)
        _Shallow ("Crests", Color) = (0.05, 0.4, 0.45, 1)
        _Sky ("Sky in it", Color) = (0.5, 0.75, 0.95, 1)
        [HDR] _Glitter ("Sun in it", Color) = (2, 1.8, 1.5, 1)
        _Foam ("Foam, and its own glow", Color) = (0.95, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            CBUFFER_START(UnityPerMaterial)
            half4 _Deep, _Shallow, _Sky, _Glitter, _Foam;
            CBUFFER_END
            float _RigPlain; // 1 with the Low poly setting. See Plainer.cs

            struct Attributes { float3 at : POSITION; float4 spot : TEXCOORD0; }; // spot.y is how much foam
            struct Varyings { float4 at : SV_POSITION; float3 world : TEXCOORD0; half2 more : TEXCOORD1; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.at);
                o.world.y += 0.25 * (sin(o.world.x * 0.13 + _Time.y * 0.8) + sin(o.world.z * 0.17 - _Time.y * 0.6));
                o.at = TransformWorldToHClip(o.world);
                o.more = half2(1 - i.spot.y, ComputeFogFactor(o.at.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                [branch] if (_RigPlain > 0.5) return half4(MixFog(lerp(_Deep.rgb, _Shallow.rgb, 0.5), i.more.y), 1);
                float2 on = i.world.xz;
                half4 a = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * 0.031 + _Time.y * float2(0.006, 0.009));
                half4 b = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * 0.087 + _Time.y * float2(-0.012, 0.007) + a.g * 0.08);
                half3 look = _WorldSpaceCameraPos - i.world;
                half far = length(look);
                look /= far;
                half rough = 0.5 / (1 + far * 0.02);
                half3 normal = normalize(half3((a.g + b.a - 1) * rough, 1, (b.g + a.a - 1) * rough));
                half fresnel = 0.04 + 0.96 * pow(1 - saturate(dot(normal, look)), 5);
                half3 colour = lerp(_Deep.rgb, _Shallow.rgb, saturate(a.g * 0.7 + b.g * 0.6 - 0.35));
                colour = lerp(colour, _Sky.rgb, fresnel * 0.85);
                Light sun = GetMainLight();
                half spark = saturate(dot(normal, normalize(look + sun.direction)));
                colour += _Glitter.rgb * (pow(spark, 220) * step(0.42, b.a));
                half lace = smoothstep(0.13, 0.02, b.r) * smoothstep(0.55, 0.8, a.g);
                half foam = saturate(lace * 0.55 + smoothstep(0.35, 0.75, i.more.x + b.g * 0.5 - 0.25));
                colour = lerp(colour, _Foam.rgb * (0.85 + _Foam.a), foam);
                return half4(MixFog(colour, i.more.y), 1);
            }
            ENDHLSL
        }
    }
}
