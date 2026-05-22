using System;
using NaughtyAttributes;

namespace BH.Services.Game.Models
{
    [Serializable]
    public class PlayData
    {
        public bool play = true;
        public float timeCounter;
        public float speedModifier = 1f;
        
        [ReadOnly] public int frameCounter;
        [ReadOnly] public bool initialized;
    }
}
