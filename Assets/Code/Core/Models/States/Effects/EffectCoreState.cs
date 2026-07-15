using System;
using System.Runtime.InteropServices;
using BH.Core.Services.Registries;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Utils;
using LightSide;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct EffectCoreState
    {
        // size = 80 bytes, elements size = 75 bytes, padding = 5 bytes
        public const int ByteSize = 80;
        
        [FormerlySerializedAs("LifetimeBounds")]
        public Vector2State lifetimeBounds; // 24 bytes
        [FormerlySerializedAs("ParticlePivot")]
        public Vector2State particlePivot; // 24 bytes
        [FormerlySerializedAs("TextureResourceUV")]
        public float4 textureResourceUV; // 16 bytes
        
        [FormerlySerializedAs("TextureResourceId")]
        public TextureResourceId textureResourceId; // 4 bytes
        [FormerlySerializedAs("ParticleCount")]
        public uint particleCount; // 4 bytes
        
        [FormerlySerializedAs("Loop")]
        public bool loop; // 1 byte
        [FormerlySerializedAs("IsLocal")]
        public bool isLocal; // 1 byte
        [FormerlySerializedAs("Render")]
        public bool render; // 1 byte

        public static EffectCoreState Default = new()
        {
            lifetimeBounds = new Vector2State(new float2(
                EffectRules.Core.LifetimeBounds_X_Default,
                EffectRules.Core.LifetimeBounds_Y_Default)),
            textureResourceId = new TextureResourceId(EffectRules.Core.TextureResourceId_Default),
            textureResourceUV = new float4(
                EffectRules.Core.TextureResourceUV_X_Default,
                EffectRules.Core.TextureResourceUV_Y_Default,
                EffectRules.Core.TextureResourceUV_Z_Default,
                EffectRules.Core.TextureResourceUV_W_Default),
            particleCount = EffectRules.Core.ParticleCount_Default,
            particlePivot = new Vector2State(new float2(
                EffectRules.Core.Pivot_X_Default,
                EffectRules.Core.Pivot_Y_Default)),
            loop = EffectRules.Core.Loop_Default,
            isLocal = EffectRules.Core.IsLocal_Default,
            render = EffectRules.Core.Render_Default,
        };
        
        public EffectCoreState(EffectObjectCore value, TextureRegistry registry, int framerate)
        {
            render = value.Render;
            loop = value.Loop;
            isLocal = EffectRules.Core.IsLocal_Default;
            particleCount = value.ParticleCount;
            lifetimeBounds = new Vector2State(value.LifetimeBounds);
            particlePivot = new Vector2State(value.ParticlePivot.Value);
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // ParticleTextureIndex = value.textureResourceId >= 0 ? value.textureResourceId
                // : settings.TexturePresets.Count - value.textureResourceId - 1;
            textureResourceId = new TextureResourceId(value.TextureResourceId);
            textureResourceUV = registry.GetTextureUV(textureResourceId);
        }
    }
}