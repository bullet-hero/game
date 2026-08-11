Shader "Custom/Unlit_Source"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Cutoff("AlphaCutout", Range(0.0, 1.0)) = 0.5

        // BlendMode
        
        [HideInInspector] _Surface("__surface", Float) = 1.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "IgnoreProjector" = "True"
            "UniversalMaterialType" = "Unlit"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100

        // -------------------------------------
        // Render State Commands
        Blend [_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
        ZWrite [_ZWrite]
        Cull Off

        Pass
        {
            Name "Unlit"

            HLSLPROGRAM
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex UnlitPassVertex
            #pragma fragment UnlitPassFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ALPHAMODULATE_ON

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Includes
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            #ifndef UNIVERSAL_INPUT_SURFACE_INCLUDED
            #define UNIVERSAL_INPUT_SURFACE_INCLUDED
            
            #ifndef UNITY_DEBUG_MIPMAP_STREAMING_MACROS_INCLUDED
            #define UNITY_DEBUG_MIPMAP_STREAMING_MACROS_INCLUDED
            
            // Beware that this macro is used in constant buffers, so this should not change in size based on conditionals
            #define UNITY_TEXTURE_STREAMING_DEBUG_VARS        \
                float4 unity_MipmapStreaming_DebugTex_ST;        \
                float4 unity_MipmapStreaming_DebugTex_TexelSize; \
                float4 unity_MipmapStreaming_DebugTex_MipInfo;   \
                float4 unity_MipmapStreaming_DebugTex_StreamInfo;
            
            // Beware that this macro is used in constant buffers, so this should not change in size based on conditionals
            #define UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(tex) \
                float4 tex##_MipInfo;                                  \
                float4 tex##_StreamInfo;
            
            #endif // UNITY_DEBUG_MIPMAP_STREAMING_MACROS_INCLUDED
            
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            
            ///////////////////////////////////////////////////////////////////////////////
            //                      Material Property Helpers                            //
            ///////////////////////////////////////////////////////////////////////////////
            half Alpha(half albedoAlpha, half4 color, half cutoff)
            {
            #if !defined(_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A) && !defined(_GLOSSINESS_FROM_BASE_ALPHA)
                half alpha = albedoAlpha * color.a;
            #else
                half alpha = color.a;
            #endif
            
                alpha = AlphaDiscard(alpha, cutoff);
            
                return alpha;
            }
            
            half4 SampleAlbedoAlpha(float2 uv, TEXTURE2D_PARAM(albedoAlphaMap, sampler_albedoAlphaMap))
            {
                return half4(SAMPLE_TEXTURE2D(albedoAlphaMap, sampler_albedoAlphaMap, uv));
            }
            
            half3 SampleNormal(float2 uv, TEXTURE2D_PARAM(bumpMap, sampler_bumpMap), half scale = half(1.0))
            {
            #ifdef _NORMALMAP
                half4 n = SAMPLE_TEXTURE2D(bumpMap, sampler_bumpMap, uv);
                #if BUMP_SCALE_NOT_SUPPORTED
                    return UnpackNormal(n);
                #else
                    return UnpackNormalScale(n, scale);
                #endif
            #else
                return half3(0.0h, 0.0h, 1.0h);
            #endif
            }
            
            half3 SampleEmission(float2 uv, half3 emissionColor, TEXTURE2D_PARAM(emissionMap, sampler_emissionMap))
            {
            #ifndef _EMISSION
                return 0;
            #else
                return SAMPLE_TEXTURE2D(emissionMap, sampler_emissionMap, uv).rgb * emissionColor;
            #endif
            }
            
            #endif
            
            
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                half4 _BaseColor;
                half _Cutoff;
                half _Surface;
                UNITY_TEXTURE_STREAMING_DEBUG_VARS;
            CBUFFER_END
            
            #ifdef UNITY_DOTS_INSTANCING_ENABLED
            UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
                UNITY_DOTS_INSTANCED_PROP(float , _Cutoff)
                UNITY_DOTS_INSTANCED_PROP(float , _Surface)
            UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)
            
            static float4 unity_DOTS_Sampled_BaseColor;
            static float  unity_DOTS_Sampled_Cutoff;
            static float  unity_DOTS_Sampled_Surface;
            
            void SetupDOTSUnlitMaterialPropertyCaches()
            {
                unity_DOTS_Sampled_BaseColor     = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
                unity_DOTS_Sampled_Cutoff        = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Cutoff);
                unity_DOTS_Sampled_Surface       = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Surface);
            }
            
            #undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
            #define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSUnlitMaterialPropertyCaches()
            
            #define _BaseColor          unity_DOTS_Sampled_BaseColor
            #define _Cutoff             unity_DOTS_Sampled_Cutoff
            #define _Surface            unity_DOTS_Sampled_Surface
            
            #endif
            
            #ifndef URP_UNLIT_FORWARD_PASS_INCLUDED
            #define URP_UNLIT_FORWARD_PASS_INCLUDED
            
            #ifndef UNLIT_INCLUDED
            #define UNLIT_INCLUDED
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Input.hlsl"
            
            #ifndef UNIVERSAL_SURFACE_DATA_INCLUDED
            #define UNIVERSAL_SURFACE_DATA_INCLUDED
            
            // Must match Universal ShaderGraph master node
            struct SurfaceData
            {
                half3 albedo;
                half3 specular;
                half  metallic;
                half  smoothness;
                half3 normalTS;
                half3 emission;
                half  occlusion;
                half  alpha;
                half  clearCoatMask;
                half  clearCoatSmoothness;
            };
            
            #endif
            
            half4 UniversalFragmentUnlit(InputData inputData, SurfaceData surfaceData)
            {
                half3 albedo = surfaceData.albedo;
                
                half4 finalColor = half4(albedo + surfaceData.emission, surfaceData.alpha);
            
                return finalColor;
            }
            
            // Deprecated: Use the version which takes "SurfaceData" instead of passing all of these arguments.
            half4 UniversalFragmentUnlit(InputData inputData, half3 color, half alpha)
            {
                SurfaceData surfaceData;
            
                surfaceData.albedo = color;
                surfaceData.alpha = alpha;
                surfaceData.emission = 0;
                surfaceData.metallic = 0;
                surfaceData.occlusion = 1;
                surfaceData.smoothness = 1;
                surfaceData.specular = 0;
                surfaceData.clearCoatMask = 0;
                surfaceData.clearCoatSmoothness = 1;
                surfaceData.normalTS = half3(0, 0, 1);
            
                return UniversalFragmentUnlit(inputData, surfaceData);
            }
            
            #endif

            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            
            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float fogCoord : TEXCOORD1;
                float4 positionCS : SV_POSITION;
            
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            
            void InitializeInputData(Varyings input, out InputData inputData)
            {
                inputData = (InputData)0;
                inputData.positionWS = float3(0, 0, 0);
                inputData.normalWS = half3(0, 0, 1);
                inputData.viewDirectionWS = half3(0, 0, 1);
                inputData.shadowCoord = 0;
                inputData.fogCoord = 0;
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI = half3(0, 0, 0);
                inputData.normalizedScreenSpaceUV = 0;
                inputData.shadowMask = half4(1, 1, 1, 1);
            }
            
            Varyings UnlitPassVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
            
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
            
                output.positionCS = vertexInput.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                #if defined(_FOG_FRAGMENT)
                output.fogCoord = vertexInput.positionVS.z;
                #else
                output.fogCoord = ComputeFogFactor(vertexInput.positionCS.z);
                #endif
                
                return output;
            }
            
            void UnlitPassFragment(
                Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            
                half2 uv = input.uv;
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half3 color = texColor.rgb * _BaseColor.rgb;
                half alpha = texColor.a * _BaseColor.a;
            
                alpha = AlphaDiscard(alpha, _Cutoff);
                color = AlphaModulate(color, alpha);
                
                InputData inputData;
                InitializeInputData(input, inputData);
            
            #ifdef _DBUFFER
                ApplyDecalToBaseColor(input.positionCS, color);
            #endif
            
                half4 finalColor = UniversalFragmentUnlit(inputData, color, alpha);
            
            #if defined(_SCREEN_SPACE_OCCLUSION) && !defined(_SURFACE_TYPE_TRANSPARENT)
                float2 normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(normalizedScreenSpaceUV);
                finalColor.rgb *= aoFactor.directAmbientOcclusion;
            #endif
            
                half fogFactor = 0;
            #if defined(_FOG_FRAGMENT)
                bool anyFogEnabled = false;
                
                #if defined(FOG_LINEAR_KEYWORD_DECLARED)
                if (FOG_LINEAR)
                    anyFogEnabled = true;
                #endif
                
                #if defined(FOG_EXP_KEYWORD_DECLARED)
                if (FOG_EXP)
                    anyFogEnabled = true;
                #endif
                
                #if defined(FOG_EXP2_KEYWORD_DECLARED)
                if (FOG_EXP2)
                    anyFogEnabled = true;
                #endif
                
                if (anyFogEnabled)
                {
                    float viewZ = -input.fogCoord;
                    float nearToFarZ = max(viewZ - _ProjectionParams.y, 0);
                    fogFactor = ComputeFogFactorZ0ToFar(nearToFarZ);
                }
            #else // #if defined(_FOG_FRAGMENT)
                fogFactor = input.fogCoord;
            #endif // #if defined(_FOG_FRAGMENT)
                finalColor.rgb = MixFog(finalColor.rgb, fogFactor);
                finalColor.a = OutputAlpha(finalColor.a, IsSurfaceTypeTransparent(_Surface));
            
                outColor = finalColor;
            
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            
            #endif



            
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
