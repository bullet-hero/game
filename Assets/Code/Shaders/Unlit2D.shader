Shader "Custom/Unlit2D"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        
        // sad, but can't use matrix for colors
        _ColorBL("Color BL", Color) = (1,1,1,1)
        _ColorBR("Color BR", Color) = (1,1,1,1)
        _ColorTL("Color TL", Color) = (1,1,1,1)
        _ColorTR("Color TR", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Unlit"
        }
        LOD 100

        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Unlit2D"

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ALPHAMODULATE_ON

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _ColorBL;
                half4  _ColorBR;
                half4  _ColorTL;
                half4  _ColorTR;
            CBUFFER_END

            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP(float4, _BaseMap_ST)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBR)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTR)
                UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

                static float4 unity_DOTS_Sampled_BaseMap_ST;
                static float4 unity_DOTS_Sampled_ColorBL;
                static float4 unity_DOTS_Sampled_ColorBR;
                static float4 unity_DOTS_Sampled_ColorTL;
                static float4 unity_DOTS_Sampled_ColorTR;

                void SetupDOTSUnlitMaterialPropertyCaches()
                {
                    unity_DOTS_Sampled_BaseMap_ST = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseMap_ST);
                    unity_DOTS_Sampled_ColorBL    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorBL);
                    unity_DOTS_Sampled_ColorBR    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorBR);
                    unity_DOTS_Sampled_ColorTL    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorTL);
                    unity_DOTS_Sampled_ColorTR    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _ColorTR);
                }

                #undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
                #define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSUnlitMaterialPropertyCaches()

                #define _BaseMap_ST     unity_DOTS_Sampled_BaseMap_ST
                #define _ColorBL unity_DOTS_Sampled_ColorBL
                #define _ColorBR unity_DOTS_Sampled_ColorBR
                #define _ColorTL unity_DOTS_Sampled_ColorTL
                #define _ColorTR unity_DOTS_Sampled_ColorTR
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
                float2 uv         : TEXCOORD0; // transformed UV for texture
                float2 uvOriginal : TEXCOORD1; // original UV for gradient
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.uvOriginal = input.uv;
                
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 tex_color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 color_bottom   = lerp(_ColorBL, _ColorBR, input.uvOriginal.x);
                half4 color_top      = lerp(_ColorTL, _ColorTR, input.uvOriginal.x);
                half4 gradient_color = lerp(color_bottom, color_top, input.uvOriginal.y);

                return tex_color * gradient_color;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}