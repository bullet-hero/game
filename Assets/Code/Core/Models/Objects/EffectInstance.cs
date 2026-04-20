using BHSDK.Models.Objects;
using Core.Models.Interfaces;
using Core.Models.Values;
using Core.Models.Values.Effects;

namespace Core.Models.Objects
{
    public struct EffectInstance : IInstanceState
    {
        public EffectCoreState Core;
        public EffectForcesState Forces;
        public EffectShapeState Shape;
        public EffectAngleState Angle;
        public EffectScaleState Scale;
        public EffectColorState Color;
        
        public EffectInstance(EffectObject effectObject, LevelStateSettings settings, int framerate)
        {
            Core = new EffectCoreState(effectObject.Core, settings, framerate);
            Forces = new EffectForcesState(effectObject.Forces);
            Shape = new EffectShapeState(effectObject.EffectShape);
            Angle = new EffectAngleState(effectObject.EffectAngle);
            Scale = new EffectScaleState(effectObject.EffectScale);
            Color = new EffectColorState(effectObject.EffectColor);
        }
    }
}