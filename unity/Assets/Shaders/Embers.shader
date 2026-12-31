// Sparks drifting up all round the camera. The graphics card moves them, so they cost next to nothing.
Shader "Rigger Run/Embers"
{
    Properties
    {
        [HDR] _Colour ("Colour", Color) = (2, 0.8, 0.2, 1)
        _Box ("Size of the box round the camera", Vector) = (56, 30, 56, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Colour;
            float4 _Box;
            CBUFFER_END
            float _RigPlain; // 1 with the Low poly setting. See Plainer.cs

            struct Attributes
            {
                float3 place : POSITION; // 0 to 1 across the box
                float3 corner : TEXCOORD0; // z is its luck
            };

            struct Varyings
            {
                float4 at : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 colour : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float luck = i.corner.z, t = _Time.y;
                float3 drift = float3(sin(t * 0.6 + luck * 40) * 0.7, t * (0.7 + 1.6 * luck), cos(t * 0.5 + luck * 70) * 0.7);
                float3 share = frac(i.place + (drift - _WorldSpaceCameraPos) / _Box.xyz);
                float3 at = _WorldSpaceCameraPos + (share - 0.5) * _Box.xyz;
                float3 edge = 1 - abs(share * 2 - 1);
                float far = length(at - _WorldSpaceCameraPos);
                half shown = saturate(min(edge.x, min(edge.y, edge.z)) * 5) * saturate((far - 2.5) / 3) * (0.55 + 0.45 * sin(t * (3 + 5 * luck) + luck * 50));
                float size = 0.035 + 0.055 * luck * luck;
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                o.at = TransformWorldToHClip(at + (right * i.corner.x + up * i.corner.y) * size);
                o.corner = i.corner.xy;
                o.colour = _Colour.rgb * shown;
                if (_RigPlain > 0.5) o.at = float4(2, 2, 2, 1); // off the screen
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half ball = saturate(1 - dot(i.corner, i.corner));
                return half4(i.colour * (ball * ball), 0);
            }
            ENDHLSL
        }
    }
}
