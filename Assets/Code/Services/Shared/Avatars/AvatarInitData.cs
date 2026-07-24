using System;
using BH.Core.Models.States;
using BH.Shared.Transforms;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    [Serializable]
    public struct AvatarInitData
    {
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

        public static AvatarInitData Default => new()
        {
            objectTransform = RectTransform2D.Default,
            backgroundShadowTransform = RectTransform2D.Default,
            backgroundTransform = RectTransform2D.Default,
            
            moveEffectTransform = RectTransform2D.Default,
            moveEffectState = EffectState.Default,
            dashEffectTransform = RectTransform2D.Default,
            dashEffectState = EffectState.Default,
            damageEffectTransform = RectTransform2D.Default,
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
    }
}