// The opaque half of the two-shader set. Same body as Unlit2D, three differences that are the whole
// point of it existing: no blend, depth written, and no clip().
//
// Dropping clip() is what makes this worth having. A discard forces the fragment's depth to resolve
// late, which disables early-Z, so an alpha-tested "opaque" shader rejects nothing - that exact
// experiment was run on device and is recorded in SHADER_FIX.md. Per-shape geometry is what removes
// the need for the discard: with real triangles there is no transparent padding left to throw away,
// and only then does ZWrite buy anything.
//
// What it buys, measured: the menu stress case shades ~70 fragments per pixel. With depth rejection
// and a batch-grouped (unordered) draw order the survivors are the harmonic number H(70) = 4.8, i.e.
// roughly 14x fewer shaded fragments. Front-to-back would give 70x, but Entities Graphics exposes no
// way to invert its sort, so 14x is what this is designed around rather than a disappointment.
//
// _Surface must stay 0. RenderMeshUtility.AddComponents reads it off the TEMPLATE material and
// attaches DepthSorted_Tag when it is 1 - and that tag sorts back to front, the single worst order
// for early-Z. The opaque prototype exists precisely to not have it.
//
// The DepthOnly pass below is what makes Depth Priming legal on this shader, and without it priming
// does not merely fail to help - it makes the object VANISH. URP's prepass draws only materials that
// own a "LightMode" = "DepthOnly" pass, then re-draws the opaque queue with ZTest Equal against the
// depth that prepass wrote. A shader with no DepthOnly pass contributes nothing to the prepass, so
// every one of its fragments fails the Equal test afterwards. Its vertex stage must therefore stay
// arithmetically IDENTICAL to the main pass - one reordered MAD and the two passes disagree on the
// last bit of Z, which reads as holes rather than as a shader bug.

Shader "Custom/Unlit2D_Opaque"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        _ColorBL("Color BL", Color) = (1,1,1,1)
        _ColorBR("Color BR", Color) = (1,1,1,1)
        _ColorTL("Color TL", Color) = (1,1,1,1)
        _ColorTR("Color TR", Color) = (1,1,1,1)

        [HideInInspector] _Surface("__surface", Float) = 0.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "IgnoreProjector" = "True"
            "UniversalMaterialType" = "Unlit"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100

        // -------------------------------------
        // Render State Commands
        Blend Off
        ZWrite On
        ZTest LEqual
        Cull [_Cull]

        Pass
        {
            Name "Unlit2D_Opaque"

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
                half4 _ColorBL;
                half4 _ColorBR;
                half4 _ColorTL;
                half4 _ColorTR;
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

                #define _BaseMap_ST   unity_DOTS_Sampled_BaseMap_ST
                #define _ColorBL      unity_DOTS_Sampled_ColorBL
                #define _ColorBR      unity_DOTS_Sampled_ColorBR
                #define _ColorTL      unity_DOTS_Sampled_ColorTL
                #define _ColorTR      unity_DOTS_Sampled_ColorTR
            #endif

            // No UV stream - see Unlit2D.shader. positionOS.xy + 0.5 is the same [0, 1] box
            // coordinate on the built-in Quad and on every baked shape mesh alike.

            struct Attributes
            {
                float4 positionOS : POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half3  color      : COLOR;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings UnlitPassVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                float2 shapeUV = input.positionOS.xy + 0.5;
                output.uv = TRANSFORM_TEX(shapeUV, _BaseMap);

                // half3, not half4: alpha means nothing on this path, and an interpolator is not
                // free. Adreno interpolates varyings on the shader ALUs, so every component carried
                // is recurring per-fragment cost - measured at ~27 ALU per fragment against a shader
                // whose own arithmetic is five or six operations.
                half3 colorBottom = lerp(_ColorBL.rgb, _ColorBR.rgb, shapeUV.x);
                half3 colorTop    = lerp(_ColorTL.rgb, _ColorTR.rgb, shapeUV.x);
                output.color      = lerp(colorBottom, colorTop, shapeUV.y);

                return output;
            }

            void UnlitPassFragment(Varyings input, out half4 outColor : SV_Target0)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                outColor = half4(texColor * input.color, 1.0h);
            }

            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // The same CBUFFER and the same DOTS instancing block as the main pass, even though depth
            // needs none of the colours. Entities Graphics matches a material's property metadata per
            // pass; a pass declaring a shorter block reads its instance data at different offsets.

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _ColorBL;
                half4 _ColorBR;
                half4 _ColorTL;
                half4 _ColorTR;
            CBUFFER_END

            #ifdef UNITY_DOTS_INSTANCING_ENABLED
                UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
                    UNITY_DOTS_INSTANCED_PROP(float4, _BaseMap_ST)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorBR)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTL)
                    UNITY_DOTS_INSTANCED_PROP(float4, _ColorTR)
                UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)
            #endif

            struct DepthAttributes
            {
                float4 positionOS : POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthOnlyVertex(DepthAttributes input)
            {
                DepthVaryings output = (DepthVaryings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // Byte-for-byte the main pass's transform, see the note at the top of the file.
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                return output;
            }

            half4 DepthOnlyFragment(DepthVaryings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                return 0;
            }

            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
