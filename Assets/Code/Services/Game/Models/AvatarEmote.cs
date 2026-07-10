using System;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Services.Game.Models
{
    [Serializable]
    public struct AvatarEmote
    {
        // Static emotes - predefined positioning for avatar objects: hands, eyelids, texts
        // Animated emotes - it's for the future (for release)
        
        public float leftUpperEyelid;
        public float leftLowerEyelid;
        public float rightUpperEyelid;
        public float rightLowerEyelid;

        public string leftEyeText;
        public string rightEyeText;

        public string textLeftTop;
        public string textRightTop;
        public string textLeftBottom;
        public string textRightBottom;

        public static AvatarEmote Default = new()
        {
            leftUpperEyelid = 0f,
            leftLowerEyelid = 0f,
            rightUpperEyelid = 0f,
            rightLowerEyelid = 0f,
            
            leftEyeText = string.Empty,
            rightEyeText = string.Empty,
            
            textLeftTop = string.Empty,
            textRightTop = string.Empty,
            textLeftBottom = string.Empty,
            textRightBottom = string.Empty,
        };

        public void MoveTo(AvatarEmote target, float eyelidsLerpSpeed)
        {
            leftUpperEyelid = BHMath.Lerp01(leftUpperEyelid, target.leftUpperEyelid, eyelidsLerpSpeed);
            leftLowerEyelid = BHMath.Lerp01(leftLowerEyelid, target.leftLowerEyelid, eyelidsLerpSpeed);
            rightUpperEyelid = BHMath.Lerp01(rightUpperEyelid, target.rightUpperEyelid, eyelidsLerpSpeed);
            rightLowerEyelid = BHMath.Lerp01(rightLowerEyelid, target.rightLowerEyelid, eyelidsLerpSpeed);
            
            leftEyeText = target.leftEyeText;
            rightEyeText = target.rightEyeText;
            
            textLeftTop = target.textLeftTop;
            textRightTop = target.textRightTop;
            textLeftBottom = target.textLeftBottom;
            textRightBottom = target.textRightBottom;
        }

        // TODO finish it, add animations, make it more universal
    }
}