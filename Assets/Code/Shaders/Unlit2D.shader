Shader "Custom/Unlit2D"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
//        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _ColorBL("Color BL", Color) = (1,1,1,1)
        _ColorBR("Color BR", Color) = (1,1,1,1)
        _ColorTL("Color TL", Color) = (1,1,1,1)
        _ColorTR("Color TR", Color) = (1,1,1,1)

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
            CBUFFER_END
            
            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP(float4, _BaseMap_ST)
                    // UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBR)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTR)
                UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

                static float4 unity_DOTS_Sampled_BaseMap_ST;
                // static float4 unity_DOTS_Sampled_BaseColor;
                static float4 unity_DOTS_Sampled_ColorBL;
                static float4 unity_DOTS_Sampled_ColorBR;
                static float4 unity_DOTS_Sampled_ColorTL;
                static float4 unity_DOTS_Sampled_ColorTR;

                void SetupDOTSUnlitMaterialPropertyCaches()
                {
                    unity_DOTS_Sampled_BaseMap_ST = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseMap_ST);
                    // unity_DOTS_Sampled_BaseColor  = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
                    unity_DOTS_Sampled_ColorBL    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorBL);
                    unity_DOTS_Sampled_ColorBR    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorBR);
                    unity_DOTS_Sampled_ColorTL    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorTL);
                    unity_DOTS_Sampled_ColorTR    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorTR);
                }

                #undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
                #define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSUnlitMaterialPropertyCaches()

                #define _BaseMap_ST  unity_DOTS_Sampled_BaseMap_ST
                // #define _BaseColor   unity_DOTS_Sampled_BaseColor
                #define _ColorBL     unity_DOTS_Sampled_ColorBL
                #define _ColorBR     unity_DOTS_Sampled_ColorBR
                #define _ColorTL     unity_DOTS_Sampled_ColorTL
                #define _ColorTR     unity_DOTS_Sampled_ColorTR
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

            void UnlitPassFragment(Varyings input, out half4 outColor : SV_Target0)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                half4 colorBottom   = lerp(_ColorBL, _ColorBR, input.uvOriginal.x);
                half4 colorTop      = lerp(_ColorTL, _ColorTR, input.uvOriginal.x);
                half4 gradientColor = lerp(colorBottom, colorTop, input.uvOriginal.y);
                outColor = texColor * gradientColor;
                
                // outColor = texColor * _BaseColor;
            }
            
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}