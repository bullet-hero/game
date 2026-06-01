using System;

namespace BH.Services.Game.Models
{
    [Serializable]
    public struct AvatarRunData
    {
        public float avatarAngle;
        public float backgroundSquish;
            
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
    }
}