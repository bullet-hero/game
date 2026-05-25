using BH.Core.Models.Values.Effects;
using BH.SDK.Models.Objects;

namespace BH.Core.Models.Instances
{
    public struct EffectInstance
    {
        public EffectCoreState Core;
        public EffectForcesState Forces;
        public EffectShapeState Shape;
        public EffectAngleState Angle;
        public EffectScaleState Scale;
        public EffectColorState Color;
        
        public EffectInstance(EffectObject effectObject, int framerate)
        {
            Core = new EffectCoreState(effectObject.Core, framerate);
            Forces = new EffectForcesState(effectObject.Forces);
            Shape = new EffectShapeState(effectObject.EffectShape);
            Angle = new EffectAngleState(effectObject.EffectAngle);
            Scale = new EffectScaleState(effectObject.EffectScale);
            Color = new EffectColorState(effectObject.EffectColor);
        }
    }
}