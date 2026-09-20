using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.GameEditor.Composites.Values
{
    /// <summary> IValueView&lt;IVector2&gt; - Value (X/Y) / RandomRect (Min/Max) / RandomRectStep (+Step) / RandomCircle (Center/Radius). </summary>
    public class Vector2ValueView : VisualElement, IValueView<IVector2>, IMixedAware
    {
        // The variants this field OFFERS, in the order the dropdown lists them - the
        // wrapper indexes this array, so it is what the value is read back out of.
        private static readonly VectorType[] TypeValues =
        {
            VectorType.Value, VectorType.RandomRect, VectorType.RandomLerp,
            VectorType.RandomRectStep, VectorType.RandomLerpStep, VectorType.RandomCircle,
        };

        private readonly DropdownField _type;
        private readonly LocalizedEnumDropdown<VectorType> _typeChoices;
        private readonly VisualElement _panelValue;
        private readonly VisualElement _panelRect;
        private readonly VisualElement _panelRectStep;
        private readonly VisualElement _panelLerp;
        private readonly VisualElement _panelLerpStep;
        private readonly VisualElement _panelCircle;

        private readonly FloatField _valueX, _valueY;
        private readonly FloatField _rectMinX, _rectMinY, _rectMaxX, _rectMaxY;
        private readonly FloatField _rectStepMinX, _rectStepMinY, _rectStepMaxX, _rectStepMaxY, _rectStepStep;
        private readonly FloatField _lerpFromX, _lerpFromY, _lerpToX, _lerpToY;
        private readonly FloatField _lerpStepFromX, _lerpStepFromY, _lerpStepToX, _lerpStepToY, _lerpStepStep;
        private readonly FloatField _circleX, _circleY, _circleRadius;

        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(16);
        private readonly Subject<IVector2> _valueChanged = new();
        public IObservable<IVector2> ValueChanged => _valueChanged;

        private VectorType _currentType;

        // The bound belongs to the TRACK, not to this view: the same Vector2ValueView edits a
        // PosKey (+-10000) and a ScaKey (+-100), and the rule sits on the keyframe wrapper rather
        // than on the Vector2Value underneath. So the owning track view hands it over.
        private readonly ValueRange _range;
        private readonly ValueRange _magnitude;
        private readonly string _fieldPath;

        public bool IsBind { get; private set; }

        public Vector2ValueView(VisualTreeAsset template, float dirtyFieldDelay, ILocalizedText text,
            ValueRange range, string fieldPath = null)
        {
            if (template != null) template.CloneTree(this);

            _range = range;
            _magnitude = ValueFieldClamp.MagnitudeOf(range);
            _fieldPath = string.IsNullOrEmpty(fieldPath) ? nameof(Vector2ValueView) : fieldPath;

            _type = this.Q<DropdownField>("value-type");
            _panelValue = this.Q<VisualElement>("panel-value");
            _panelRect = this.Q<VisualElement>("panel-randomrect");
            _panelRectStep = this.Q<VisualElement>("panel-randomrectstep");
            _panelCircle = this.Q<VisualElement>("panel-randomcircle");
            _panelLerp = this.Q<VisualElement>("panel-randomlerp");
            _panelLerpStep = this.Q<VisualElement>("panel-randomlerpstep");

            _valueX = this.Q<FloatField>("value-x");
            _valueY = this.Q<FloatField>("value-y");
            _rectMinX = this.Q<FloatField>("rect-minx");
            _rectMinY = this.Q<FloatField>("rect-miny");
            _rectMaxX = this.Q<FloatField>("rect-maxx");
            _rectMaxY = this.Q<FloatField>("rect-maxy");
            _rectStepMinX = this.Q<FloatField>("rectstep-minx");
            _rectStepMinY = this.Q<FloatField>("rectstep-miny");
            _rectStepMaxX = this.Q<FloatField>("rectstep-maxx");
            _rectStepMaxY = this.Q<FloatField>("rectstep-maxy");
            _rectStepStep = this.Q<FloatField>("rectstep-step");
            _lerpFromX = this.Q<FloatField>("lerp-fromx");
            _lerpFromY = this.Q<FloatField>("lerp-fromy");
            _lerpToX = this.Q<FloatField>("lerp-tox");
            _lerpToY = this.Q<FloatField>("lerp-toy");
            _lerpStepFromX = this.Q<FloatField>("lerpstep-fromx");
            _lerpStepFromY = this.Q<FloatField>("lerpstep-fromy");
            _lerpStepToX = this.Q<FloatField>("lerpstep-tox");
            _lerpStepToY = this.Q<FloatField>("lerpstep-toy");
            _lerpStepStep = this.Q<FloatField>("lerpstep-step");
            _circleX = this.Q<FloatField>("circle-x");
            _circleY = this.Q<FloatField>("circle-y");
            _circleRadius = this.Q<FloatField>("circle-radius");

            _typeChoices = new LocalizedEnumDropdown<VectorType>(_type, text, TypeValues);

            _fieldRunner = new AsyncRunner<ChangeEvent<float>>(OnFieldChanged, dirtyFieldDelay);
            foreach (var field in AllFields())
            {
                field.isDelayed = true;
                ValueFieldClamp.SetRangeTooltip(field, _range);
                field.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
            }
            ValueFieldClamp.SetRangeTooltip(_rectStepStep, _magnitude);
            ValueFieldClamp.SetRangeTooltip(_lerpStepStep, _magnitude);
            ValueFieldClamp.SetRangeTooltip(_circleRadius, _magnitude);
            _typeChoices.Register().AddTo(_disposables);
            _type.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
        }

        private IEnumerable<FloatField> AllFields()
        {
            yield return _valueX; yield return _valueY;
            yield return _rectMinX; yield return _rectMinY; yield return _rectMaxX; yield return _rectMaxY;
            yield return _rectStepMinX; yield return _rectStepMinY; yield return _rectStepMaxX; yield return _rectStepMaxY; yield return _rectStepStep;
            yield return _lerpFromX; yield return _lerpFromY; yield return _lerpToX; yield return _lerpToY;
            yield return _lerpStepFromX; yield return _lerpStepFromY; yield return _lerpStepToX; yield return _lerpStepToY; yield return _lerpStepStep;
            yield return _circleX; yield return _circleY; yield return _circleRadius;
        }

        public void Bind(IVector2 value)
        {
            IsBind = true;
            Refresh(value);
        }
        // Per-component, because Bind() still supplies the baseline for whatever the targets DO
        // agree on - three positions sharing X and differing in Y have to read as the number beside
        // a dash, not as two dashes. The variant dropdown mixes independently of the numbers under
        // it: the targets can all be a plain Value and differ only numerically, or agree on every
        // number while one of them is a Random variant.
        public void SetMixed(ValueMixedMask mask)
        {
            MixedValueUI.Set(_type, mask.HasFlag(ValueMixedMask.Type));

            var mixedX = mask.HasFlag(ValueMixedMask.X);
            MixedValueUI.Set(_valueX, mixedX);
            MixedValueUI.Set(_rectMinX, mixedX);
            MixedValueUI.Set(_rectMaxX, mixedX);
            MixedValueUI.Set(_rectStepMinX, mixedX);
            MixedValueUI.Set(_rectStepMaxX, mixedX);
            MixedValueUI.Set(_lerpFromX, mixedX);
            MixedValueUI.Set(_lerpToX, mixedX);
            MixedValueUI.Set(_lerpStepFromX, mixedX);
            MixedValueUI.Set(_lerpStepToX, mixedX);
            MixedValueUI.Set(_circleX, mixedX);
            MixedValueUI.Set(_circleRadius, mixedX);
            MixedValueUI.Set(_rectStepStep, mixedX);
            MixedValueUI.Set(_lerpStepStep, mixedX);

            var mixedY = mask.HasFlag(ValueMixedMask.Y);
            MixedValueUI.Set(_valueY, mixedY);
            MixedValueUI.Set(_rectMinY, mixedY);
            MixedValueUI.Set(_rectMaxY, mixedY);
            MixedValueUI.Set(_rectStepMinY, mixedY);
            MixedValueUI.Set(_rectStepMaxY, mixedY);
            MixedValueUI.Set(_lerpFromY, mixedY);
            MixedValueUI.Set(_lerpToY, mixedY);
            MixedValueUI.Set(_lerpStepFromY, mixedY);
            MixedValueUI.Set(_lerpStepToY, mixedY);
            MixedValueUI.Set(_circleY, mixedY);
        }

        public void Unbind()
        {
            IsBind = false;
        }

        private void Refresh(IVector2 value)
        {
            _currentType = value.GetModelType();
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (_currentType)
            {
                case VectorType.Value:
                    var v = (Vector2Value)value;
                    _valueX.SetValueWithoutNotify(v.X);
                    _valueY.SetValueWithoutNotify(v.Y);
                    break;
                // A segment has its OWN panel rather than borrowing the rect's: the two ends are
                // "from" and "to", not "min" and "max", and nothing orders them, so a descending
                // segment would read as an error under the rect's labels.
                case VectorType.RandomRect:
                    var rect = (Vector2Rect)value;
                    _rectMinX.SetValueWithoutNotify(rect.MinX);
                    _rectMinY.SetValueWithoutNotify(rect.MinY);
                    _rectMaxX.SetValueWithoutNotify(rect.MaxX);
                    _rectMaxY.SetValueWithoutNotify(rect.MaxY);
                    break;
                case VectorType.RandomLerp:
                    var lerp = (Vector2Lerp)value;
                    _lerpFromX.SetValueWithoutNotify(lerp.FromX);
                    _lerpFromY.SetValueWithoutNotify(lerp.FromY);
                    _lerpToX.SetValueWithoutNotify(lerp.ToX);
                    _lerpToY.SetValueWithoutNotify(lerp.ToY);
                    break;
                case VectorType.RandomRectStep:
                    var rectStep = (Vector2RectStep)value;
                    _rectStepMinX.SetValueWithoutNotify(rectStep.MinX);
                    _rectStepMinY.SetValueWithoutNotify(rectStep.MinY);
                    _rectStepMaxX.SetValueWithoutNotify(rectStep.MaxX);
                    _rectStepMaxY.SetValueWithoutNotify(rectStep.MaxY);
                    _rectStepStep.SetValueWithoutNotify(rectStep.Step);
                    break;
                case VectorType.RandomLerpStep:
                    var lerpStep = (Vector2LerpStep)value;
                    _lerpStepFromX.SetValueWithoutNotify(lerpStep.FromX);
                    _lerpStepFromY.SetValueWithoutNotify(lerpStep.FromY);
                    _lerpStepToX.SetValueWithoutNotify(lerpStep.ToX);
                    _lerpStepToY.SetValueWithoutNotify(lerpStep.ToY);
                    _lerpStepStep.SetValueWithoutNotify(lerpStep.Step);
                    break;
                case VectorType.RandomCircle:
                    var circle = (Vector2Circle)value;
                    _circleX.SetValueWithoutNotify(circle.X);
                    _circleY.SetValueWithoutNotify(circle.Y);
                    _circleRadius.SetValueWithoutNotify(circle.Radius);
                    break;
            }
        }
        private void UpdatePanels()
        {
            _panelValue.style.display = _currentType == VectorType.Value ? DisplayStyle.Flex : DisplayStyle.None;
            _panelRect.style.display = _currentType == VectorType.RandomRect
                ? DisplayStyle.Flex : DisplayStyle.None;
            _panelRectStep.style.display = _currentType == VectorType.RandomRectStep
                ? DisplayStyle.Flex : DisplayStyle.None;
            _panelLerp.style.display = _currentType == VectorType.RandomLerp
                ? DisplayStyle.Flex : DisplayStyle.None;
            _panelLerpStep.style.display = _currentType == VectorType.RandomLerpStep
                ? DisplayStyle.Flex : DisplayStyle.None;
            _panelCircle.style.display = _currentType == VectorType.RandomCircle ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Carries the current "primary" point over as a seed when switching variant, same
        // philosophy as FloatValueView - don't reset to 0 and lose the author's place.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = _typeChoices.Value.Value;
            if (newType == _currentType) return;
            var (seedX, seedY) = _currentType switch
            {
                VectorType.Value => (_valueX.value, _valueY.value),
                VectorType.RandomRect => (_rectMinX.value, _rectMinY.value),
                VectorType.RandomRectStep => (_rectStepMinX.value, _rectStepMinY.value),
                VectorType.RandomLerp => (_lerpFromX.value, _lerpFromY.value),
                VectorType.RandomLerpStep => (_lerpStepFromX.value, _lerpStepFromY.value),
                VectorType.RandomCircle => (_circleX.value, _circleY.value),
                _ => (0f, 0f),
            };
            IVector2 newValue = newType switch
            {
                VectorType.Value => new Vector2Value(seedX, seedY),
                VectorType.RandomRect => new Vector2Rect(seedX, seedY, seedX, seedY),
                VectorType.RandomLerp => new Vector2Lerp(seedX, seedY, seedX, seedY),
                VectorType.RandomRectStep => new Vector2RectStep(seedX, seedY, seedX, seedY, 0f),
                VectorType.RandomLerpStep => new Vector2LerpStep(seedX, seedY, seedX, seedY, 0f),
                VectorType.RandomCircle => new Vector2Circle(seedX, seedY, 0f),
                _ => new Vector2Value(seedX, seedY),
            };

            Refresh(newValue);
            _valueChanged.OnNext(newValue);
        }

        private UniTask OnFieldChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            // Only the visible variant's fields are clamped: the hidden panels still hold whatever
            // they were last refreshed with, and running a range over a field the author cannot
            // see would report a clamp they did not cause.
            IVector2 value = _currentType switch
            {
                VectorType.Value => new Vector2Value(C(_valueX, "x"), C(_valueY, "y")),
                VectorType.RandomRect => new Vector2Rect(
                    C(_rectMinX, "minX"), C(_rectMinY, "minY"), C(_rectMaxX, "maxX"), C(_rectMaxY, "maxY")),
                VectorType.RandomLerp => new Vector2Lerp(
                    C(_lerpFromX, "fromx"), C(_lerpFromY, "fromy"), C(_lerpToX, "tox"), C(_lerpToY, "toy")),
                VectorType.RandomRectStep => new Vector2RectStep(
                    C(_rectStepMinX, "minX"), C(_rectStepMinY, "minY"), C(_rectStepMaxX, "maxX"), C(_rectStepMaxY, "maxY"),
                    M(_rectStepStep, "step")),
                VectorType.RandomLerpStep => new Vector2LerpStep(
                    C(_lerpStepFromX, "fromx"), C(_lerpStepFromY, "fromy"), C(_lerpStepToX, "tox"), C(_lerpStepToY, "toy"),
                    M(_lerpStepStep, "step")),
                    M(_rectStepStep, "step")),
                VectorType.RandomCircle => new Vector2Circle(
                    C(_circleX, "x"), C(_circleY, "y"), M(_circleRadius, "radius")),
                _ => new Vector2Value(0f, 0f),
            };
            _valueChanged.OnNext(value);
            return UniTask.CompletedTask;
        }

        private float C(FloatField field, string suffix) =>
            ValueFieldClamp.Apply(field, _range, _fieldPath + "." + suffix);
        private float M(FloatField field, string suffix) =>
            ValueFieldClamp.Apply(field, _magnitude, _fieldPath + "." + suffix);

        public void Dispose()
        {
            _disposables.Dispose();
            _typeChoices.Dispose();
            _fieldRunner.Dispose();
            _valueChanged.Dispose();
        }
    }
}
