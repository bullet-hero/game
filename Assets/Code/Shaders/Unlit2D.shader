Shader "Custom/Unlit2D"
{
    Properties
    {
        // Main texture – [MainTexture] attribute helps URP utilities like ScriptableRenderPass
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        // Color modulation – must be named _BaseColor for URPMaterialPropertyBaseColor in ECS
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Unlit"   // Required for ECS recognition
        }
        LOD 100

        // Hardcoded render states
        Cull Back                         // Draw front faces only
        ZWrite Off                        // Transparent objects skip depth writing
        Blend SrcAlpha OneMinusSrcAlpha   // Standard alpha blending

        Pass
        {
            Name "Unlit2D"

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex vert
            #pragma fragment frag

            // Shader features required for URP/ECS compatibility
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ALPHAMODULATE_ON

            // Standard GPU instancing + DOTS instancing
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // Core URP library – provides TransformObjectToHClip and other macros
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Texture and sampler declarations
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            // Material property constant buffer – only properties that appear in the Properties block
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;   // Tiling & offset
                half4  _BaseColor;    // Color modulation
            CBUFFER_END

            // --------------------------------------------------------------------
            // DOTS Instancing: register _BaseColor as an instanced property.
            // This allows URPMaterialProperties to write some values.
            // --------------------------------------------------------------------
            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
                    UNITY_DOTS_INSTANCED_PROP(float4, _BaseMap_ST)
                UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

                static float4 unity_DOTS_Sampled_BaseColor;
                static float4 unity_DOTS_Sampled_BaseMap_ST;

                void SetupDOTSUnlitMaterialPropertyCaches()
                {
                    unity_DOTS_Sampled_BaseColor = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
                    unity_DOTS_Sampled_BaseMap_ST = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseMap_ST);
                }

                #undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
                #define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSUnlitMaterialPropertyCaches()

                // Override the constant-buffer _BaseColor with the DOTS-instanced value
                #define _BaseColor unity_DOTS_Sampled_BaseColor
                #define _BaseMap_ST  unity_DOTS_Sampled_BaseMap_ST
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;   // Object-space position
                float2 uv         : TEXCOORD0;  // UV coordinates
                UNITY_VERTEX_INPUT_INSTANCE_ID  // Instance index for GPU instancing
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION; // Clip-space position
                float2 uv         : TEXCOORD0;   // UV passed to fragment
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                // Transform to clip space using the per-instance matrix
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Apply tiling and offset to UVs
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Sample the texture and modulate by the color
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                color *= _BaseColor;
                return color;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}