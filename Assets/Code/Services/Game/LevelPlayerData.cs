using System;
using NaughtyAttributes;

namespace BH.Services.Game
{
    [Serializable]
    public class LevelPlayerData
    {
        public bool play = true;
        public float timeCounter;
        public float speedModifier = 1f;
        [ReadOnly] public int frameCounter;
        [ReadOnly] public bool initialized;
    }
}