using System;

namespace BH.Services.Game.Models
{
    [Serializable]
    public struct AvatarEmote
    {
        public string leftEyeText;
        public string rightEyeText;

        public string text1;
        public string text2;
        public string text3;
        public string text4;
        
        // TODO finish it, add animations, make it more universal
        // Start with static emotes - predefined positioning for avatar objects: Hands, eyelids, texts
        // Animated emotes - it's for the future (for release)
    }
}