using System;
using BH.Player.Controllers;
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
        
        public NativeList<int> TextureIndex2MaterialId;
        
        public LevelPlayerData(LevelPlayerSettings settings, int seed)
        {
            Noise = new FastNoise(seed);
            
            TextureIndex2MaterialId = new NativeList<int>(settings.TexturePresets.Count, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextureIndex2MaterialId.Dispose();
        }
        
        public void BuildTextures(BatchMaterialRegistry batchMaterialRegistry, LevelPlayerSettings settings)
        {
            TextureIndex2MaterialId.Clear();
            foreach (var texturePreset in settings.TexturePresets)
            {
                var batchMaterialID = batchMaterialRegistry.Register(texturePreset);
                TextureIndex2MaterialId.Add((int)batchMaterialID.value);
            }
        }
    }
}