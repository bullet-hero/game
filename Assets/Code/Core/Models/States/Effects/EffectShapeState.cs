using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enums.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Rules;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectShapeState
    {
        [AllowNesting, EnableIf(nameof(ShowSpread))]
        [FormerlySerializedAs("Spread")]
        public EffectShapeSpreadState spread;
        
        [AllowNesting, EnableIf(nameof(ShowValue1))]
        [FormerlySerializedAs("Value1")]
        public FloatState value1;
        
        [AllowNesting, EnableIf(nameof(ShowValue2))]
        [FormerlySerializedAs("Value2")]
        public FloatState value2;
        
        [AllowNesting, EnableIf(nameof(ShowArc))]
        [FormerlySerializedAs("Arc")]
        public FloatState arc;
        
        // SHARED BY TWO SHAPES, exactly as value1/value2 are: a Cone's Height and a Circle's Aspect
        // land in the same slot and push the same VFX property (EffectGameStatic.Index_ShapeHeight).
        // That is why both SDK defaults must agree - the override mask compares this one float
        // against a single default, and a shape that leaves it alone has to read as untouched.

        [AllowNesting, EnableIf(nameof(ShowHeight))]
        [FormerlySerializedAs("Height")]
        public FloatState height;
        
        [AllowNesting, EnableIf(nameof(ShowVector1))]
        [FormerlySerializedAs("Vector1")]
        public Vector2State vector1;
        
        [AllowNesting, EnableIf(nameof(ShowVector2))]
        [FormerlySerializedAs("Vector2")]
        public Vector2State vector2;
        
        [FormerlySerializedAs("Type")]
        public EffectShapeType type;

        private bool IsPoint => type == EffectShapeType.Point;
        private bool IsCircle => type == EffectShapeType.Circle;
        private bool IsRectangle => type == EffectShapeType.Rectangle;
        private bool IsLine => type == EffectShapeType.Line;
        private bool IsCone => type == EffectShapeType.Cone;
        private bool IsTorus => type == EffectShapeType.Torus;
        
        private bool ShowSpread => IsCircle || IsLine || IsCone || IsTorus;
        private bool ShowValue1 => IsCircle || IsCone || IsTorus;
        private bool ShowValue2 => IsCircle || IsCone || IsTorus;
        private bool ShowArc => IsCircle || IsCone || IsTorus;
        private bool ShowHeight => IsCone || IsCircle;
        private bool ShowVector1 => IsRectangle || IsLine;
        private bool ShowVector2 => IsLine;

        public static readonly EffectShapeState Default = new()
        {
            spread = EffectShapeSpreadState.Default,
            value1 = new FloatState(EffectRules.Shape.CircleRadius_Default),
            value2 = new FloatState(EffectRules.Shape.CircleThickness_Default),
            arc = new FloatState(EffectRules.Shape.Arc_Default),
            height = new FloatState(EffectRules.Shape.ConeHeight_Default),
            vector1 = new Vector2State(new float2(
                EffectRules.Shape.LineStart_X_Default,
                EffectRules.Shape.LineStart_Y_Default)),
            vector2 = new Vector2State(new float2(
                EffectRules.Shape.LineEnd_X_Default,
                EffectRules.Shape.LineEnd_Y_Default)),
            type = EffectRules.Shape.Type_Default,
        };

        public EffectShapeState(IEffectShape value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case EffectShapeType.Point:
                    // var pointValue = (EffectShapePoint)value;
                    spread = EffectShapeSpreadState.Invalid;
                    value1 = FloatState.Default;
                    value2 = FloatState.Default;
                    arc = FloatState.Default;
                    height = FloatState.Default;
                    vector1 = Vector2State.Default;
                    vector2 = Vector2State.Default;
                    break;
                case EffectShapeType.Circle:
                    var circleValue = (EffectShapeCircle)value;
                    spread = new EffectShapeSpreadState(circleValue.Spread);
                    value1 = new FloatState(circleValue.Radius);
                    value2 = new FloatState(circleValue.Thickness);
                    arc = new FloatState(circleValue.Arc);
                    height = new FloatState(circleValue.Aspect);
                    vector1 = Vector2State.Default;
                    vector2 = Vector2State.Default;
                    break;
                case EffectShapeType.Rectangle:
                    var rectangleValue = (EffectShapeRectangle)value;
                    spread = EffectShapeSpreadState.Invalid;
                    value1 = FloatState.Default;
                    value2 = FloatState.Default;
                    arc = FloatState.Default;
                    height = FloatState.Default;
                    vector1 = new Vector2State(rectangleValue.Size);
                    vector2 = Vector2State.Default;
                    break;
                case EffectShapeType.Line:
                    var lineValue = (EffectShapeLine)value;
                    spread = new EffectShapeSpreadState(lineValue.Spread);
                    value1 = FloatState.Default;
                    value2 = FloatState.Default;
                    arc = FloatState.Default;
                    height = FloatState.Default;
                    vector1 = new Vector2State(lineValue.Start);
                    vector2 = new Vector2State(lineValue.End);
                    break;
                case EffectShapeType.Cone:
                    var coneValue = (EffectShapeCone)value;
                    spread = new EffectShapeSpreadState(coneValue.Spread);
                    value1 = new FloatState(coneValue.TopRadius);
                    value2 = new FloatState(coneValue.BaseRadius);
                    arc = new FloatState(coneValue.Arc);
                    height = new FloatState(coneValue.Height);
                    vector1 = Vector2State.Default;
                    vector2 = Vector2State.Default;
                    break;
                case EffectShapeType.Torus:
                    var torusValue = (EffectShapeTorus)value;
                    spread = new EffectShapeSpreadState(torusValue.Spread);
                    value1 = new FloatState(torusValue.MinorRadius);
                    value2 = new FloatState(torusValue.MajorRadius);
                    arc = new FloatState(torusValue.Arc);
                    height = FloatState.Default;
                    vector1 = Vector2State.Default;
                    vector2 = Vector2State.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}