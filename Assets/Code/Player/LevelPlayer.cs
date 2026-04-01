using System;
using BH.Shared.Utils;
using Core.Models;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        private readonly LevelInstance _level;
        
        public LevelPlayer(LevelInstance level)
        {
            _level = level;
        }
        public void Dispose()
        {
            // TODO release managed resources here
        }

        public void Simulate(float time)
        {
            var frame = FrameUtils.ToFrame(time, 60); // TODO settings import
            
            // What need to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}