using System.Runtime.InteropServices;
using BHSDK.Models.Effects;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct EffectInstanceCoreState
    {
        // size = 64 bytes, elements size = 63 bytes, padding = 1 bytes
        public const int ByteSize = 64;
        
        public Vector2State LifetimeBounds; // 24 bytes
        public int ParticleTextureIndex; // 4 bytes
        public uint ParticleCount; // 4 bytes
        public Vector2State ParticlePivot; // 24 bytes
        public float StopTime; // 4 bytes
        public bool ParticleCollider; // 1 byte
        public bool HasStopTime; // 1 byte
        public bool Loop; // 1 byte
        
        public EffectInstanceCoreState(EffectObjectCore value, LevelStateSettings settings)
        {
            Loop = value.Loop;
            ParticleCount = value.ParticleCount;
            LifetimeBounds = new Vector2State(value.LifetimeBounds);
            ParticleCollider = value.ParticleCollider;
            HasStopTime = value.HasStopTime;
            StopTime = value.StopTime;
            ParticlePivot = new Vector2State(value.ParticlePivot);
            
            // textureId => (game-defined) -3, -2, -1, 0 | 1, 2, 3 (user-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId
            ParticleTextureIndex = value.ParticleTextureId >= 0 ? value.ParticleTextureId : settings.TexturePresets.Count - value.ParticleTextureId;
        }
    }
}