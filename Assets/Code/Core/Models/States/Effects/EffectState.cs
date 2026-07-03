using System;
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

        public static readonly EffectState Default = new()
        {
            config = EffectConfigState.Default,
            core = EffectCoreState.Default,
            forces = EffectForcesState.Default,
            shape = EffectShapeState.Default,
            angle = EffectAngleState.Default,
            scale = EffectScaleState.Default,
            color = EffectColorState.Default,
        };
    }
}