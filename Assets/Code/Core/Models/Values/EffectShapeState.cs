using System;
using BHSDK.Models.Effects;
using BHSDK.Models.Enum.Effects;
using BHSDK.Models.Interfaces.Effects;

namespace Core.Models.Values
{
    public struct EffectShapeState
    {
        public EffectShapeSpreadState Spread;
        public FloatState Float1;
        public FloatState Float2;
        public FloatState Float3;
        public FloatState Float4;
        public Vector2State Point1;
        public Vector2State Point2;
        public EffectShapeType Type;
        
        public EffectShapeState(IEffectShape value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case EffectShapeType.Point:
                    // var pointValue = (EffectShapePoint)value;
                    Spread = EffectShapeSpreadState.Invalid;
                    Float1 = FloatState.Default;
                    Float2 = FloatState.Default;
                    Float3 = FloatState.Default;
                    Float4 = FloatState.Default;
                    Point1 = Vector2State.Default;
                    Point2 = Vector2State.Default;
                    break;
                case EffectShapeType.Circle:
                    var circleValue = (EffectShapeCircle)value;
                    Spread = new EffectShapeSpreadState(circleValue.Spread);
                    Float1 = new FloatState(circleValue.Radius);
                    Float2 = new FloatState(circleValue.Thickness);
                    Float3 = new FloatState(circleValue.Arc);
                    Float4 = FloatState.Default;
                    Point1 = Vector2State.Default;
                    Point2 = Vector2State.Default;
                    break;
                case EffectShapeType.Rectangle:
                    // var rectangleValue = (EffectShapeRectangle)value;
                    Spread = EffectShapeSpreadState.Invalid;
                    Float1 = FloatState.Default;
                    Float2 = FloatState.Default;
                    Float3 = FloatState.Default;
                    Float4 = FloatState.Default;
                    Point1 = Vector2State.Default;
                    Point2 = Vector2State.Default;
                    break;
                case EffectShapeType.Line:
                    var lineValue = (EffectShapeLine)value;
                    Spread = new EffectShapeSpreadState(lineValue.Spread);
                    Float1 = FloatState.Default;
                    Float2 = FloatState.Default;
                    Float3 = FloatState.Default;
                    Float4 = FloatState.Default;
                    Point1 = new Vector2State(lineValue.Start);
                    Point2 = new Vector2State(lineValue.End);
                    break;
                case EffectShapeType.Cone:
                    var coneValue = (EffectShapeCone)value;
                    Spread = new EffectShapeSpreadState(coneValue.Spread);
                    Float1 = new FloatState(coneValue.TopRadius);
                    Float2 = new FloatState(coneValue.BaseRadius);
                    Float3 = new FloatState(coneValue.Arc);
                    Float4 = new FloatState(coneValue.Height);
                    Point1 = Vector2State.Default;
                    Point2 = Vector2State.Default;
                    break;
                case EffectShapeType.Torus:
                    var torusValue = (EffectShapeTorus)value;
                    Spread = new EffectShapeSpreadState(torusValue.Spread);
                    Float1 = new FloatState(torusValue.RadiusMinor);
                    Float2 = new FloatState(torusValue.RadiusMajor);
                    Float3 = new FloatState(torusValue.Arc);
                    Float4 = FloatState.Default;
                    Point1 = Vector2State.Default;
                    Point2 = Vector2State.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}