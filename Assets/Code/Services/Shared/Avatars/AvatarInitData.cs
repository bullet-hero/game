using System;
using BH.Core.Models.States;
using BH.SDK.Transforms;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    [Serializable]
    public struct AvatarInitData
    {
        /// <summary> Root layer of the whole avatar, the midpoint of its (0, 1) band </summary>
        public const float BaseLayer = 0.5f;

        [Header("Core")] public RectTransform2D objectTransform;
        public RectTransform2D backgroundShadowTransform;
        public RectTransform2D backgroundTransform;

        [Header("Effects")] public RectTransform2D moveEffectTransform;
        public EffectState moveEffectState;
        public RectTransform2D dashEffectTransform;
        public EffectState dashEffectState;
        public RectTransform2D damageEffectTransform;
        public EffectState damageEffectState;

        [Header("Rings")] public RectTransform2D hitboxRingTransform;
        public RectTransform2D shieldRingTransform;
        public RectTransform2D pingRingTransform;

        [Header("Eyes")] public RectTransform2D eyesContainerTransform;
        [Space] public RectTransform2D leftEyeContainerTransform;
        public RectTransform2D leftEyeTransform;
        public RectTransform2D leftEyeTextTransform;
        [Space] public RectTransform2D rightEyeContainerTransform;
        public RectTransform2D rightEyeTransform;
        public RectTransform2D rightEyeTextTransform;

        [Header("Texts")] public RectTransform2D textsContainerTransform;
        public RectTransform2D textLeftTopTransform;
        public RectTransform2D textRightTopTransform;
        public RectTransform2D textLeftBottomTransform;
        public RectTransform2D textRightBottomTransform;

        [Header("Hands")] public RectTransform2D handsContainerTransform;
        public RectTransform2D leftHandTransform;
        public RectTransform2D rightHandTransform;

        // The avatar renders inside the (0, 1) layer band: children are parent-relative and must stay inside
        // +0.5/-0.4 (the bottom tenth is the control cursor's). Written for ONE avatar owning the band.
        // Docs/Issues/AVATAR_HUD_HISTORY.md

        public static AvatarInitData Default => new()
        {
            objectTransform = BaseLayerTransform,
            backgroundShadowTransform = RectTransform2D.Default,
            backgroundTransform = RectTransform2D.Default,

            moveEffectTransform = RectTransform2D.Default,
            moveEffectState = EffectState.Default,
            dashEffectTransform = RectTransform2D.Default,
            dashEffectState = EffectState.Default,
            damageEffectTransform = BaseLayerTransform,
            damageEffectState = EffectState.Default,

            hitboxRingTransform = LayerOffsetTransform(HitboxRingLayerOffset),
            shieldRingTransform = LayerOffsetTransform(ShieldRingLayerOffset),
            pingRingTransform = LayerOffsetTransform(PingRingLayerOffset),

            eyesContainerTransform = RectTransform2D.Default,

            leftEyeContainerTransform = RectTransform2D.Default,
            leftEyeTransform = RectTransform2D.Default,
            leftEyeTextTransform = RectTransform2D.Default,

            rightEyeContainerTransform = RectTransform2D.Default,
            rightEyeTransform = RectTransform2D.Default,
            rightEyeTextTransform = RectTransform2D.Default,

            textsContainerTransform = RectTransform2D.Default,
            textLeftTopTransform = RectTransform2D.Default,
            textRightTopTransform = RectTransform2D.Default,
            textLeftBottomTransform = RectTransform2D.Default,
            textRightBottomTransform = RectTransform2D.Default,

            handsContainerTransform = RectTransform2D.Default,
            leftHandTransform = RectTransform2D.Default,
            rightHandTransform = RectTransform2D.Default,
        };

        // The hitbox ring is the skeleton and goes UNDER the body (shadow -0.1, body +0.0001); the sweeps
        // stay above.

        /// <summary> Layer offset of the hitbox ring: under the body, over the shadow. </summary>
        public const float HitboxRingLayerOffset = -0.05f;

        /// <summary> Layer offset of the shield ring: outside the body, over the hands it crosses. </summary>
        public const float ShieldRingLayerOffset = 0.3f;

        /// <summary> Layer offset of the ping ring: over everything the avatar owns. </summary>
        public const float PingRingLayerOffset = 0.35f;

        /// <summary> Default transform sitting on <see cref="BaseLayer"/> instead of layer 0 </summary>
        private static RectTransform2D BaseLayerTransform
        {
            get
            {
                var transform = RectTransform2D.Default;
                transform.layer = BaseLayer;
                return transform;
            }
        }

        /// <summary> Default transform lifted by <paramref name="layerOffset"/> within the band -
        /// a child's layer is parent-relative, so this is an offset and not a layer. </summary>
        private static RectTransform2D LayerOffsetTransform(float layerOffset)
        {
            var transform = RectTransform2D.Default;
            transform.layer = layerOffset;
            return transform;
        }
    }
}