using System;
using BH.Core.Services.Registries;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Utils;
using LightSide;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectCoreState
    {
        [FormerlySerializedAs("LifetimeBounds")]
        public Vector2State lifetimeBounds;
        [FormerlySerializedAs("ParticlePivot")]
        public AlignmentState particlePivot;
        [FormerlySerializedAs("TextureResourceUV")]
        public float4 textureResourceUV;
        
        // NonSerialized is the accurate label rather than a suppression: a ShapeId is a Guid, and
        // Unity cannot serialize one without SerializableGuid, a managed class that has no business
        // in a struct jobs read. A preset stores it beside this state instead
        // (EffectDataPresetScriptable.ParticleShapeId, applied in EffectInstancesGroup.AddState),
        // the same arrangement the curves already use.

        /// <summary> Geometry each particle draws with. Null means the quad - see
        /// EffectObjectCore.ParticleShapeId. </summary>
        [NonSerialized] public ShapeId particleShapeId;

        [FormerlySerializedAs("TextureResourceId")]
        public TextureResourceId textureResourceId;
        [FormerlySerializedAs("ParticleCount")]
        public uint particleCount;
        
        [FormerlySerializedAs("Loop")]
        public bool loop;
        [FormerlySerializedAs("IsLocal")]
        public bool isLocal;
        [FormerlySerializedAs("Render")]
        public bool render;

        public static EffectCoreState Default = new()
        {
            lifetimeBounds = new Vector2State(new float2(
                EffectRules.Core.LifetimeBounds_X_Default,
                EffectRules.Core.LifetimeBounds_Y_Default)),
            textureResourceId = EffectRules.Core.TextureResourceId_Default,
            particleShapeId = EffectRules.Core.ParticleShapeId_Default,
            textureResourceUV = new float4(
                EffectRules.Core.TextureResourceUV_X_Default,
                EffectRules.Core.TextureResourceUV_Y_Default,
                EffectRules.Core.TextureResourceUV_Z_Default,
                EffectRules.Core.TextureResourceUV_W_Default),
            particleCount = EffectRules.Core.ParticleCount_Default,
            particlePivot = new AlignmentState(new float2(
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
            particlePivot = new AlignmentState(value.ParticlePivot);
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // shapeIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // ParticleTextureIndex = value.textureResourceId >= 0 ? value.textureResourceId
                // : settings.TexturePresets.Count - value.textureResourceId - 1;
            textureResourceId = value.TextureResourceId;
            // An effect pointing at a texture that failed to load keeps its id and falls back to the
            // full cell - the particle simply draws untextured, same as the object path does.
            registry.TryGetTextureUV(textureResourceId, out var uv);
            textureResourceUV = uv;

            // No lookup companion here, unlike the texture above: a shape resolves to a Mesh, which
            // is an engine object, so it stays in ShapeMeshRegistry and only the id travels.
            particleShapeId = value.ParticleShapeId;
        }
    }
}