using System;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Game.Models
{
    [Serializable]
    public struct AvatarRunData
    {
        public AvatarShowMask showMask;
        public float2 avatarPosition;
        public float avatarAngle;
        public float avatarScale;
        public float backgroundSquish;
        [Space]
        public float2 eyesPosition;
        public float eyesAngle;
        public float2 eyesScale;
        [Space]
        public float leftUpperEyelid;
        public float leftLowerEyelid;
        public float rightUpperEyelid;
        public float rightLowerEyelid;
        [Space]
        public float handsAngle;
        public float2 leftHandPosition;
        public float leftHandAngle;
        public float leftHandScale;
        public float leftHandSquish;
        public float2 rightHandPosition;
        public float rightHandAngle;
        public float rightHandScale;
        public float rightHandSquish;
        [Space]
        public string leftEyeText;
        public string rightEyeText;
        public string textLeftTop;
        public string textRightTop;
        public string textLeftBottom;
        public string textRightBottom;
        
        // TODO make some kind of animation engine for player

        public static AvatarRunData Default => new()
        {
            showMask = (AvatarShowMask)byte.MaxValue,
            
            avatarPosition = defaults.position,
            avatarAngle = defaults.rotation,
            avatarScale = defaults.scaleUniform,
            backgroundSquish = 0f,
            
            eyesPosition = defaults.position,
            eyesAngle = defaults.rotation,
            eyesScale = defaults.scale,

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

            leftEyeText = string.Empty,
            rightEyeText = string.Empty,
            textLeftTop = string.Empty,
            textRightTop = string.Empty,
            textLeftBottom = string.Empty,
            textRightBottom = string.Empty,
        };
    }
}