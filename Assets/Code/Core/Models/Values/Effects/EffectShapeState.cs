using System;
using BHSDK.Models.Effects;
using BHSDK.Models.Enum.Effects;
using BHSDK.Models.Interfaces.Effects;

namespace Core.Models.Values.Effects
{
    public struct EffectShapeState
    {
        public EffectShapeSpreadState Spread;
        public FloatState Value1;
        public FloatState Value2;
        public FloatState Arc;
        public FloatState Height;
        public Vector2State LineStart;
        public Vector2State LineEnd;
        public EffectShapeType Type;

        public EffectShapeState(IEffectShape value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case EffectShapeType.Point:
                    // var pointValue = (EffectShapePoint)value;
                    Spread = EffectShapeSpreadState.Invalid;
                    Value1 = FloatState.Default;
                    Value2 = FloatState.Default;
                    Arc = FloatState.Default;
                    Height = FloatState.Default;
                    LineStart = Vector2State.Default;
                    LineEnd = Vector2State.Default;
                    break;
                case EffectShapeType.Circle:
                    var circleValue = (EffectShapeCircle)value;
                    Spread = new EffectShapeSpreadState(circleValue.Spread);
                    Value1 = new FloatState(circleValue.Radius);
                    Value2 = new FloatState(circleValue.Thickness);
                    Arc = new FloatState(circleValue.Arc);
                    Height = FloatState.Default;
                    LineStart = Vector2State.Default;
                    LineEnd = Vector2State.Default;
                    break;
                case EffectShapeType.Rectangle:
                    // var rectangleValue = (EffectShapeRectangle)value;
                    Spread = EffectShapeSpreadState.Invalid;
                    Value1 = FloatState.Default;
                    Value2 = FloatState.Default;
                    Arc = FloatState.Default;
                    Height = FloatState.Default;
                    LineStart = Vector2State.Default;
                    LineEnd = Vector2State.Default;
                    break;
                case EffectShapeType.Line:
                    var lineValue = (EffectShapeLine)value;
                    Spread = new EffectShapeSpreadState(lineValue.Spread);
                    Value1 = FloatState.Default;
                    Value2 = FloatState.Default;
                    Arc = FloatState.Default;
                    Height = FloatState.Default;
                    LineStart = new Vector2State(lineValue.Start);
                    LineEnd = new Vector2State(lineValue.End);
                    break;
                case EffectShapeType.Cone:
                    var coneValue = (EffectShapeCone)value;
                    Spread = new EffectShapeSpreadState(coneValue.Spread);
                    Value1 = new FloatState(coneValue.TopRadius);
                    Value2 = new FloatState(coneValue.BaseRadius);
                    Arc = new FloatState(coneValue.Arc);
                    Height = new FloatState(coneValue.Height);
                    LineStart = Vector2State.Default;
                    LineEnd = Vector2State.Default;
                    break;
                case EffectShapeType.Torus:
                    var torusValue = (EffectShapeTorus)value;
                    Spread = new EffectShapeSpreadState(torusValue.Spread);
                    Value1 = new FloatState(torusValue.RadiusMinor);
                    Value2 = new FloatState(torusValue.RadiusMajor);
                    Arc = new FloatState(torusValue.Arc);
                    Height = FloatState.Default;
                    LineStart = Vector2State.Default;
                    LineEnd = Vector2State.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}