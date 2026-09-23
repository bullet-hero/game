// Composites the UI Toolkit panel texture over the finished frame. Two composite passes, not one,
// because whether UI Toolkit leaves premultiplied or straight alpha in a target texture is not
// documented anywhere and shows up only as a wrong edge (a dark halo around text for the wrong
// choice). The feature picks the pass; premultiplied is the default, since drawing with standard
// blending into a cleared transparent target produces premultiplied content.
//
// The third pass paints the letterbox bars, and it samples nothing at all - the feature draws it once
// per bar with the viewport set to that bar, so the geometry IS the mask and no rect has to be
// reasoned about in UV space (where the platform's UV origin would have to be resolved a second
// time). See LetterboxRects for why the bars need painting rather than clearing.
//
// The fourth pass draws the level frame itself, scaled down into the letterbox rect from a
// full-screen copy of the finished backbuffer. `Blend Off` rather than a composite blend: it
// REPLACES what URP left under it, which is the same frame stretched across the whole screen, and
// blending the two would show both. See GameCameraService for why the frame arrives stretched.
Shader "Hidden/BH/OverlayUIComposite"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "CompositePremultiplied"
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
            }
            ENDHLSL
        }

        Pass
        {
            Name "CompositeStraight"
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
            }
            ENDHLSL
        }

        Pass
        {
            Name "LetterboxFill"
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return half4(0.0h, 0.0h, 0.0h, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "LevelFrame"
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
