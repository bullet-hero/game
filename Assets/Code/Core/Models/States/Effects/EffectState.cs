using System;
using BH.Core.Models.Groups;
using BH.Core.Services.Registries;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectState
    {
        [FormerlySerializedAs("Config")]
        public EffectConfigState config;
        [FormerlySerializedAs("Core")]
        public EffectCoreState core;
        [FormerlySerializedAs("Forces")]
        public EffectForcesState forces;
        [FormerlySerializedAs("Shape")]
        public EffectShapeState shape;
        [FormerlySerializedAs("Angle")]
        public EffectAngleState angle;
        [FormerlySerializedAs("Scale")]
        public EffectScaleState scale;
        [FormerlySerializedAs("Color")]
        public EffectColorState color;

        // Curves and gradient live in LevelState's CurvesGroup; what stays is their content hash, and it is
        // load-bearing: EffectInstancesGroup versions a state by hashing these bytes. Write it through
        // CurvesGroup.GetContentHash only.

        /// <summary> Content hash of this effect's curves/gradient, which live in LevelState's
        /// CurvesGroup - see the note above. </summary>
        public uint curvesHash;

        public static readonly EffectState Default = new()
        {
            config = EffectConfigState.Default,
            core = EffectCoreState.Default,
            forces = EffectForcesState.Default,
            shape = EffectShapeState.Default,
            angle = EffectAngleState.Default,
            scale = EffectScaleState.Default,
            color = EffectColorState.Default,
            curvesHash = 0u,
        };

        public EffectState(EffectData effectData, TextureRegistry textureRegistry, int framerate)
        {
            config = new EffectConfigState(effectData, framerate);
            core = new EffectCoreState(effectData.Core, textureRegistry, framerate);
            forces = new EffectForcesState(effectData.Forces);
            shape = new EffectShapeState(effectData.Shape);
            angle = new EffectAngleState(effectData.Angle);
            scale = new EffectScaleState(effectData.Scale);
            color = new EffectColorState(effectData.Color);
            curvesHash = CurvesGroup.GetContentHash(effectData);
        }
    }
}