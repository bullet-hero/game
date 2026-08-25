using BH.Core.Extensions;
using BH.Core.Models.States;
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
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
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
    /// EffectData.Shape group - EffectShapeType dropdown (Point/Circle/Rectangle/Line/
    /// Cone/Torus) swaps which generic slot fields are shown, mirroring EffectShapeState's own
    /// Show*/label-per-type mapping exactly (see that struct's constructor). Circle/Line/Cone/
    /// Torus additionally show a nested Spread sub-editor (its own EffectShapeSpreadType
    /// dropdown). Every change (type or any field) reconstructs an EffectShapeState from the
    /// current cached slot values and converts it back to a whole IEffectShape via
    /// EffectShapeState.ToIEffectShape(). Bound by EffectId (resolved to EffectData via
    /// Level.Resources.Effects) rather than EffectObject - see InspectorEffectView (tab root)
    /// for the Bind/Unbind lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectShapeView : IDisposable
    {
        private static readonly List<string> ShapeChoices = new()
        {
            nameof(EffectShapeType.Point), nameof(EffectShapeType.Circle), nameof(EffectShapeType.Rectangle),
            nameof(EffectShapeType.Line), nameof(EffectShapeType.Cone), nameof(EffectShapeType.Torus),
        };
        // The offered values, in the order the dropdown lists them - the wrapper reads the
        // selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly EffectShapeType[] EffectShapeTypeValues = { EffectShapeType.Point, EffectShapeType.Circle, EffectShapeType.Rectangle, EffectShapeType.Line, EffectShapeType.Cone, EffectShapeType.Torus };

        private static readonly List<string> SpreadChoices = new()
        {
            nameof(EffectShapeSpreadType.Random), nameof(EffectShapeSpreadType.Loop),
            nameof(EffectShapeSpreadType.PingPong), nameof(EffectShapeSpreadType.Sine),
        };
        // The offered values, in the order the dropdown lists them - the wrapper reads the
        // selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly EffectShapeSpreadType[] EffectShapeSpreadTypeValues = { EffectShapeSpreadType.Random, EffectShapeSpreadType.Loop, EffectShapeSpreadType.PingPong, EffectShapeSpreadType.Sine };


        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;

        private readonly Foldout _foldout;
        private readonly DropdownField _typeDropdown;
        private readonly LocalizedEnumDropdown<EffectShapeType> _typeChoices;

        private readonly VisualElement _value1Row;
        private readonly Label _value1Label;
        private readonly FloatValueView _value1View;
        private readonly VisualElement _value2Row;
        private readonly Label _value2Label;
        private readonly FloatValueView _value2View;
        private readonly VisualElement _arcRow;
        private readonly FloatValueView _arcView;
        private readonly VisualElement _heightRow;
        private readonly Label _heightLabel;
        private readonly FloatValueView _heightView;
        private readonly VisualElement _vector1Row;
        private readonly Label _vector1Label;
        private readonly Vector2ValueView _vector1View;
        private readonly VisualElement _vector2Row;
        private readonly Vector2ValueView _vector2View;

        private readonly VisualElement _spreadPanel;
        private readonly DropdownField _spreadTypeDropdown;
        private readonly LocalizedEnumDropdown<EffectShapeSpreadType> _spreadChoicesField;
        private readonly VisualElement _spreadRow;
        private readonly FloatValueView _spreadView;
        private readonly VisualElement _speedRow;
        private readonly FloatValueView _speedView;

        private readonly CompositeDisposable _disposables = new(16);

        // Cache of the currently-edited slot values - reconstructed into an EffectShapeState
        // (then converted to a whole IEffectShape) on every change, since a single-field edit
        // still needs every other current slot value to build a complete object.
        private IFloat _value1 = new FloatValue(0f);
        private IFloat _value2 = new FloatValue(0f);
        private IFloat _arc = new FloatValue(0f);
        private IFloat _height = new FloatValue(0f);
        private IVector2 _vector1 = new Vector2Value(0f, 0f);
        private IVector2 _vector2 = new Vector2Value(0f, 0f);
        private IFloat _spreadSpread = new FloatValue(0f);
        private IFloat _spreadSpeed = new FloatValue(0f);
        private EffectShapeType _currentType;
        private EffectShapeSpreadType _currentSpreadType;

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        private readonly ILocalizedText _loc;

        public InspectorEffectShapeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _loc = loc;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _foldout = root.Q<Foldout>("effect-shape-foldout");

            _typeDropdown = new DropdownField(loc.Get("field_common_type"), new List<string>(ShapeChoices), 0);
            _typeChoices = new LocalizedEnumDropdown<EffectShapeType>(_typeDropdown, loc, EffectShapeTypeValues);
            binder.BindLabel(_typeDropdown, "field_common_type");
            _typeDropdown.AddToClassList("dropdown1");
            _typeDropdown.StretchWidth();
            _foldout.Add(_typeDropdown);

            var value1Row = CreateFloatRow("Radius", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _value1Row = value1Row.row; _value1Label = value1Row.label; _value1View = value1Row.view;
            var value2Row = CreateFloatRow("Thickness", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _value2Row = value2Row.row; _value2Label = value2Row.label; _value2View = value2Row.view;
            var arcRow = CreateFloatRow("Arc", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _arcRow = arcRow.row; _arcView = arcRow.view;
            var heightRow = CreateFloatRow("Height", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _heightRow = heightRow.row; _heightLabel = heightRow.label; _heightView = heightRow.view;
            var vector1Row = CreateVector2Row("Size", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _vector1Row = vector1Row.row; _vector1Label = vector1Row.label; _vector1View = vector1Row.view;
            var vector2Row = CreateVector2Row("End", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _vector2Row = vector2Row.row; _vector2View = vector2Row.view;

            _spreadPanel = new VisualElement { style = { flexGrow = 1 } };
            _foldout.Add(_spreadPanel);
            var spreadHeader = new Label(loc.Get("field_common_spread"));
            binder.BindText(spreadHeader, "field_common_spread");
            spreadHeader.AddToClassList("text1");
            _spreadPanel.Add(spreadHeader);
            _spreadTypeDropdown = new DropdownField(loc.Get("field_common_spread-type"), new List<string>(SpreadChoices), 0);
            _spreadChoicesField = new LocalizedEnumDropdown<EffectShapeSpreadType>(_spreadTypeDropdown, loc, EffectShapeSpreadTypeValues);
            binder.BindLabel(_spreadTypeDropdown, "field_common_spread-type");
            _spreadTypeDropdown.AddToClassList("dropdown1");
            _spreadTypeDropdown.StretchWidth();
            _spreadPanel.Add(_spreadTypeDropdown);
            var spreadRow = CreateFloatRow("Spread", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _spreadPanel, _loc);
            _spreadRow = spreadRow.row; _spreadView = spreadRow.view;
            var speedRow = CreateFloatRow("Speed", settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _spreadPanel, _loc);
            _speedRow = speedRow.row; _speedView = speedRow.view;

            _typeChoices.Register().AddTo(_disposables);
            _typeDropdown.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _spreadChoicesField.Register().AddTo(_disposables);
            _spreadTypeDropdown.SubscribeCallbackValue(OnSpreadTypeChanged).AddTo(_disposables);
            _value1View.ValueChanged.Subscribe(value => { _value1 = value; Commit(); }).AddTo(_disposables);
            _value2View.ValueChanged.Subscribe(value => { _value2 = value; Commit(); }).AddTo(_disposables);
            _arcView.ValueChanged.Subscribe(value => { _arc = value; Commit(); }).AddTo(_disposables);
            _heightView.ValueChanged.Subscribe(value => { _height = value; Commit(); }).AddTo(_disposables);
            _vector1View.ValueChanged.Subscribe(value => { _vector1 = value; Commit(); }).AddTo(_disposables);
            _vector2View.ValueChanged.Subscribe(value => { _vector2 = value; Commit(); }).AddTo(_disposables);
            _spreadView.ValueChanged.Subscribe(value => { _spreadSpread = value; Commit(); }).AddTo(_disposables);
            _speedView.ValueChanged.Subscribe(value => { _spreadSpeed = value; Commit(); }).AddTo(_disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        private static (VisualElement row, Label label, FloatValueView view) CreateFloatRow(string label, EditorSettings settings, float dirtyFieldDelay, VisualElement parent, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");
            var labelElement = new Label(label);
            labelElement.AddToClassList("text1");
            row.Add(labelElement);
            var view = new FloatValueView(settings.Templates.FloatValueView, dirtyFieldDelay, loc, ValueRange.Unbounded, "Effect.Shape") { style = { flexGrow = 1 } };
            row.Add(view);
            parent.Add(row);
            return (row, labelElement, view);
        }
        private static (VisualElement row, Label label, Vector2ValueView view) CreateVector2Row(string label, EditorSettings settings, float dirtyFieldDelay, VisualElement parent, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");
            var labelElement = new Label(label);
            labelElement.AddToClassList("text1");
            row.Add(labelElement);
            var view = new Vector2ValueView(settings.Templates.Vector2ValueView, dirtyFieldDelay, loc, ValueRange.Unbounded, "Effect.Shape") { style = { flexGrow = 1 } };
            row.Add(view);
            parent.Add(row);
            return (row, labelElement, view);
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

            var state = new EffectShapeState(effectData.Shape);
            _currentType = state.type;
            _value1 = state.value1.ToIFloat();
            _value2 = state.value2.ToIFloat();
            _arc = state.arc.ToIFloat();
            _height = state.height.ToIFloat();
            _vector1 = state.vector1.ToIVector2();
            _vector2 = state.vector2.ToIVector2();
            _currentSpreadType = state.spread.type;
            _spreadSpread = state.spread.spread.ToIFloat();
            _spreadSpeed = state.spread.speed.ToIFloat();

            _typeChoices.SetValueWithoutNotify(_currentType);
            _spreadChoicesField.SetValueWithoutNotify(_currentSpreadType);

            _value1View.Bind(_value1);
            _value2View.Bind(_value2);
            _arcView.Bind(_arc);
            _heightView.Bind(_height);
            _vector1View.Bind(_vector1);
            _vector2View.Bind(_vector2);
            _spreadView.Bind(_spreadSpread);
            _speedView.Bind(_spreadSpeed);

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
            _value1View.Unbind();
            _value2View.Unbind();
            _arcView.Unbind();
            _heightView.Unbind();
            _vector1View.Unbind();
            _vector2View.Unbind();
            _spreadView.Unbind();
            _speedView.Unbind();
        }

        private static bool ShowValue1(EffectShapeType type) => type is EffectShapeType.Circle or EffectShapeType.Cone or EffectShapeType.Torus;
        private static bool ShowValue2(EffectShapeType type) => type is EffectShapeType.Circle or EffectShapeType.Cone or EffectShapeType.Torus;
        private static bool ShowArc(EffectShapeType type) => type is EffectShapeType.Circle or EffectShapeType.Cone or EffectShapeType.Torus;
        private static bool ShowHeight(EffectShapeType type) => type is EffectShapeType.Circle or EffectShapeType.Cone;
        private static bool ShowVector1(EffectShapeType type) => type is EffectShapeType.Rectangle or EffectShapeType.Line;
        private static bool ShowVector2(EffectShapeType type) => type == EffectShapeType.Line;
        private static bool ShowSpread(EffectShapeType type) => type is EffectShapeType.Circle or EffectShapeType.Line or EffectShapeType.Cone or EffectShapeType.Torus;
        private static bool ShowSpreadSpread(EffectShapeSpreadType type) => type is EffectShapeSpreadType.Random or EffectShapeSpreadType.Loop or EffectShapeSpreadType.PingPong;
        private static bool ShowSpreadSpeed(EffectShapeSpreadType type) => type is EffectShapeSpreadType.Loop or EffectShapeSpreadType.PingPong;

        private void UpdateLabels()
        {
            _value1Label.text = _currentType switch
            {
                EffectShapeType.Circle => "Radius",
                EffectShapeType.Cone => "Top Radius",
                EffectShapeType.Torus => "Radius Minor",
                _ => "Value 1",
            };
            _value2Label.text = _currentType switch
            {
                EffectShapeType.Circle => "Thickness",
                EffectShapeType.Cone => "Base Radius",
                EffectShapeType.Torus => "Radius Major",
                _ => "Value 2",
            };
            _heightLabel.text = _currentType switch
            {
                EffectShapeType.Circle => "Aspect",
                _ => "Height",
            };
            _vector1Label.text = _currentType == EffectShapeType.Rectangle ? "Size" : "Start";
        }
        private void UpdateVisibility()
        {
            _value1Row.style.display = ShowValue1(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _value2Row.style.display = ShowValue2(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _arcRow.style.display = ShowArc(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _heightRow.style.display = ShowHeight(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _vector1Row.style.display = ShowVector1(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _vector2Row.style.display = ShowVector2(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _spreadPanel.style.display = ShowSpread(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _spreadRow.style.display = ShowSpreadSpread(_currentSpreadType) ? DisplayStyle.Flex : DisplayStyle.None;
            _speedRow.style.display = ShowSpreadSpeed(_currentSpreadType) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            _currentType = _typeChoices.Value.Value;
            UpdateLabels();
            UpdateVisibility();
            Commit();
        }
        private void OnSpreadTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            _currentSpreadType = _spreadChoicesField.Value.Value;
            UpdateVisibility();
            Commit();
        }

        private void Commit()
        {
            if (!IsBind) return;

            var state = new EffectShapeState
            {
                type = _currentType,
                value1 = new FloatState(_value1),
                value2 = new FloatState(_value2),
                arc = new FloatState(_arc),
                height = new FloatState(_height),
                vector1 = new Vector2State(_vector1),
                vector2 = new Vector2State(_vector2),
                spread = new EffectShapeSpreadState
                {
                    type = _currentSpreadType,
                    spread = new FloatState(_spreadSpread),
                    speed = new FloatState(_spreadSpeed),
                },
            };

            ExecuteOrApply<OpLevelObjectEffectShape>((operation, effectId) => operation.Init(effectId, state.ToIEffectShape()));
        }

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
            _value1View.Dispose();
            _value2View.Dispose();
            _arcView.Dispose();
            _heightView.Dispose();
            _vector1View.Dispose();
            _vector2View.Dispose();
            _spreadView.Dispose();
            _speedView.Dispose();
        }
    }
}
