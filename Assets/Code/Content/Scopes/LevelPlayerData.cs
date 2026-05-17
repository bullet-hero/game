using System;
using NaughtyAttributes;

namespace Content.Scopes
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