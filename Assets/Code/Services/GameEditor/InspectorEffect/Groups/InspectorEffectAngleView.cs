using BH.Core.Models.Groups;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Composites;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums.Effects;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Shared.Localization;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using System.Collections.Generic;
using System;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorEffect.Groups
{
    /// <summary>
    /// EffectData.Angle group - EffectAngleType dropdown (Value/CurvesOverLife/
    /// CurvesBySpeed/RandomUniform/RandomPerComponent) swaps which generic slot fields are shown,
    /// mirroring EffectAngleState's own Show* mapping. Curve opens the shared modal
    /// CurveEditorView (Inspector/Contextual/) rather than embedding a curve editor inline in the
    /// foldout. Bound by EffectId (resolved to EffectData via Level.Resources.Effects) rather
    /// than EffectObject - see InspectorEffectView (tab root) for the Bind/Unbind lifecycle this
    /// is driven by.
    /// </summary>
    public class InspectorEffectAngleView : IDisposable
    {
        private static readonly List<string> TypeChoices = new()
        {
            nameof(EffectAngleType.Value), nameof(EffectAngleType.CurvesOverLife), nameof(EffectAngleType.CurvesBySpeed),
            nameof(EffectAngleType.RandomUniform), nameof(EffectAngleType.RandomPerComponent),
        };
        // The offered values, in the order the dropdown lists them - the wrapper reads the
        // selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly EffectAngleType[] EffectAngleTypeValues = { EffectAngleType.Value, EffectAngleType.CurvesOverLife, EffectAngleType.CurvesBySpeed, EffectAngleType.RandomUniform, EffectAngleType.RandomPerComponent };


        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CurveEditorView _curveEditor;

        private readonly Foldout _foldout;
        private readonly DropdownField _typeDropdown;
        private readonly LocalizedEnumDropdown<EffectAngleType> _typeChoices;

        private readonly VisualElement _curveRow;
        private readonly Label _curveSummary;
        private readonly Button _curveEdit;
        private readonly VisualElement _speedRangeRow;
        private readonly Vector2ValueView _speedRangeView;
        private readonly VisualElement _angleARow;
        private readonly Label _angleALabel;
        private readonly FloatValueView _angleAView;
        private readonly VisualElement _angleBRow;
        private readonly FloatValueView _angleBView;

        private readonly CompositeDisposable _disposables = new(8);

        private CurveValue _curve = new();
        private IVector2 _speedRange = new Vector2Value(0f, 0f);
        private IFloat _angleA = new FloatValue(0f);
        private IFloat _angleB = new FloatValue(0f);
        private EffectAngleType _currentType;

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        private readonly ILocalizedText _loc;

        public InspectorEffectAngleView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, CurveEditorView curveEditor,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _loc = loc;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _curveEditor = curveEditor;

            _foldout = root.Q<Foldout>("effect-angle-foldout");

            _typeDropdown = new DropdownField(loc.Get("field_common_type"), new List<string>(TypeChoices), 0);
            _typeChoices = new LocalizedEnumDropdown<EffectAngleType>(_typeDropdown, loc, EffectAngleTypeValues);
            binder.BindLabel(_typeDropdown, "field_common_type");
            _typeDropdown.AddToClassList("dropdown1");
            _typeDropdown.StretchWidth();

            // A spacer rather than a reset: putting the type back to its default DISCARDS the whole
            // sub-object (a curve's keys, a random range), which is the GROUP reset's job and reads
            // as a different action from the field resets beside it.
            InspectorRowActions.Wrap(_typeDropdown, _foldout,
                "hint_editor_inspector-effect_angle-type", null, _disposables);

            _curveRow = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
            _curveRow.AddToClassList("inspector-fields");
            _curveSummary = new Label { style = { flexGrow = 1 } };
            _curveSummary.AddToClassList("text1");
            _curveEdit = new Button(OnCurveEditClicked) { text = _loc.Get("editor_effect_edit-curve") };
            _curveEdit.AddToClassList("btn1");
            _curveRow.Add(_curveSummary);
            _curveRow.Add(_curveEdit);
            _foldout.Add(_curveRow);
            InspectorRowActions.AttachTo(_curveRow,
                "hint_editor_inspector-effect_angle-curve", ResetCurve, _disposables);

            var speedRangeRow = CreateVector2Row(_loc.Get("field_common_speed-range"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _speedRangeRow = speedRangeRow.row; _speedRangeView = speedRangeRow.view;
            InspectorRowActions.AttachTo(_speedRangeRow,
                "hint_editor_inspector-effect_angle-speed-range", ResetSpeedRange, _disposables);
            var angleARow = CreateFloatRow(_loc.Get("field_common_angle"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _angleARow = angleARow.row; _angleALabel = angleARow.label; _angleAView = angleARow.view;
            InspectorRowActions.AttachTo(_angleARow,
                "hint_editor_inspector-effect_angle-a", ResetAngleA, _disposables);
            var angleBRow = CreateFloatRow(_loc.Get("field_common_angle-b"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _angleBRow = angleBRow.row; _angleBView = angleBRow.view;
            InspectorRowActions.AttachTo(_angleBRow,
                "hint_editor_inspector-effect_angle-b", ResetAngleB, _disposables);

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-angle-actions");
            var groupReset = actions?.Q<Button>("effect-angle-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            _typeChoices.Register().AddTo(_disposables);
            _typeDropdown.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _speedRangeView.ValueChanged.Subscribe(value => { _speedRange = value; Commit(); }).AddTo(_disposables);
            _angleAView.ValueChanged.Subscribe(value => { _angleA = value; Commit(); }).AddTo(_disposables);
            _angleBView.ValueChanged.Subscribe(value => { _angleB = value; Commit(); }).AddTo(_disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        private static (VisualElement row, Label label, FloatValueView view) CreateFloatRow(string label, EditorSettings settings, float dirtyFieldDelay, VisualElement parent, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");
            var labelElement = new Label(label);
            labelElement.AddToClassList("text1");
            row.Add(labelElement);
            var view = new FloatValueView(settings.Templates.FloatValueView, dirtyFieldDelay, loc, ValueRange.Unbounded, "Effect.Angle") { style = { flexGrow = 1 } };
            row.Add(view);
            parent.Add(row);
            return (row, labelElement, view);
        }
        private static (VisualElement row, Vector2ValueView view) CreateVector2Row(string label, EditorSettings settings, float dirtyFieldDelay, VisualElement parent, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");
            var labelElement = new Label(label);
            labelElement.AddToClassList("text1");
            row.Add(labelElement);
            var view = new Vector2ValueView(settings.Templates.Vector2ValueView, dirtyFieldDelay, loc, ValueRange.Unbounded, "Effect.Angle") { style = { flexGrow = 1 } };
            row.Add(view);
            parent.Add(row);
            return (row, view);
        }

        private bool TryGetEffectData(out EffectData effectData)
        {
            if (_draft != null)
            {
                effectData = _draft;
                return true;
            }
            effectData = null;
            return _gameData.ValidLevel && _gameData.Level.Resources.Effects.TryGetValue(_effectId, out effectData);
        }

        public void Bind(IReadOnlyList<EffectId> effectIds, EffectData draft = null)
        {
            _effectIds.Clear();
            if (effectIds != null) _effectIds.AddRange(effectIds);
            _effectId = _effectIds.Count > 0 ? _effectIds[0] : EffectId.Null;
            _draft = draft;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            Refresh();
        }
        public void Refresh()
        {
            if (!IsBind) return;
            if (!TryGetEffectData(out var effectData))
            {
                _foldout.SetEnabled(false);
                return;
            }
            _foldout.SetEnabled(true);

            var state = new EffectAngleState(effectData.Angle);
            _currentType = state.type;
            _curve = CurvesGroup.ExtractAngle(effectData.Angle) ?? new CurveValue();
            _speedRange = state.speedRange.ToIVector2();
            _angleA = state.angleA.ToIFloat();
            _angleB = state.angleB.ToIFloat();

            _typeChoices.SetValueWithoutNotify(_currentType);
            RefreshCurveSummary();
            _speedRangeView.Bind(_speedRange);
            _angleAView.Bind(_angleA);
            _angleBView.Bind(_angleB);

            UpdateLabels();
            UpdateVisibility();
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _effectId = EffectId.Null;
            _effectIds.Clear();
            _draft = null;
            _foldout.style.display = DisplayStyle.None;
            _speedRangeView.Unbind();
            _angleAView.Unbind();
            _angleBView.Unbind();
        }

        private void RefreshCurveSummary() => _curveSummary.text = _loc.Get("editor_effect_curve-keys", _curve.KeyFrames.Count);

        private static bool ShowCurve(EffectAngleType type) => type is EffectAngleType.CurvesOverLife or EffectAngleType.CurvesBySpeed;
        private static bool ShowSpeedRange(EffectAngleType type) => type == EffectAngleType.CurvesBySpeed;
        private static bool ShowAngleA(EffectAngleType type) => type is EffectAngleType.Value or EffectAngleType.RandomUniform or EffectAngleType.RandomPerComponent;
        private static bool ShowAngleB(EffectAngleType type) => type is EffectAngleType.RandomUniform or EffectAngleType.RandomPerComponent;

        private void UpdateLabels()
        {
            _angleALabel.text = _loc.Get(_currentType == EffectAngleType.Value
                ? "field_common_angle"
                : "field_common_angle-a");
        }
        private void UpdateVisibility()
        {
            _curveRow.style.display = ShowCurve(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _speedRangeRow.style.display = ShowSpeedRange(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _angleARow.style.display = ShowAngleA(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _angleBRow.style.display = ShowAngleB(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            _currentType = _typeChoices.Value.Value;
            UpdateLabels();
            UpdateVisibility();
            Commit();
        }
        private void OnCurveEditClicked()
        {
            if (!IsBind) return;
            _curveEditor.Open("editor_curve-editor_angle", _curve).Subscribe(value =>
            {
                _curve = value;
                RefreshCurveSummary();
                Commit();
            }).AddTo(_disposables);
        }

        private void Commit()
        {
            if (!IsBind) return;

            var state = new EffectAngleState
            {
                type = _currentType,
                speedRange = new Vector2State(_speedRange),
                angleA = new FloatState(_angleA),
                angleB = new FloatState(_angleB),
            };

            ExecuteOrApply<OpLevelObjectEffectAngle>((operation, effectId) => operation.Init(effectId, state.ToIEffectAngle(_curve)));
        }

        // Every reset writes into the cached slot and re-commits the WHOLE group, because that is
        // the only granularity this family has - OpLevelObjectEffectAngle carries an IEffectAngle,
        // not a field of one. So a field reset and the group reset differ in how much they change,
        // never in how they get there, and both are one undo step by construction.
        //
        // Unlike Scale and Shape, no slot here is shared between types: the speed range only exists
        // under CurvesBySpeed and the two angles mean the same thing under every type that shows
        // them, so no default depends on _currentType.

        private void ResetCurve()
        {
            if (!IsBind) return;
            _curve = EffectRules.GetCurve_Default();
            RefreshCurveSummary();
            Commit();
        }
        private void ResetSpeedRange()
        {
            if (!IsBind) return;
            _speedRange = DefaultSpeedRange();
            _speedRangeView.Bind(_speedRange);
            Commit();
        }
        private void ResetAngleA()
        {
            if (!IsBind) return;
            _angleA = DefaultAngleA();
            _angleAView.Bind(_angleA);
            Commit();
        }
        private void ResetAngleB()
        {
            if (!IsBind) return;
            _angleB = DefaultAngleB();
            _angleBView.Bind(_angleB);
            Commit();
        }

        // The type goes back too, which is what makes this the group's reset rather than "all of
        // its fields": EffectRules.Angle.Type_Default is as much a part of what the SDK ships as
        // any number below it.
        private void ResetGroup()
        {
            if (!IsBind) return;

            _currentType = (EffectAngleType)EffectRules.Angle.Type_Default;
            _curve = EffectRules.GetCurve_Default();
            _speedRange = DefaultSpeedRange();
            _angleA = DefaultAngleA();
            _angleB = DefaultAngleB();

            _typeChoices.SetValueWithoutNotify(_currentType);
            _speedRangeView.Bind(_speedRange);
            _angleAView.Bind(_angleA);
            _angleBView.Bind(_angleB);
            RefreshCurveSummary();
            UpdateLabels();
            UpdateVisibility();

            Commit();
        }

        // A fresh instance per call rather than a shared static: these are polymorphic Values and
        // the model keeps whichever instance it is handed, so one shared object would put the same
        // reference into every preset the reset reaches.
        private static IVector2 DefaultSpeedRange() =>
            new Vector2Value(EffectRules.Angle.BySpeedRange_X_Default, EffectRules.Angle.BySpeedRange_Y_Default);
        private static IFloat DefaultAngleA() => new FloatValue(EffectRules.Angle.A_Default);
        private static IFloat DefaultAngleB() => new FloatValue(EffectRules.Angle.B_Default);

        // One operation per DISTINCT EffectId, as a single undo step. The targets are presets, not
        // objects: OpLevelObjectEffectXxx is keyed by EffectId and already reaches every
        // EffectObject pointing at it, so five selected objects sharing one preset must produce ONE
        // operation - five would be five identical writes and five children in the undo step for
        // one logical edit.
        //
        // Draft mode is unchanged and deliberately single-target: the resource editor edits one
        // copy before Save, and there is no selection behind it at all.
        private void ExecuteOrApply<TOperation>(Action<TOperation, EffectId> init)
            where TOperation : LevelEditorOperation, IEffectResourceOperation
        {
            if (_draft != null)
            {
                var operation = _operationPool.Get<TOperation>();
                init(operation, _effectId);
                operation.ApplyTo(_draft);
                _operationPool.Release(operation);
                return;
            }

            _editor.ExecuteForEach(_operationPool, _gameData, _effectIds, init);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _speedRangeView.Dispose();
            _angleAView.Dispose();
            _angleBView.Dispose();
        }
    }
}
