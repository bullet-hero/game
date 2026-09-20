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
    /// <summary> IValueView&lt;IVector4&gt; - Value (X/Y/Z/W) / RandomRect (Min/Max) / RandomRectStep (+Step) / RandomCircle (Center/Radius). </summary>
    public class Vector4ValueView : VisualElement, IValueView<IVector4>, IMixedAware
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

        private readonly FloatField _valueX, _valueY, _valueZ, _valueW;
        private readonly FloatField _rectMinX, _rectMinY, _rectMinZ, _rectMinW, _rectMaxX, _rectMaxY, _rectMaxZ, _rectMaxW;
        private readonly FloatField _rectStepMinX, _rectStepMinY, _rectStepMinZ, _rectStepMinW,
            _rectStepMaxX, _rectStepMaxY, _rectStepMaxZ, _rectStepMaxW, _rectStepStep;
        private readonly FloatField _lerpFromX, _lerpFromY, _lerpFromZ, _lerpFromW, _lerpToX, _lerpToY, _lerpToZ, _lerpToW;
        private readonly FloatField _lerpStepFromX, _lerpStepFromY, _lerpStepFromZ, _lerpStepFromW, _lerpStepToX, _lerpStepToY, _lerpStepToZ, _lerpStepToW, _lerpStepStep;
        private readonly FloatField _circleX, _circleY, _circleZ, _circleW, _circleRadius;

        private readonly AsyncRunner<ChangeEvent<float>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(16);
        private readonly Subject<IVector4> _valueChanged = new();
        public IObservable<IVector4> ValueChanged => _valueChanged;

        private VectorType _currentType;

        // Handed over by the owner - see Vector2ValueView's note on why the bound cannot live here.
        private readonly ValueRange _range;
        private readonly ValueRange _magnitude;
        private readonly string _fieldPath;

        public bool IsBind { get; private set; }

        public Vector4ValueView(VisualTreeAsset template, float dirtyFieldDelay, ILocalizedText text,
            ValueRange range, string fieldPath = null)
        {
            if (template != null) template.CloneTree(this);

            _range = range;
            _magnitude = ValueFieldClamp.MagnitudeOf(range);
            _fieldPath = string.IsNullOrEmpty(fieldPath) ? nameof(Vector4ValueView) : fieldPath;

            _type = this.Q<DropdownField>("value-type");
            _panelValue = this.Q<VisualElement>("panel-value");
            _panelRect = this.Q<VisualElement>("panel-randomrect");
            _panelRectStep = this.Q<VisualElement>("panel-randomrectstep");
            _panelCircle = this.Q<VisualElement>("panel-randomcircle");
            _panelLerp = this.Q<VisualElement>("panel-randomlerp");
            _panelLerpStep = this.Q<VisualElement>("panel-randomlerpstep");

            _valueX = this.Q<FloatField>("value-x");
            _valueY = this.Q<FloatField>("value-y");
            _valueZ = this.Q<FloatField>("value-z");
            _valueW = this.Q<FloatField>("value-w");
            _rectMinX = this.Q<FloatField>("rect-minx");
            _rectMinY = this.Q<FloatField>("rect-miny");
            _rectMinZ = this.Q<FloatField>("rect-minz");
            _rectMinW = this.Q<FloatField>("rect-minw");
            _rectMaxX = this.Q<FloatField>("rect-maxx");
            _rectMaxY = this.Q<FloatField>("rect-maxy");
            _rectMaxZ = this.Q<FloatField>("rect-maxz");
            _rectMaxW = this.Q<FloatField>("rect-maxw");
            _rectStepMinX = this.Q<FloatField>("rectstep-minx");
            _rectStepMinY = this.Q<FloatField>("rectstep-miny");
            _rectStepMinZ = this.Q<FloatField>("rectstep-minz");
            _rectStepMinW = this.Q<FloatField>("rectstep-minw");
            _rectStepMaxX = this.Q<FloatField>("rectstep-maxx");
            _rectStepMaxY = this.Q<FloatField>("rectstep-maxy");
            _rectStepMaxZ = this.Q<FloatField>("rectstep-maxz");
            _rectStepMaxW = this.Q<FloatField>("rectstep-maxw");
            _rectStepStep = this.Q<FloatField>("rectstep-step");
            _lerpFromX = this.Q<FloatField>("lerp-fromx");
            _lerpFromY = this.Q<FloatField>("lerp-fromy");
            _lerpFromZ = this.Q<FloatField>("lerp-fromz");
            _lerpFromW = this.Q<FloatField>("lerp-fromw");
            _lerpToX = this.Q<FloatField>("lerp-tox");
            _lerpToY = this.Q<FloatField>("lerp-toy");
            _lerpToZ = this.Q<FloatField>("lerp-toz");
            _lerpToW = this.Q<FloatField>("lerp-tow");
            _lerpStepFromX = this.Q<FloatField>("lerpstep-fromx");
            _lerpStepFromY = this.Q<FloatField>("lerpstep-fromy");
            _lerpStepFromZ = this.Q<FloatField>("lerpstep-fromz");
            _lerpStepFromW = this.Q<FloatField>("lerpstep-fromw");
            _lerpStepToX = this.Q<FloatField>("lerpstep-tox");
            _lerpStepToY = this.Q<FloatField>("lerpstep-toy");
            _lerpStepToZ = this.Q<FloatField>("lerpstep-toz");
            _lerpStepToW = this.Q<FloatField>("lerpstep-tow");
            _lerpStepStep = this.Q<FloatField>("lerpstep-step");
            _circleX = this.Q<FloatField>("circle-x");
            _circleY = this.Q<FloatField>("circle-y");
            _circleZ = this.Q<FloatField>("circle-z");
            _circleW = this.Q<FloatField>("circle-w");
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
            yield return _valueX; yield return _valueY; yield return _valueZ; yield return _valueW;
            yield return _rectMinX; yield return _rectMinY; yield return _rectMinZ; yield return _rectMinW;
            yield return _rectMaxX; yield return _rectMaxY; yield return _rectMaxZ; yield return _rectMaxW;
            yield return _rectStepMinX; yield return _rectStepMinY; yield return _rectStepMinZ; yield return _rectStepMinW;
            yield return _rectStepMaxX; yield return _rectStepMaxY; yield return _rectStepMaxZ; yield return _rectStepMaxW;
            yield return _rectStepStep;
            yield return _lerpFromX; yield return _lerpFromY; yield return _lerpFromZ; yield return _lerpFromW; yield return _lerpToX; yield return _lerpToY; yield return _lerpToZ; yield return _lerpToW;
            yield return _lerpStepFromX; yield return _lerpStepFromY; yield return _lerpStepFromZ; yield return _lerpStepFromW; yield return _lerpStepToX; yield return _lerpStepToY; yield return _lerpStepToZ; yield return _lerpStepToW; yield return _lerpStepStep;
            yield return _circleX; yield return _circleY; yield return _circleZ; yield return _circleW; yield return _circleRadius;
        }

        public void Bind(IVector4 value)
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

            var mixedW = mask.HasFlag(ValueMixedMask.W);
            var mixedZ = mask.HasFlag(ValueMixedMask.Z);
            MixedValueUI.Set(_valueZ, mixedZ);
            MixedValueUI.Set(_valueW, mixedW);
            MixedValueUI.Set(_rectMinZ, mixedZ);
            MixedValueUI.Set(_rectMinW, mixedW);
            MixedValueUI.Set(_rectMaxZ, mixedZ);
            MixedValueUI.Set(_rectMaxW, mixedW);
            MixedValueUI.Set(_rectStepMinZ, mixedZ);
            MixedValueUI.Set(_rectStepMinW, mixedW);
            MixedValueUI.Set(_rectStepMaxZ, mixedZ);
            MixedValueUI.Set(_lerpFromZ, mixedZ);
            MixedValueUI.Set(_lerpToZ, mixedZ);
            MixedValueUI.Set(_lerpStepFromZ, mixedZ);
            MixedValueUI.Set(_lerpStepToZ, mixedZ);
            MixedValueUI.Set(_rectStepMaxW, mixedW);
            MixedValueUI.Set(_lerpFromW, mixedW);
            MixedValueUI.Set(_lerpToW, mixedW);
            MixedValueUI.Set(_lerpStepFromW, mixedW);
            MixedValueUI.Set(_lerpStepToW, mixedW);
            MixedValueUI.Set(_circleZ, mixedZ);
            MixedValueUI.Set(_circleW, mixedW);
        }

        public void Unbind()
        {
            IsBind = false;
        }

        private void Refresh(IVector4 value)
        {
            _currentType = value.GetModelType();
            _typeChoices.SetValueWithoutNotify(_currentType);
            UpdatePanels();

            switch (_currentType)
            {
                case VectorType.Value:
                    var v = (Vector4Value)value;
                    _valueX.SetValueWithoutNotify(v.X);
                    _valueY.SetValueWithoutNotify(v.Y);
                    _valueZ.SetValueWithoutNotify(v.Z);
                    _valueW.SetValueWithoutNotify(v.W);
                    break;
                // A segment has its OWN panel rather than borrowing the rect's: the two ends are
                // "from" and "to", not "min" and "max", and nothing orders them, so a descending
                // segment would read as an error under the rect's labels.
                case VectorType.RandomRect:
                    var rect = (Vector4Rect)value;
                    _rectMinX.SetValueWithoutNotify(rect.MinX);
                    _rectMinY.SetValueWithoutNotify(rect.MinY);
                    _rectMinZ.SetValueWithoutNotify(rect.MinZ);
                    _rectMinW.SetValueWithoutNotify(rect.MinW);
                    _rectMaxX.SetValueWithoutNotify(rect.MaxX);
                    _rectMaxY.SetValueWithoutNotify(rect.MaxY);
                    _rectMaxZ.SetValueWithoutNotify(rect.MaxZ);
                    _rectMaxW.SetValueWithoutNotify(rect.MaxW);
                    break;
                case VectorType.RandomLerp:
                    var lerp = (Vector4Lerp)value;
                    _lerpFromX.SetValueWithoutNotify(lerp.FromX);
                    _lerpFromY.SetValueWithoutNotify(lerp.FromY);
                    _lerpFromZ.SetValueWithoutNotify(lerp.FromZ);
                    _lerpFromW.SetValueWithoutNotify(lerp.FromW);
                    _lerpToX.SetValueWithoutNotify(lerp.ToX);
                    _lerpToY.SetValueWithoutNotify(lerp.ToY);
                    _lerpToZ.SetValueWithoutNotify(lerp.ToZ);
                    _lerpToW.SetValueWithoutNotify(lerp.ToW);
                    break;
                case VectorType.RandomRectStep:
                    var rectStep = (Vector4RectStep)value;
                    _rectStepMinX.SetValueWithoutNotify(rectStep.MinX);
                    _rectStepMinY.SetValueWithoutNotify(rectStep.MinY);
                    _rectStepMinZ.SetValueWithoutNotify(rectStep.MinZ);
                    _rectStepMinW.SetValueWithoutNotify(rectStep.MinW);
                    _rectStepMaxX.SetValueWithoutNotify(rectStep.MaxX);
                    _rectStepMaxY.SetValueWithoutNotify(rectStep.MaxY);
                    _rectStepMaxZ.SetValueWithoutNotify(rectStep.MaxZ);
                    _rectStepMaxW.SetValueWithoutNotify(rectStep.MaxW);
                    _rectStepStep.SetValueWithoutNotify(rectStep.Step);
                    break;
                case VectorType.RandomLerpStep:
                    var lerpStep = (Vector4LerpStep)value;
                    _lerpStepFromX.SetValueWithoutNotify(lerpStep.FromX);
                    _lerpStepFromY.SetValueWithoutNotify(lerpStep.FromY);
                    _lerpStepFromZ.SetValueWithoutNotify(lerpStep.FromZ);
                    _lerpStepFromW.SetValueWithoutNotify(lerpStep.FromW);
                    _lerpStepToX.SetValueWithoutNotify(lerpStep.ToX);
                    _lerpStepToY.SetValueWithoutNotify(lerpStep.ToY);
                    _lerpStepToZ.SetValueWithoutNotify(lerpStep.ToZ);
                    _lerpStepToW.SetValueWithoutNotify(lerpStep.ToW);
                    _lerpStepStep.SetValueWithoutNotify(lerpStep.Step);
                    break;
                case VectorType.RandomCircle:
                    var circle = (Vector4Circle)value;
                    _circleX.SetValueWithoutNotify(circle.X);
                    _circleY.SetValueWithoutNotify(circle.Y);
                    _circleZ.SetValueWithoutNotify(circle.Z);
                    _circleW.SetValueWithoutNotify(circle.W);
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
        // philosophy as Vector2ValueView - don't reset to 0 and lose the author's place.
        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;

            var newType = _typeChoices.Value.Value;
            if (newType == _currentType) return;
            var (seedX, seedY, seedZ, seedW) = _currentType switch
            {
                VectorType.Value => (_valueX.value, _valueY.value, _valueZ.value, _valueW.value),
                VectorType.RandomRect => (_rectMinX.value, _rectMinY.value, _rectMinZ.value, _rectMinW.value),
                VectorType.RandomRectStep => (_rectStepMinX.value, _rectStepMinY.value, _rectStepMinZ.value, _rectStepMinW.value),
                VectorType.RandomLerp => (_lerpFromX.value, _lerpFromY.value, _lerpFromZ.value, _lerpFromW.value),
                VectorType.RandomLerpStep => (_lerpStepFromX.value, _lerpStepFromY.value, _lerpStepFromZ.value, _lerpStepFromW.value),
                VectorType.RandomCircle => (_circleX.value, _circleY.value, _circleZ.value, _circleW.value),
                _ => (0f, 0f, 0f, 0f),
            };
            IVector4 newValue = newType switch
            {
                VectorType.Value => new Vector4Value(seedX, seedY, seedZ, seedW),
                VectorType.RandomRect => new Vector4Rect(seedX, seedY, seedZ, seedW, seedX, seedY, seedZ, seedW),
                VectorType.RandomLerp => new Vector4Lerp(seedX, seedY, seedZ, seedW, seedX, seedY, seedZ, seedW),
                VectorType.RandomRectStep => new Vector4RectStep(seedX, seedY, seedZ, seedW, seedX, seedY, seedZ, seedW, 0f),
                VectorType.RandomLerpStep => new Vector4LerpStep(seedX, seedY, seedZ, seedW, seedX, seedY, seedZ, seedW, 0f),
                VectorType.RandomCircle => new Vector4Circle(seedX, seedY, seedZ, seedW, 0f),
                _ => new Vector4Value(seedX, seedY, seedZ, seedW),
            };

            Refresh(newValue);
            _valueChanged.OnNext(newValue);
        }

        private UniTask OnFieldChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            // Only the visible variant's fields are clamped - see Vector2ValueView's note.
            IVector4 value = _currentType switch
            {
                VectorType.Value => new Vector4Value(C(_valueX, "x"), C(_valueY, "y"), C(_valueZ, "z"), C(_valueW, "w")),
                VectorType.RandomRect => new Vector4Rect(
                    C(_rectMinX, "minX"), C(_rectMinY, "minY"), C(_rectMinZ, "minZ"), C(_rectMinW, "minW"),
                    C(_rectMaxX, "maxX"), C(_rectMaxY, "maxY"), C(_rectMaxZ, "maxZ"), C(_rectMaxW, "maxW")),
                VectorType.RandomLerp => new Vector4Lerp(
                    C(_lerpFromX, "fromx"), C(_lerpFromY, "fromy"), C(_lerpFromZ, "fromz"), C(_lerpFromW, "fromw"), C(_lerpToX, "tox"), C(_lerpToY, "toy"), C(_lerpToZ, "toz"), C(_lerpToW, "tow")),
                    C(_rectMaxX, "maxX"), C(_rectMaxY, "maxY"), C(_rectMaxZ, "maxZ"), C(_rectMaxW, "maxW")),
                VectorType.RandomRectStep => new Vector4RectStep(
                    C(_rectStepMinX, "minX"), C(_rectStepMinY, "minY"), C(_rectStepMinZ, "minZ"), C(_rectStepMinW, "minW"),
                    C(_rectStepMaxX, "maxX"), C(_rectStepMaxY, "maxY"), C(_rectStepMaxZ, "maxZ"), C(_rectStepMaxW, "maxW"),
                    M(_rectStepStep, "step")),
                VectorType.RandomLerpStep => new Vector4LerpStep(
                    C(_lerpStepFromX, "fromx"), C(_lerpStepFromY, "fromy"), C(_lerpStepFromZ, "fromz"), C(_lerpStepFromW, "fromw"), C(_lerpStepToX, "tox"), C(_lerpStepToY, "toy"), C(_lerpStepToZ, "toz"), C(_lerpStepToW, "tow"),
                    M(_lerpStepStep, "step")),
                    C(_rectStepMaxX, "maxX"), C(_rectStepMaxY, "maxY"), C(_rectStepMaxZ, "maxZ"), C(_rectStepMaxW, "maxW"),
                    M(_rectStepStep, "step")),
                VectorType.RandomCircle => new Vector4Circle(
                    C(_circleX, "x"), C(_circleY, "y"), C(_circleZ, "z"), C(_circleW, "w"), M(_circleRadius, "radius")),
                _ => new Vector4Value(0f, 0f, 0f, 0f),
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
