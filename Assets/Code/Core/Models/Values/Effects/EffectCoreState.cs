using System.Runtime.InteropServices;
using BH.Shared.Utils;
using BHSDK.Models.Effects;

namespace Core.Models.Values.Effects
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct EffectCoreState
    {
        // size = 64 bytes, elements size = 63 bytes, padding = 1 bytes
        public const int ByteSize = 64;
        
        public Vector2State LifetimeBounds; // 24 bytes
        public int TextureResourceId; // 4 bytes
        public uint ParticleCount; // 4 bytes
        public Vector2State ParticlePivot; // 24 bytes
        public float StopLocalTime; // 4 bytes
        public bool ParticleCollider; // 1 byte
        public bool HasStopLocalTime; // 1 byte
        public bool Loop; // 1 byte
        
        public EffectCoreState(EffectObjectCore value, int framerate)
        {
            Loop = value.Loop;
            ParticleCount = value.ParticleCount;
            LifetimeBounds = new Vector2State(value.LifetimeBounds);
            ParticleCollider = value.ParticleCollider;
            HasStopLocalTime = value.HasStopLocalFrame;
            StopLocalTime = FrameUtils.ToTime(value.StopLocalFrame, framerate);
            ParticlePivot = new Vector2State(value.ParticlePivot);
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // ParticleTextureIndex = value.TextureResourceId >= 0 ? value.TextureResourceId
                // : settings.TexturePresets.Count - value.TextureResourceId - 1;
            TextureResourceId = value.TextureResourceId;
        }
    }
}