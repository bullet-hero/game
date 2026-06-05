using System;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectState
    {
        public EffectConfigState config;
        public EffectCoreState core;
        public EffectForcesState forces;
        public EffectShapeState shape;
        public EffectAngleState angle;
        public EffectScaleState scale;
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