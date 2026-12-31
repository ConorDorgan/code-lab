// 3D procedural dissolve shader with glowing edge for UV-less low-poly characters.
// Zero texture samples. Includes matching ShadowCaster and DepthOnly clip passes so
// shadows and depth dissolve cleanly with the mesh.
Shader "Rigger Run/Dissolve"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _Dissolve ("Dissolve Amount", Range(0, 1)) = 0
        _DissolveEdge ("Edge Width", Range(0.005, 0.3)) = 0.06
        _DissolveColor ("Edge Color", Color) = (0.44, 0.88, 1.0, 1)
        _EdgeGlow ("Edge Brightness", Range(0.5, 4)) = 1.45
        _NoiseScale ("Noise Scale", Float) = 5.4
        _VerticalBias ("Height Sweep Bias", Range(0, 1)) = 0.22
        _HeightMin ("Height Min", Float) = 0.0
        _HeightMax ("Height Max", Float) = 1.55
        _SweepAxis ("Sweep Axis (local)", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _DissolveColor;
            half _Smoothness;
            float _Dissolve;
            float _DissolveEdge;
            half _EdgeGlow;
            float _NoiseScale;
            float _VerticalBias;
            float _HeightMin;
            float _HeightMax;
            float4 _SweepAxis;
        CBUFFER_END

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float ValueNoise3D(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);

            float n000 = Hash31(i + float3(0, 0, 0));
            float n100 = Hash31(i + float3(1, 0, 0));
            float n010 = Hash31(i + float3(0, 1, 0));
            float n110 = Hash31(i + float3(1, 1, 0));
            float n001 = Hash31(i + float3(0, 0, 1));
            float n101 = Hash31(i + float3(1, 0, 1));
            float n011 = Hash31(i + float3(0, 1, 1));
            float n111 = Hash31(i + float3(1, 1, 1));

            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            float nxy0 = lerp(nx00, nx10, f.y);
            float nxy1 = lerp(nx01, nx11, f.y);
            return lerp(nxy0, nxy1, f.z);
        }

        // Returns 0..1 dissolve value strictly within [0, 1] so endpoints are exact:
        // _Dissolve = 0 -> fully solid with zero edge glow; _Dissolve = 1 -> completely clipped.
        float DissolveField(float3 localPos)
        {
            float scale = max(_NoiseScale, 0.1);
            float n1 = ValueNoise3D(localPos * scale);
            float n2 = ValueNoise3D(localPos * (scale * 2.13) + float3(13.7, 5.2, 9.1));
            float raw = n1 * 0.72 + n2 * 0.28;
            // Stretch the averaged octaves back across the full 0..1 range so dissolve pacing is even.
            float noise = saturate((raw - 0.18) / 0.64);
            float3 axis = _SweepAxis.xyz;
            float axisLen = length(axis);
            axis = axisLen > 1e-4 ? (axis / axisLen) : float3(0, 1, 0);
            float h = dot(localPos, axis);
            float height01 = saturate((h - _HeightMin) / max(_HeightMax - _HeightMin, 1e-4));
            return saturate(lerp(noise, height01, saturate(_VerticalBias)));
        }

        float DissolveEdgeFactor(float field, float amount, float edgeWidth, out float cut)
        {
            float edge = max(edgeWidth, 1e-4);
            float a = saturate(amount);
            // Shift threshold by -edge so at amount == 0 no pixel falls inside the edge band.
            cut = a * (1.0 + edge) - edge;
            clip(field - cut - 1e-5);
            return smoothstep(cut, cut + edge, field);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 localPos : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.localPos = input.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                float field = DissolveField(i.localPos);
                float cut;
                float inside = DissolveEdgeFactor(field, _Dissolve, _DissolveEdge, cut);

                half3 normalWS = normalize(i.normalWS) * (isFrontFace ? 1.0h : -1.0h);
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(i.positionWS));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 lightDir = normalize(mainLight.direction);
                half ndotl = saturate(dot(normalWS, lightDir));
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 ambient = SampleSH(normalWS);
                half3 diffuse = _BaseColor.rgb * (ambient + mainLight.color * (ndotl * atten));
                half3 halfDir = normalize(lightDir + viewDirWS);
                half specPow = exp2(10.0h * _Smoothness + 1.0h);
                half spec = pow(max(dot(normalWS, halfDir), 1e-4h), specPow) * (_Smoothness * 0.25h) * ndotl * atten;
                half3 lit = diffuse + mainLight.color * spec;
                // Keep hollow cut interiors clean and warm instead of dark muddy cavities.
                if (!isFrontFace)
                    lit = lerp(_BaseColor.rgb * (ambient * 0.8h + 0.25h), _DissolveColor.rgb * 0.9h, 0.45h);

                half3 edgeColor = _DissolveColor.rgb * _EdgeGlow;
                half3 color = lerp(edgeColor, lit, (half)inside);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 localPos : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                o.localPos = input.positionOS.xyz;
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target
            {
                float cut;
                DissolveEdgeFactor(DissolveField(i.localPos), _Dissolve, _DissolveEdge, cut);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 localPos : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.localPos = input.positionOS.xyz;
                return o;
            }

            half4 DepthFrag(Varyings i) : SV_Target
            {
                float cut;
                DissolveEdgeFactor(DissolveField(i.localPos), _Dissolve, _DissolveEdge, cut);
                return 0;
            }
            ENDHLSL
        }
    }
}
