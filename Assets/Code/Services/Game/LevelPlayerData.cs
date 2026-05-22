using System;
using BH.Player.Models;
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

        public void Apply(LevelPlayerInfo playerInfo)
        {
            speedModifier = playerInfo.Speed;
        }
        public void Restart()
        {
            timeCounter = 0f;
            Resume();
        }

        public void Resume()
        {
            play = true;
        }
        public void Pause()
        {
            play = false;
        }
    }
}