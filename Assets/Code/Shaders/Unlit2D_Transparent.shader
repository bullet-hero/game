Shader "Custom/Unlit2D_Transparent"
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
        //
        // The discard tests texture alpha TIMES the authored colour's alpha, and level content
        // authors low alphas deliberately - the menu background writes 0.1-0.3 across its 1000
        // shapes - so any cutoff above that range discards the whole screen rather than a fringe.
        // The materials serialize their own _AlphaCutoff for exactly that reason: a material that
        // does not inherits whatever this line happens to say, which is how the opaque
        // experiment's 0.5 followed the shader back here and rendered nothing at all.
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
            Name "Unlit2D_Transparent"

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
            
            // No UV stream. The shape coordinate is derived from the object-space position instead,
            // which is what lets one shader serve both meshes: the built-in Quad and every baked
            // shape mesh occupy the same [-0.5, 0.5] box, so positionOS.xy + 0.5 is the [0, 1]
            // bounding-box coordinate the quad's TEXCOORD0 used to carry - identical values, no
            // branch, and a per-shape mesh does not have to ship a UV channel it cannot define.

            struct Attributes
            {
                float4 positionOS : POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;   // transformed UV for texture
                half4  color      : COLOR;       // corner gradient, resolved per vertex

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The four-corner gradient is resolved HERE rather than per fragment, and the
            // rasterizer's own interpolation carries it across the triangle for free. Device
            // counters are what decided this: on an Adreno 618 the fragment stage runs at 97% of
            // GPU time with ALU at 69% capacity while the vertex stage sits at 2%, so the three
            // lerps this used to cost per fragment were paid out of the one budget with nothing
            // left, to spare the one budget nothing is using. Freeing that ALU counts twice over -
            // texture latency can only hide underneath other work, and with the ALU saturated
            // there was none, which is why the texture stall sat at 31% against a comparable
            // game's 1%. See SHADER_FIX.md for the measurement this comes from.
            //
            // The result is exact only at the corners. A quad rasterizes as two triangles, so what
            // reaches the fragment is piecewise-linear where it used to be bilinear; the two agree
            // along every edge and along the shared diagonal, and differ inside by the bilinear
            // twist term. Four sharply contrasting corners can show that as a faint seam on the
            // diagonal. Per-shape geometry subdivides these quads, so it shrinks the error.

            Varyings UnlitPassVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                float2 shapeUV = input.positionOS.xy + 0.5;
                output.uv = TRANSFORM_TEX(shapeUV, _BaseMap);

                half4 colorBottom = lerp(_ColorBL, _ColorBR, shapeUV.x);
                half4 colorTop    = lerp(_ColorTL, _ColorTR, shapeUV.x);
                output.color      = lerp(colorBottom, colorTop, shapeUV.y);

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
            // in the texture - the sample is not saved, only the blend is. Removing the fetch too
            // would mean not rasterizing those pixels at all, which needs per-shape geometry
            // instead of a quad; that is a separate, larger change.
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
                half4 color = texColor * input.color;

                clip(color.a - _AlphaCutoff);

                outColor = color;
            }
            
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}