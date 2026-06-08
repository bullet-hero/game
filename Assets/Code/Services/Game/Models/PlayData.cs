using System;
using NaughtyAttributes;

namespace BH.Services.Game.Models
{
    [Serializable]
    public class PlayData
    {
        public bool playLevel = true;
        public float timeLevel;
        public bool playInframe = true;
        public float timeInframe;
        public float speedModifier = 1f;
        
        [ReadOnly] public int frameLevel;
        [ReadOnly] public bool initialized;
    }
}
