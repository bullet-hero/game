using BHSDK.Models.Objects;
using Core.Models.Interfaces;
using Core.Models.Values;

namespace Core.Models.Objects
{
    public struct EffectInstance : IInstanceState
    {
        public EffectInstanceCoreState Core;
        public EffectInstanceForcesState Forces;
        public EffectShapeState Shape;
        public EffectShapeAngleState Angle;
        public EffectShapeScaleState Scale;
        public EffectShapeColorState Color;
        
        public EffectInstance(EffectObject effectObject, LevelStateSettings settings)
        {
            Core = new EffectInstanceCoreState(effectObject.Core, settings);
            Forces = new EffectInstanceForcesState(effectObject.Forces);
            Shape = new EffectShapeState(effectObject.EffectShape);
            Angle = new EffectShapeAngleState(effectObject.EffectAngle);
            Scale = new EffectShapeScaleState(effectObject.EffectScale);
            Color = new EffectShapeColorState(effectObject.EffectColor);
        }
    }
}