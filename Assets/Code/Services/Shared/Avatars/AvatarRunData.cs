using System;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    [Serializable]
    public struct AvatarRunData
    {
        public AvatarShowMask showMask;
        [Header("Core")]
        public float2 avatarPosition;
        public float avatarAngle;
        public float avatarScale;
        public float backgroundSquish;
        [Header("Eyes")]
        public float2 eyesPosition;
        public float eyesAngle;
        public float2 eyesScale;
        public string leftEyeText;
        public string rightEyeText;
        [Header("Eyelids")]
        public float leftUpperEyelid;
        public float leftLowerEyelid;
        public float rightUpperEyelid;
        public float rightLowerEyelid;
        [Header("Hands")]
        public float handsAngle;
        [Space]
        public float2 leftHandPosition;
        public float leftHandAngle;
        public float leftHandScale;
        public float leftHandSquish;
        [Space]
        public float2 rightHandPosition;
        public float rightHandAngle;
        public float rightHandScale;
        public float rightHandSquish;
        [Header("Shadows")]
        public float2 backgroundShadowOffset;
        [Header("Effects")]
        public bool renderMoveEffect;
        public float2 moveEffectStartVelocityMin;
        public float2 moveEffectStartVelocityMax;
        public float2 moveEffectScales;
        [Space]
        public bool renderDashEffect;
        public float2 dashEffectStartVelocityMin;
        public float2 dashEffectStartVelocityMax;
        public float2 dashEffectScales;
        [Space]
        public bool renderDamageEffect;
        public float2 damageEffectPosition;
        [Header("Texts")]
        public float2 textsPosition;
        public float textsAngle;
        public float2 textsScale;
        public string textLeftTop;
        public string textRightTop;
        public string textLeftBottom;
        public string textRightBottom;
        
        public static AvatarRunData Default => new()
        {
            showMask = (AvatarShowMask)int.MaxValue,
            
            avatarPosition = defaults.position,
            avatarAngle = defaults.rotation,
            avatarScale = defaults.scaleUniform,
            backgroundSquish = 0f,
            
            eyesPosition = defaults.position,
            eyesAngle = defaults.rotation,
            eyesScale = defaults.scale,
            leftEyeText = string.Empty,
            rightEyeText = string.Empty,

            leftUpperEyelid = 0f,
            leftLowerEyelid = 0f,
            rightUpperEyelid = 0f,
            rightLowerEyelid = 0f,
            
            handsAngle = defaults.rotation,
            leftHandPosition = new float2(-0.57f, -0.256f),
            leftHandAngle = math.radians(30f),
            leftHandScale = 0.25f,
            leftHandSquish = 0f,
            rightHandPosition = new float2(0.57f, -0.256f),
            rightHandAngle = math.radians(-30f),
            rightHandScale = 0.25f,
            rightHandSquish = 0f,
            
            backgroundShadowOffset = float2.zero,
            
            renderMoveEffect = false,
            moveEffectStartVelocityMin = float2.zero,
            moveEffectStartVelocityMax = float2.zero,
            moveEffectScales = new float2(3f, 1f),
            
            renderDashEffect = false,
            dashEffectStartVelocityMin = float2.zero,
            dashEffectStartVelocityMax = float2.zero,
            dashEffectScales = new float2(3f, 1f),
            
            renderDamageEffect = false,
            damageEffectPosition = float2.zero,

            textsPosition = defaults.position,
            textsAngle = defaults.rotation,
            textsScale = defaults.scale,
            textLeftTop = string.Empty,
            textRightTop = string.Empty,
            textLeftBottom = string.Empty,
            textRightBottom = string.Empty,
        };
    }
}