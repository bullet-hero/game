using System;
using BH.Core.Services;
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

        // The curves and the gradient themselves live in EffectCurveRegistry, not here - a managed
        // AnimationCurve cannot sit in a struct a job reads, and the 128-byte unmanaged mirrors that
        // used to stand in for them capped a curve at 4 keys. What stays behind is their content
        // hash, and it is not bookkeeping: EffectInstancesGroup versions a state by hashing these
        // very bytes, so without it an edit of a curve would move no version, and GamePlayer's
        // EffectsProvider would go on playing the old one until the object left and re-entered the
        // frame. Write it through EffectCurveRegistry.GetContentHash and nothing else, or the two
        // stop agreeing about what "the same content" means.

        /// <summary> Content hash of this effect's curves/gradient, which live in
        /// EffectCurveRegistry - see the note above. </summary>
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
            curvesHash = EffectCurveRegistry.GetContentHash(effectData);
        }
    }
}