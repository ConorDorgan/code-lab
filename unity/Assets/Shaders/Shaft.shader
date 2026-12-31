// Daylight falling through a hole in the cave's roof.
Shader "Rigger Run/Shaft"
{
    Properties { _Colour ("Colour", Color) = (0.6, 0.75, 1, 1) }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Colour;
            CBUFFER_END
            float _RigPlain; // 1 with the Low poly setting. See Plainer.cs

            struct Attributes { float3 at : POSITION; float3 normal : NORMAL; float2 down : TEXCOORD0; };
            struct Varyings { float4 at : SV_POSITION; float3 normal : TEXCOORD0; float3 look : TEXCOORD1; half2 down : TEXCOORD2; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 at = TransformObjectToWorld(i.at);
                o.at = TransformWorldToHClip(at);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.look = _WorldSpaceCameraPos - at;
                float far = length(o.look);
                o.down = half2(i.down.x, saturate((far - 6) / 14) * saturate((330 - far) / 150));
                if (_RigPlain > 0.5) o.at = float4(2, 2, 2, 1); // off the screen
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 look = normalize(i.look), normal = normalize(i.normal);
                half2 a = normalize(look.xz + 1e-4), b = normalize(normal.xz + 1e-4);
                half facing = saturate(dot(a, b));
                half light = facing * facing * i.down.y * pow(saturate(1 - i.down.x), 1.6) * saturate(i.down.x * 12);
                return half4(_Colour.rgb * light + (InterleavedGradientNoise(i.at.xy, 0) - 0.5) / 255, 0);
            }
            ENDHLSL
        }
    }
}
