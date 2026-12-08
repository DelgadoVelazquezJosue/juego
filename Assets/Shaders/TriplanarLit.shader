// World-space triplanar PBR for the levels' generated meshes (2026-11-19): most of them carry no UVs, so a texture
// mapped by UV stretched or read as one flat colour. This samples the base colour, the normal map and the occlusion
// three times, projected along the world axes, at _BaseMap's tiling (_BaseMap_ST.x = 1 / metres one texture covers),
// and blends them by the surface's normal. Ground-facing projections also mix in a larger, offset sample, which hides
// the repetition on wide floors. Lighting is URP's own (UniversalFragmentPBR): main and additional lights, shadows,
// SSAO, fog and the Forward+ cluster loop. It shares Lit's inputs (LitInput.hlsl), so the shadow, depth and
// depth-normals passes are Lit's and the SRP Batcher keeps batching it. WorldMaterials assigns it. On mobile APIs it
// samples only the dominant projection (TRIPLANAR_DOMINANT, 2026-12-01).
Shader "WarriorWoke/TriplanarLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base colour", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion strength", Range(0.0, 1.0)) = 1.0
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.1
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _Cutoff("Alpha cutoff", Range(0.0, 1.0)) = 0.5
        [ToggleOff] _SpecularHighlights("Specular highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment reflections", Float) = 1.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2.0

        // The rest of LitInput.hlsl's UnityPerMaterial (2026-11-29). Unused here, but the SRP Batcher needs every
        // per-material variable declared as a property; without them the fallback to Lit was "inconsistent" and Lit
        // itself lost SRP Batcher compatibility in the whole project.
        [HideInInspector] _DetailAlbedoMap("Detail albedo", 2D) = "linearGrey" {}
        [HideInInspector] _SpecColor("Specular", Color) = (0.2, 0.2, 0.2, 1)
        [HideInInspector] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _Parallax("Parallax", Float) = 0.005
        [HideInInspector] _ClearCoatMask("Clear coat mask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("Clear coat smoothness", Float) = 0.0
        [HideInInspector] _DetailAlbedoMapScale("Detail albedo scale", Float) = 1.0
        [HideInInspector] _DetailNormalMapScale("Detail normal scale", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Phones (arquitectura.md §7.8 phase 3): only the projection the surface faces most, without the floors' far
            // sample, so 3 texture reads per pixel instead of 10. Chosen when compiling, so PC builds keep the full blend
            // and the material's properties (SRP Batcher) do not change
            #if defined(SHADER_API_MOBILE)
                #define TRIPLANAR_DOMINANT
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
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
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            // (2026-11-21, Axel: the textures looked like one image stretched, without life) wear over the world: a soft value
            // noise at 7 m and 2.3 m lightens and darkens the colour, continuous across boxes, so no two patches repeat
            float Hash21(float2 q) { return frac(sin(dot(q, float2(127.1, 311.7))) * 43758.5453); }
            float ValueNoise(float2 q)
            {
                float2 i = floor(q), f = frac(q);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            // One texture sampled along the three axes and blended by the weights
            half4 Triplanar(TEXTURE2D_PARAM(tex, samp), float2 uvX, float2 uvY, float2 uvZ, float3 w)
            {
                return SAMPLE_TEXTURE2D(tex, samp, uvX) * w.x + SAMPLE_TEXTURE2D(tex, samp, uvY) * w.y +
                       SAMPLE_TEXTURE2D(tex, samp, uvZ) * w.z;
            }

            half4 Frag(Varyings input, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 n = normalize(input.normalWS);
                n = frontFace ? n : -n; // the double-sided roofs and leaves
                #if defined(TRIPLANAR_DOMINANT)
                    float3 a = abs(n);
                    float3 w = a.x >= a.y && a.x >= a.z ? float3(1, 0, 0) : (a.y >= a.z ? float3(0, 1, 0) : float3(0, 0, 1));
                #else
                    float3 w = pow(abs(n), 4.0);
                    w /= max(w.x + w.y + w.z, 1e-4);
                #endif

                float scale = _BaseMap_ST.x;
                float3 p = input.positionWS * scale;
                float2 uvX = p.zy, uvY = p.xz, uvZ = p.xy;
                // Mirrored faces would show their texture backwards
                uvX.x *= n.x < 0 ? -1.0 : 1.0;
                uvZ.x *= n.z < 0 ? 1.0 : -1.0;

                #if defined(TRIPLANAR_DOMINANT)
                    // One projection: the weights are one-hot, so this picks its UV
                    float2 uv = uvX * w.x + uvY * w.y + uvZ * w.z;
                    half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                #else
                    half4 albedo = Triplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), uvX, uvY, uvZ, w);
                    // Wide floors: a second, larger and offset sample breaks the tiling's grid
                    float2 uvFar = float2(uvY.x * 0.29 + uvY.y * 0.11, uvY.y * 0.29 - uvY.x * 0.11) + 0.37;
                    half3 far = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvFar).rgb;
                    albedo.rgb = lerp(albedo.rgb, albedo.rgb * 0.55 + far * 0.45, w.y);
                #endif
                float2 wq = input.positionWS.xz + input.positionWS.yy * float2(0.61, 0.37);
                float wear = ValueNoise(wq / 7.0) * 0.65 + ValueNoise(wq / 2.3 + 13.1) * 0.35;
                albedo.rgb *= lerp(0.74, 1.2, wear);

                // Normals: each projection's tangent normal swizzled to world (whiteout blend)
                #if defined(TRIPLANAR_DOMINANT)
                    half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                    tX.x *= w.x * (n.x < 0 ? -1.0 : 1.0) + w.y + w.z * (n.z < 0 ? 1.0 : -1.0);
                    half3 tY = tX, tZ = tX; // only the dominant axis' weight is not zero
                #else
                    half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                    half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                    half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                    tX.x *= n.x < 0 ? -1.0 : 1.0;
                    tZ.x *= n.z < 0 ? 1.0 : -1.0;
                #endif
                tX = half3(tX.xy + n.zy, abs(tX.z) * n.x);
                tY = half3(tY.xy + n.xz, abs(tY.z) * n.y);
                tZ = half3(tZ.xy + n.xy, abs(tZ.z) * n.z);
                float3 normalWS = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);

                #if defined(TRIPLANAR_DOMINANT)
                    half occlusion = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv).g;
                #else
                    half occlusion = Triplanar(TEXTURE2D_ARGS(_OcclusionMap, sampler_OcclusionMap), uvX, uvY, uvZ, w).g;
                #endif

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo.rgb * _BaseColor.rgb;
                surface.alpha = 1.0;
                surface.metallic = _Metallic;
                surface.specular = half3(0, 0, 0);
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = LerpWhiteTo(occlusion, _OcclusionStrength);
                surface.emission = half3(0, 0, 0);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalWS;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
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
                color.a = 1.0;
                return color;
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
