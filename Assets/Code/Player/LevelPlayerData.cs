using System;
using BH.Shared;
using Core.Models;
using Unity.Collections;

namespace BH.Player
{
    /// <summary>
    /// Storage for player non-instance data
    /// </summary>
    public class LevelPlayerData : IDisposable
    {
        public readonly FastNoise Noise;
        
        public ThemeMatrix ThemeMatrix;
        public NativeList<int> TextureIndex2MaterialId;
        
        public LevelPlayerData(LevelPlayerSettings settings, int seed)
        {
            Noise = new FastNoise(seed);
            
            ThemeMatrix = ThemeMatrix.Default;
            TextureIndex2MaterialId = new NativeList<int>(settings.TexturePresets.Count, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextureIndex2MaterialId.Dispose();
        }
    }
}