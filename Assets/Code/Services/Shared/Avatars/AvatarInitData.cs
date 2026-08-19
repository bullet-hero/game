using System;
using BH.Core.Models.States;
using BH.Shared.Transforms;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    [Serializable]
    public struct AvatarInitData
    {
        /// <summary> Root layer of the whole avatar, the midpoint of its (-1, 0) band </summary>
        public const float BaseLayer = -0.5f;

        [Header("Core")]
        public RectTransform2D objectTransform;
        public RectTransform2D backgroundShadowTransform;
        public RectTransform2D backgroundTransform;
        
        [Header("Effects")]
        public RectTransform2D moveEffectTransform;
        public EffectState moveEffectState;
        public RectTransform2D dashEffectTransform;
        public EffectState dashEffectState;
        public RectTransform2D damageEffectTransform;
        public EffectState damageEffectState;
        
        [Header("Eyes")]
        public RectTransform2D eyesContainerTransform;
        [Space]
        public RectTransform2D leftEyeContainerTransform;
        public RectTransform2D leftEyeTransform;
        public RectTransform2D leftUpperEyelidTransform;
        public RectTransform2D leftLowerEyelidTransform;
        public RectTransform2D leftEyeTextTransform;
        [Space]
        public RectTransform2D rightEyeContainerTransform;
        public RectTransform2D rightEyeTransform;
        public RectTransform2D rightUpperEyelidTransform;
        public RectTransform2D rightLowerEyelidTransform;
        public RectTransform2D rightEyeTextTransform;
        
        [Header("Texts")]
        public RectTransform2D textsContainerTransform;
        public RectTransform2D textLeftTopTransform;
        public RectTransform2D textRightTopTransform;
        public RectTransform2D textLeftBottomTransform;
        public RectTransform2D textRightBottomTransform;
        
        [Header("Hands")]
        public RectTransform2D handsContainerTransform;
        public RectTransform2D leftHandTransform;
        public RectTransform2D rightHandTransform;

        // The avatar always renders inside the (-1, 0) layer band, so level content on layer 0 is
        // guaranteed to draw in front of it and content on layer -1 behind it. BaseLayer is that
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
            
            eyesContainerTransform = RectTransform2D.Default,
            
            leftEyeContainerTransform = RectTransform2D.Default,
            leftEyeTransform = RectTransform2D.Default,
            leftUpperEyelidTransform = RectTransform2D.Default,
            leftLowerEyelidTransform = RectTransform2D.Default,
            leftEyeTextTransform = RectTransform2D.Default,
            
            rightEyeContainerTransform = RectTransform2D.Default,
            rightEyeTransform = RectTransform2D.Default,
            rightUpperEyelidTransform = RectTransform2D.Default,
            rightLowerEyelidTransform = RectTransform2D.Default,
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
    }
}