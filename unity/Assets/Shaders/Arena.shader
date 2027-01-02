// Everything solid in an arena. The models have no pictures on them: colours, lamplight and corner shading are in the corners of the mesh, and the
// planks, plates, stripes and so on are worked out here from where a point is. One material does a whole arena, so it's drawn in a few goes.
Shader "Rigger Run/Arena"
{
    Properties
    {
        _Pattern ("Pattern (r edges, g clouds, b plates, a grain)", 2D) = "gray" {}
        _Mist ("What the depths fade into", Color) = (0.1, 0.1, 0.15, 1)
        _MistFrom ("Where that starts, and how far down it's full", Vector) = (-3, 14, 0, 0)
        _Under ("Light from below", Color) = (0, 0, 0, 1)
        _UnderFrom ("How high up that comes from, and how far it reaches", Vector) = (-2, 4, 0, 0)
        _Ink ("Dark stripes", Color) = (0.012, 0.014, 0.03, 1)
        _Cream ("Light stripes", Color) = (1, 0.9, 0.7, 1)
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
    half4 _Mist, _Under, _Ink, _Cream;
    float4 _MistFrom, _UnderFrom;
    CBUFFER_END
    float4 _ShotAt[4], _ShotColour[4]; // light from shots, and how bright each is now (w). See BulletsView.cs
    float _RigPlain; // 1 with the Low poly setting. See Plainer.cs
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);

            struct Attributes
            {
                float3 at : POSITION;
                float3 normal : NORMAL;
                half4 colour : COLOR;      // a is the glow
                float4 spot : TEXCOORD0;   // which pattern, corner shading, and metres across and up the face
                half4 lamps : TEXCOORD1;   // light from the lamps, and the shine
            };

            struct Varyings
            {
                float4 at : SV_POSITION;
                float3 world : TEXCOORD0;
                half4 normal : TEXCOORD1;  // w is the fog
                half4 colour : TEXCOORD2;
                half4 lamps : TEXCOORD3;
                half4 soft : TEXCOORD4;    // light from the sky, and the corner shading
                float2 face : TEXCOORD5;
                nointerpolation half grain : TEXCOORD6;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.at);
                half3 normal = TransformObjectToWorldNormal(i.normal);
                o.at = TransformWorldToHClip(o.world);
                o.normal = half4(normal, ComputeFogFactor(o.at.z));
                half3 c = i.colour.rgb;
                o.colour = half4(c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878), i.colour.a);
                o.lamps = i.lamps;
                half near = saturate(exp((_UnderFrom.x - o.world.y) / _UnderFrom.y));
                half flicker = 1 + 0.07 * sin(_Time.y * 1.7 + o.world.z * 0.2) + 0.04 * sin(_Time.y * 4.3 + o.world.x * 0.3);
                o.soft = half4(SampleSH(normal) * i.spot.y + _Under.rgb * (near * flicker * (0.55 - 0.45 * normal.y)), i.spot.y);
                o.face = i.spot.zw;
                o.grain = i.spot.x;
                return o;
            }

            half Luck(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            // A line of this half width at every whole number, as sharp as the screen allows and gone where it'd only flicker.
            half Lines(float v, float wide)
            {
                float w = fwidth(v), away = abs(frac(v + 0.5) - 0.5);
                return (1 - smoothstep(wide, wide + w * 1.2, away)) * saturate(2 - w * 6);
            }

            // Stripes that are on for half the way.
            half Stripes(float v)
            {
                float w = max(fwidth(v), 1e-4), t = abs(frac(v) - 0.5) - 0.25;
                return lerp(saturate(0.5 - t / w), 0.5, saturate(w * 2 - 0.4));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                [branch] if (_RigPlain > 0.5) // only the marks that matter: hazard tape, and where to run along walls
                {
                    int mark = (int)(i.grain + 0.5);
                    half3 flat_ = i.colour.rgb;
                    if (mark == 5) flat_ = lerp(flat_, _Ink.rgb, step(0.5, frac((i.face.x + i.face.y) * 1.35)));
                    else if (mark == 10) flat_ = lerp(flat_, _Cream.rgb, 0.7 * step(0.5, frac(i.face.x * 0.62 - abs(frac(i.face.y / 1.5) - 0.5) * 1.1)) * step(abs(i.normal.y), 0.5));
                    Light day = GetMainLight();
                    flat_ *= i.soft.rgb + i.lamps.rgb * i.soft.a + day.color * saturate(dot(i.normal.xyz, day.direction)) + i.colour.a * 2.2;
                    half deep = saturate((_MistFrom.x - i.world.y) / _MistFrom.y);
                    return half4(MixFog(lerp(flat_, _Mist.rgb, deep * (2 - deep)), i.normal.w), 1);
                }
                half3 normal = normalize(i.normal.xyz), steep = abs(normal);
                float3 p = i.world;
                float2 on = steep.y > 0.6 ? p.xz : steep.x > steep.z ? p.zy : p.xy;
                half4 broad = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * 0.083), fine = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * 0.37);
                half3 colour = i.colour.rgb;
                half shine = i.lamps.a, glow = i.colour.a, tone = (0.86 + 0.28 * broad.g) * (0.93 + 0.14 * fine.a);
                int grain = (int)(i.grain + 0.5);
                half3 bump = 0;
                [branch] if (grain == 1) // metal plates with raised treads, scuffed where people walk
                {
                    float2 plate = on / 2.4;
                    half seam = max(Lines(plate.x, 0.008), Lines(plate.y, 0.008));
                    float2 cell = on * 5.5;
                    half odd = frac((floor(cell.x) + floor(cell.y)) * 0.5) * 2;
                    float2 q = frac(cell) - 0.5;
                    q = odd > 0.5 ? float2(q.x + q.y, q.x - q.y) : float2(q.x - q.y, q.x + q.y);
                    half fades = saturate(1.6 - fwidth(cell.x) * 2.2 - fwidth(cell.y) * 2.2);
                    half tread = steep.y > 0.6 ? smoothstep(0.34, 0.2, length(q * float2(1, 3.2))) * fades : 0;
                    half worn = smoothstep(0.45, 0.8, broad.g);
                    tone *= (0.95 + 0.1 * Luck(floor(plate))) * (1 + tread * (0.16 + 0.3 * worn)) * (1 - 0.55 * seam);
                    shine *= 0.7 + 0.6 * worn + tread * 0.5;
                }
                else if (grain == 2) // planks, along whichever way the face is longer
                {
                    float across = i.face.y / 0.34, along = i.face.x;
                    half board = Luck(float2(floor(across), 3)), length_ = fwidth(along) / 4.7, end = (1 - smoothstep(0.003, 0.003 + length_ * 1.2, abs(frac(along / 4.7 + board * 7 + 0.5) - 0.5))) * saturate(1.5 - length_ * 40);
                    half fibre = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, float2(along * 0.12 + board * 5, i.face.y * 1.7)).a;
                    tone *= (0.8 + 0.32 * board) * (0.8 + 0.4 * fibre) * (1 - 0.6 * max(Lines(across, 0.03), end));
                }
                else if (grain == 3) // poured concrete
                {
                    half pits = smoothstep(0.2, 0.05, fine.a), stain = smoothstep(0.4, 0.85, broad.g);
                    half joint = max(Lines(on.x / 3, 0.006), Lines(on.y / 3, 0.006)); // where one pour met the next
                    tone *= (1 - 0.14 * pits) * (1.06 - 0.22 * stain) * (1 - 0.4 * joint) * (0.95 + 0.1 * Luck(floor(on / 3)));
                }
                else if (grain == 4) // rock, in rough layers
                {
                    half crack = smoothstep(0.1, 0.0, SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * 0.11 + broad.ga * 0.09).r) * smoothstep(0.4, 0.7, broad.g);
                    half layers = steep.y > 0.6 ? 1 : 0.88 + 0.12 * sin(p.y * 3.1 + broad.g * 9);
                    tone *= (0.66 + 0.68 * fine.g) * layers * (1 - 0.4 * crack) * (0.9 + 0.2 * broad.b);
                    bump = half3(fine.a - 0.5, 0, broad.a - 0.5) * 0.7;
                }
                else if (grain == 5) // hazard tape
                {
                    colour = lerp(colour, _Ink.rgb, Stripes((i.face.x + i.face.y) * 1.35));
                    tone *= 1 - 0.35 * smoothstep(0.62, 0.8, fine.g); // scraped
                }
                else if (grain == 6) // pressed ribs
                {
                    float v = i.face.x * 4.2;
                    half fades = saturate(1.4 - fwidth(v) * 4), wave = clamp(sin(v * 6.2832) * 2.2, -1, 1);
                    tone *= 1 + (0.16 * wave - 0.22 * smoothstep(0.5, 1, -wave)) * fades;
                    bump = (steep.x > steep.z ? half3(0, 0, 1) : half3(1, 0, 0)) * (cos(v * 6.2832) * (1 - abs(wave) * 0.8) * 0.9 * fades);
                }
                else if (grain == 7) // crystal: lit from inside, bright where it's seen edge on
                {
                    half3 look = normalize(_WorldSpaceCameraPos - p);
                    half edge = 1 - saturate(dot(normal, look));
                    half2 slip = half2(dot(look, half3(0.6, 0.2, 0.77)), look.y);
                    half4 deep = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * 0.21 + slip * 0.22);
                    half vein = smoothstep(0.1, 0.0, deep.r) * 0.45;
                    tone *= 0.7 + 0.5 * deep.b + vein * 0.5;
                    glow *= 0.3 + 0.7 * deep.b * deep.g + 0.8 * edge * edge + vein * 0.6 + 0.12 * sin(_Time.y * 0.9 + p.x + p.z);
                    colour = lerp(colour, saturate(colour * 1.5 + 0.12), edge * 0.7);
                }
                else if (grain == 8) // bricks
                {
                    float row = i.face.y / 0.3, x = i.face.x / 0.72 + 0.5 * floor(frac(floor(row) * 0.5) * 2);
                    half gap = max(Lines(row, 0.05), Lines(x, 0.022));
                    tone *= (0.78 + 0.4 * Luck(float2(floor(x), floor(row)))) * (1 - 0.5 * gap);
                }
                else if (grain == 9) // a wall of windows, some lit
                {
                    float2 cell = i.face / float2(2.2, 3.1), in_ = abs(frac(cell) - 0.5);
                    half luck = Luck(floor(cell) + floor(p.xz * 0.02) * 7), fades = saturate(1.8 - fwidth(cell.x) - fwidth(cell.y));
                    half pane = step(in_.x, 0.34) * step(in_.y, 0.32) * step(steep.y, 0.5), lit = pane * step(0.56, luck);
                    half3 warm = lerp(half3(1, 0.55, 0.2), half3(0.6, 0.8, 1), step(0.9, luck));
                    colour = lerp(colour, half3(0.02, 0.03, 0.06), pane * fades);
                    colour = lerp(colour, warm, lit * fades + (1 - fades) * 0.1 * step(steep.y, 0.5));
                    glow = lerp(0.12, lit * (0.35 + 0.65 * frac(luck * 17)), fades) * step(steep.y, 0.5);
                }
                else if (grain == 10) // the walls to run along: arrows both ways from the middle
                {
                    float v = i.face.x * 0.62 - abs(frac(i.face.y / 1.5) - 0.5) * 1.1;
                    half band = step(steep.y, 0.5) * smoothstep(0.0, 0.02, i.face.y - 0.25);
                    colour = lerp(colour, _Cream.rgb, Stripes(v) * 0.7 * band);
                    tone = 0.5 + 0.5 * tone;
                    glow = max(glow, 0.12);
                }
                else if (grain == 11) // checks
                {
                    float2 cell = on / 1.5;
                    half2 w = max(fwidth(cell), 1e-4), t = (abs(frac(cell * 0.5) - 0.5) - 0.25) / w * 2;
                    half2 side = saturate(t * 0.5 + 0.5);
                    colour *= lerp(1, 0.72, abs(side.x - side.y));
                }
                else if (grain == 12) // grass: patches of light and dark, with blades in them
                {
                    half blades = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, on * float2(1.9, 0.8)).a, near = saturate(1.3 - fwidth(on.x) * 14);
                    colour = lerp(colour, colour * half3(1.35, 1.12, 0.7), smoothstep(0.35, 0.75, broad.b));
                    tone = (0.74 + 0.5 * broad.g) * (1 + (blades - 0.5) * 0.75 * near) * (0.9 + 0.2 * fine.g);
                }
                colour *= tone;
                normal = normalize(normal + bump * (1 - steep) * 0.9);

                Light sun = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));
                half indirect = 1, direct = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor corners = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.at));
                indirect = corners.indirectAmbientOcclusion;
                direct = corners.directAmbientOcclusion;
                #endif
                half3 falls = sun.color * (sun.shadowAttenuation * direct);
                half3 light = (i.soft.rgb + i.lamps.rgb * i.soft.a) * indirect + falls * saturate(dot(normal, sun.direction));
                for (int s = 0; s < 4; s++)
                {
                    [branch] if (_ShotAt[s].w <= 0) continue;
                    float3 to = _ShotAt[s].xyz - p;
                    float far = dot(to, to);
                    half near = saturate(1 - far / 64);
                    light += _ShotColour[s].rgb * (_ShotAt[s].w * near * near * (0.25 + 0.75 * saturate(dot(normal, to * rsqrt(max(far, 1e-3))))));
                }
                half3 look = normalize(_WorldSpaceCameraPos - p), half_ = normalize(look + sun.direction);
                half hot = saturate(dot(normal, half_));
                hot *= hot; hot *= hot; hot *= hot; hot *= hot;
                half edge = 1 - saturate(dot(normal, look));
                half3 gleam = (falls * (hot * hot * 1.6) + (i.soft.rgb + i.lamps.rgb) * (edge * edge * edge * 0.55 * indirect)) * shine;
                half3 result = colour * light + gleam + colour * (glow * 2.2);
                half depth = saturate((_MistFrom.x - p.y) / _MistFrom.y);
                result = lerp(result, _Mist.rgb, depth * (2 - depth));
                return half4(MixFog(result, i.normal.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;

            float4 Vert(float3 at : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float4 clip = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(at), TransformObjectToWorldNormal(normal), _LightDirection));
                return ApplyShadowClamping(clip);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float3 at : POSITION) : SV_POSITION { return TransformObjectToHClip(at); }
            half4 Frag(float4 at : SV_POSITION) : SV_Target { return at.z; }
            ENDHLSL
        }

        Pass // for the corner shading
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 at : SV_POSITION; half3 normal : TEXCOORD0; };

            Varyings Vert(float3 at : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.at = TransformObjectToHClip(at);
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return half4(normalize(i.normal), 0); }
            ENDHLSL
        }
    }
}
