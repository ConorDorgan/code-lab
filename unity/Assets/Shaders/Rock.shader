// The cave's rock. Every face is flat, so its light is worked out at the corners: daylight from the holes above, and a strong glow from the lava below.
Shader "Rigger Run/Rock"
{
    Properties
    {
        _Pattern ("Pattern (g clouds, a grain)", 2D) = "gray" {}
        _Rock ("Rock", Color) = (0.42, 0.35, 0.47, 1)
        _High ("Rock up high", Color) = (0.31, 0.31, 0.52, 1)
        _Burnt ("Rock at the lava", Color) = (0.17, 0.09, 0.09, 1)
        _Lava ("Light from the lava", Color) = (1, 0.4, 0.13, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" }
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
            half4 _Rock, _High, _Burnt, _Lava;
            CBUFFER_END
            float _RigPlain; // 1 with the Low poly setting. See Plainer.cs

            struct Attributes
            {
                float3 at : POSITION;
                float3 normal : NORMAL;
                float4 spot : TEXCOORD0; // place on the pattern, height above the lava, and how light this face is
            };

            struct Varyings
            {
                float4 at : SV_POSITION;
                float3 spot : TEXCOORD0; // z is the height above the lava
                half4 colour : TEXCOORD1; // a is the fog
                half3 glow : TEXCOORD2;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(i.at);
                half3 normal = TransformObjectToWorldNormal(i.normal);
                o.at = TransformWorldToHClip(at);
                half high = i.spot.z;
                o.spot = i.spot.xyz;
                Light sun = GetMainLight();
                half3 rock = lerp(_Rock.rgb, _High.rgb, saturate(high / 32)) * i.spot.w;
                rock = lerp(_Burnt.rgb, rock, saturate(high / 5));
                half3 lit = half3(normal.x, lerp(normal.y, 0.25, saturate(high / 22)), normal.z); // the lava's light doesn't reach the roof
                half3 light = SampleSH(lit) + sun.color * saturate(dot(normal, sun.direction)) * 0.75;
                o.colour = half4(rock * light, ComputeFogFactor(o.at.z));
                half flicker = 1 + 0.09 * sin(_Time.y * 1.7 + at.z * 0.09) + 0.05 * sin(_Time.y * 4.3 + at.x * 0.2 + at.z * 0.13);
                half near = exp(-max(high, 0) / 5.5) * 0.8 + exp(-max(high, 0) / 22) * 0.26;
                o.glow = _Lava.rgb * (near * flicker * (0.6 - 0.4 * normal.y));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                [branch] if (_RigPlain > 0.5) return half4(MixFog(i.colour.rgb + i.glow * (1 + saturate(1 - i.spot.z * 0.7)), i.colour.a), 1);
                half4 grain = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.spot.xy);
                half layers = 0.92 + 0.08 * sin(i.spot.z * 1.35 + grain.g * 7);
                half3 colour = (i.colour.rgb + i.glow) * ((0.78 + 0.44 * grain.g) * (0.9 + 0.2 * grain.a) * layers);
                colour += i.glow * saturate(1 - i.spot.z * 0.7); // it's red hot where they meet
                return half4(MixFog(colour, i.colour.a), 1);
            }
            ENDHLSL
        }
    }
}
