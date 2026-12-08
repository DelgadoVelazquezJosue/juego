// The game's water (2026-11-20, Axel: "mejora el renderizado y texturas del agua"): replaces the flat transparent Lit
// of the river and the lake. Its surface is computed, no textures: two layers of gradient noise in world space, one
// drifting with the current (_Flow, m/s on xz) and the other across it, give the ripples' normals; streaks of foam
// ride the current; the colour goes from the deep tone to the shallow one with the ripples. Lighting is URP's own
// (UniversalFragmentPBR, Forward+ cluster loop included), so the sky, the moon and every torch and fire are mirrored on
// it, and it grows opaque at grazing angles as real water does (Fresnel). Transparent, no depth write, no shadows.
Shader "WarriorWoke/Agua"
{
    Properties
    {
        _ShallowColor ("Color claro", Color) = (0.20, 0.30, 0.28, 0.70)
        _DeepColor ("Color profundo", Color) = (0.04, 0.09, 0.10, 0.90)
        _Flow ("Corriente (m/s en x, z)", Vector) = (0, 0, 0, 0)
        _WaveScale ("Tamaño de las ondas (m)", Range(0.3, 10)) = 2.2
        _WaveStrength ("Fuerza de las ondas", Range(0, 2)) = 0.7
        _Smoothness ("Lisura", Range(0, 1)) = 0.93
        _Foam ("Espuma", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float4 _Flow;
                float _WaveScale;
                half _WaveStrength;
                half _Smoothness;
                half _Foam;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half   fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return -1.0 + 2.0 * frac(sin(p) * 43758.5453);
            }

            // Gradient noise (value in about -0.7..0.7) and its derivative along x and y
            float3 Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
                float2 ga = Hash2(i), gb = Hash2(i + float2(1, 0)), gc = Hash2(i + float2(0, 1)), gd = Hash2(i + float2(1, 1));
                float va = dot(ga, f), vb = dot(gb, f - float2(1, 0)), vc = dot(gc, f - float2(0, 1)), vd = dot(gd, f - float2(1, 1));
                float v = va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * (va - vb - vc + vd);
                float2 d = ga + u.x * (gb - ga) + u.y * (gc - ga) + u.x * u.y * (ga - gb - gc + gd) +
                           du * (u.yx * (va - vb - vc + vd) + float2(vb, vc) - va);
                return float3(v, d);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t = _Time.y;
                float2 xz = input.positionWS.xz;
                float2 flow = _Flow.xz;
                float still = 1.0 - saturate(length(flow));
                // Two layers of ripples: one carried by the current, the other smaller, slower and across it (in still
                // water both drift gently so the lake breathes)
                float2 drift = flow + float2(0.05, 0.03) * still;
                float2 across = float2(-drift.y, drift.x) * 0.6 + float2(-0.04, 0.05) * still;
                float3 a = Noise((xz - drift * t) / _WaveScale);
                float3 b = Noise((xz - across * t) / (_WaveScale * 0.45) + 17.3);
                float3 c = Noise((xz - drift * t * 1.4) / (_WaveScale * 0.2) + 41.7);
                float2 slope = a.yz / _WaveScale + b.yz / (_WaveScale * 0.45) * 0.55 + c.yz / (_WaveScale * 0.2) * 0.18;
                float3 normalWS = normalize(float3(-slope.x * _WaveStrength * 0.35, 1.0, -slope.y * _WaveStrength * 0.35));

                // Foam: streaks stretched along the current where the ripples crest
                float2 along = length(flow) > 0.01 ? normalize(flow) : float2(1, 0);
                float2 q = float2(dot(xz, along) * 0.12, dot(xz, float2(-along.y, along.x)) * 2.2) - float2(length(flow) * 0.12, 0) * t;
                float foam = saturate(smoothstep(0.45, 0.75, Noise(q).x + a.x * 0.35) * _Foam);

                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normalWS, viewWS));
                half fresnel = pow(1.0 - facing, 4.0);
                half4 body = lerp(_DeepColor, _ShallowColor, saturate(0.5 + a.x * 0.9 + b.x * 0.4));

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(body.rgb, half3(0.55, 0.62, 0.66), foam);
                surface.alpha = 1.0;
                surface.metallic = 0.0;
                surface.specular = half3(0, 0, 0);
                surface.smoothness = lerp(_Smoothness, 0.4, foam);
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1.0;
                surface.emission = half3(0, 0, 0);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalWS;
                data.viewDirectionWS = viewWS;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #else
                    data.shadowCoord = float4(0, 0, 0, 0);
                #endif
                data.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    data.vertexLighting = VertexLighting(input.positionWS, normalWS);
                #endif
                data.bakedGI = SampleSH(normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(data, surface);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                color.a = saturate(lerp(body.a, 1.0, fresnel) + foam * 0.5);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
