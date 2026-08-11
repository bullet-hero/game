// This file used to declare Shader "Custom/Unlit2D" as well, colliding with Unlit2D.shader: two
// shader assets under one name make Shader.Find return an arbitrary one of the pair and leave the
// Editor free to resolve a material's shader to the other asset. Materials bind by GUID, so the
// project kept working, but the name had to stop being ambiguous before anything relies on lookup.
//
// It now holds the pre-optimization copy of Unlit2D.shader - the per-fragment gradient, before it
// moved to the vertex stage. Nothing references it. Delete it once the vertex gradient is confirmed
// on device; it exists only as the rollback.

Shader "Custom/Unlit2D_Source"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
//        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _ColorBL("Color BL", Color) = (1,1,1,1)
        _ColorBR("Color BR", Color) = (1,1,1,1)
        _ColorTL("Color TL", Color) = (1,1,1,1)
        _ColorTR("Color TR", Color) = (1,1,1,1)

        // 0.003 is just under 1/255, so nothing that could round to a visible value is dropped.
        // Raise it to trade a hairline of edge fade for fewer blended fragments; set it below 0
        // to disable the discard entirely (useful when A/B measuring on device).
        _AlphaCutoff("Alpha Cutoff", Range(-0.01, 1.0)) = 0.003

        [HideInInspector] _Surface("__surface", Float) = 1.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "UniversalMaterialType" = "Unlit"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100

        // -------------------------------------
        // Render State Commands
        // Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha // 5 10, 1, 10 for _Surface = 1
        Blend [_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
        ZWrite [_ZWrite]
        Cull [_Cull]

        Pass
        {
            Name "Unlit2D"

            HLSLPROGRAM
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex UnlitPassVertex
            #pragma fragment UnlitPassFragment
            
            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            
            // -------------------------------------
            // Includes
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                // half4 _BaseColor;
                half4 _ColorBL;
                half4 _ColorBR;
                half4 _ColorTL;
                half4 _ColorTR;
                half _AlphaCutoff;
            CBUFFER_END

            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP(float4, _BaseMap_ST)
                    // UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBR)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTR)
                    UNITY_DOTS_INSTANCED_PROP(float , _AlphaCutoff)
                UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

                static float4 unity_DOTS_Sampled_BaseMap_ST;
                // static float4 unity_DOTS_Sampled_BaseColor;
                static float4 unity_DOTS_Sampled_ColorBL;
                static float4 unity_DOTS_Sampled_ColorBR;
                static float4 unity_DOTS_Sampled_ColorTL;
                static float4 unity_DOTS_Sampled_ColorTR;
                static float  unity_DOTS_Sampled_AlphaCutoff;

                void SetupDOTSUnlitMaterialPropertyCaches()
                {
                    unity_DOTS_Sampled_BaseMap_ST = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseMap_ST);
                    // unity_DOTS_Sampled_BaseColor  = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
                    unity_DOTS_Sampled_ColorBL    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorBL);
                    unity_DOTS_Sampled_ColorBR    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorBR);
                    unity_DOTS_Sampled_ColorTL    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorTL);
                    unity_DOTS_Sampled_ColorTR    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorTR);
                    unity_DOTS_Sampled_AlphaCutoff = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _AlphaCutoff);
                }

                #undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
                #define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSUnlitMaterialPropertyCaches()

                #define _BaseMap_ST   unity_DOTS_Sampled_BaseMap_ST
                // #define _BaseColor   unity_DOTS_Sampled_BaseColor
                #define _ColorBL      unity_DOTS_Sampled_ColorBL
                #define _ColorBR      unity_DOTS_Sampled_ColorBR
                #define _ColorTL      unity_DOTS_Sampled_ColorTL
                #define _ColorTR      unity_DOTS_Sampled_ColorTR
                #define _AlphaCutoff  unity_DOTS_Sampled_AlphaCutoff
            #endif
            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;   // transformed UV for texture
                float2 uvOriginal : TEXCOORD1;   // original UV for gradient
            
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings UnlitPassVertex(Attributes input)
            {
                Varyings output;
                
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            
                // VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                // output.positionCS = vertexInput.positionCS;
                
                // float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // output.positionCS = TransformWorldToHClip(positionWS);
                
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.uvOriginal = input.uv;
                
                return output;
            }

            // The quad is always the shape's bounding rect, so most of what gets rasterized is
            // fully transparent atlas padding - averaged over the 80 built-in presets a shape
            // covers only ~29% of its own quad, and as little as ~3% for the thin outline ones
            // (Triangle_T32). Without this discard every one of those empty fragments still pays
            // for a full blend, i.e. a framebuffer read-modify-write that provably cannot change
            // the pixel. With 1000+ overlapping quads that is the dominant mobile GPU cost.
            //
            // The discard can only run AFTER the texture fetch, because the alpha it tests lives
            // in the texture - the sample and the ALU below are not saved, only the blend is.
            // Removing the fetch too would mean not rasterizing those pixels at all, which needs
            // per-shape geometry instead of a quad; that is a separate, larger change.
            //
            // The usual "discard defeats early-Z / TBDR hidden-surface removal" warning does not
            // apply here: this material renders with _ZWrite 0 in the transparent queue, so there
            // is no depth rejection to lose. Revisit this comment if the material ever gains
            // depth writes.

            void UnlitPassFragment(Varyings input, out half4 outColor : SV_Target0)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                half4 colorBottom   = lerp(_ColorBL, _ColorBR, input.uvOriginal.x);
                half4 colorTop      = lerp(_ColorTL, _ColorTR, input.uvOriginal.x);
                half4 gradientColor = lerp(colorBottom, colorTop, input.uvOriginal.y);
                half4 color = texColor * gradientColor;

                clip(color.a - _AlphaCutoff);

                outColor = color;
                // outColor = texColor * _BaseColor;
            }
            
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}