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

        // The avatar always renders inside the (0, 1) layer band, so level content on layer 0 is
        // guaranteed to draw behind it and content on layer 1 in front of it - the DEFAULT layer an
        // object is created on is the one behind, because the avatar is the one thing that must stay
        // readable and a level authored without thinking about draw order must not bury it. The two
        // edges of the band are ValueRules.LastLayerBehindPlayer / FirstLayerAbovePlayer, which the
        // Afterbeat crossing reads as well. BaseLayer is that
        // band's midpoint and belongs to the root object only - every other part is a child and its
        // layer is parent-relative (RectTransform2D.Apply does layer += parent.layer), so each child
        // offset authored in AvatarSettings must stay inside +0.5/-0.4 or the avatar leaks out of the
        // band. The asymmetry is not a typo: the bottom tenth of the band belongs to the control cursor
        // (Services.Root's InframeCursorService.CursorBandTop), which has to draw behind EVERY part of
        // the avatar - it is the point the avatar is being sent to, and a pointer the player's own body
        // hides is one they cannot aim with. Lowering an offset past -0.4 puts that part behind the
        // cursor instead. The damage effect is the one exception: AvatarData.Add parents it to ObjectId.Null
        // (it stays at the world position it was spawned at, see AvatarRunData.damageEffectPosition),
        // so its layer is absolute and carries BaseLayer itself instead of an offset.
        //
        // EVERY NUMBER HERE IS WRITTEN AGAINST ONE AVATAR OWNING THE WHOLE BAND, which is what a
        // single-player session is. Multiplayer divides the band into a slot per avatar and scales
        // these offsets into it - ValueRules.MaxAvatars / MinAvatarSlotWidth carry that reservation
        // and the reasoning behind the cap. Nothing does it yet, so nothing here is scaled.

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

        // THE HITBOX RING IS THE SKELETON AND GOES UNDER THE BODY, which is the author's framing and
        // not a layering detail: the shell hides it while the avatar is whole, and a body coming
        // apart is what lets it through. So at full health the hitbox is not visible at all - that
        // is the intended trade, and it is why the ring's opacity slider only matters once the
        // player is in trouble.
        //
        // Between the shadow (-0.1) and the body (+0.0001), so the shadow still draws behind
        // everything. The two sweeps stay ABOVE the whole avatar - they are events rather than
        // anatomy, and one of them is an answer to "where am I" that a body must not swallow. All
        // three stay inside the +0.5/-0.4 window the band allows.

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