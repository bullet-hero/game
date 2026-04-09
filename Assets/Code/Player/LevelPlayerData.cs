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
        public FastNoise Noise;
        
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        public NativeList<int> TextureIndex2MaterialId;
        
        public LevelPlayerData(LevelPlayerSettings settings, int seed)
        {
            Noise = new FastNoise(seed);
            
            CameraContext = CameraContext.Default;
            ThemeMatrix = ThemeMatrix.Default;
            TextureIndex2MaterialId = new NativeList<int>(settings.TexturePresets.Count, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextureIndex2MaterialId.Dispose();
        }
    }
}