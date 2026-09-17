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
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared.Elements;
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

        // The four slots whose MEANING moves with the shape type, so their hints move with it too -
        // see UpdateLabels, which is the one place all of label, hint and default are decided.
        private readonly HintTooltipButton _value1Hint;
        private readonly HintTooltipButton _value2Hint;
        private readonly HintTooltipButton _heightHint;
        private readonly HintTooltipButton _vector1Hint;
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

            // A spacer rather than a reset: putting the type back to its default DISCARDS the whole
            // sub-object (a circle's radius, a line's ends), which is the GROUP reset's job and
            // reads as a different action from the field resets beside it. The spread type below
            // takes the same treatment for the same reason.
            InspectorRowActions.Wrap(_typeDropdown, _foldout,
                "hint_editor_inspector-effect_shape-type", null, _disposables);

            var value1Row = CreateFloatRow(_loc.Get("field_common_radius"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _value1Row = value1Row.row; _value1Label = value1Row.label; _value1View = value1Row.view;
            _value1Hint = InspectorRowActions.AttachTo(_value1Row,
                "hint_editor_inspector-effect_shape-circle-radius", ResetValue1, _disposables);
            var value2Row = CreateFloatRow(_loc.Get("field_common_thickness"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _value2Row = value2Row.row; _value2Label = value2Row.label; _value2View = value2Row.view;
            _value2Hint = InspectorRowActions.AttachTo(_value2Row,
                "hint_editor_inspector-effect_shape-circle-thickness", ResetValue2, _disposables);
            var arcRow = CreateFloatRow(_loc.Get("field_common_arc"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _arcRow = arcRow.row; _arcView = arcRow.view;
            InspectorRowActions.AttachTo(_arcRow,
                "hint_editor_inspector-effect_shape-arc", ResetArc, _disposables);
            var heightRow = CreateFloatRow(_loc.Get("field_common_height"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _heightRow = heightRow.row; _heightLabel = heightRow.label; _heightView = heightRow.view;
            _heightHint = InspectorRowActions.AttachTo(_heightRow,
                "hint_editor_inspector-effect_shape-cone-height", ResetHeight, _disposables);
            var vector1Row = CreateVector2Row(_loc.Get("field_common_size"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _vector1Row = vector1Row.row; _vector1Label = vector1Row.label; _vector1View = vector1Row.view;
            _vector1Hint = InspectorRowActions.AttachTo(_vector1Row,
                "hint_editor_inspector-effect_shape-box-size", ResetVector1, _disposables);
            var vector2Row = CreateVector2Row(_loc.Get("field_common_end"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _vector2Row = vector2Row.row; _vector2View = vector2Row.view;
            InspectorRowActions.AttachTo(_vector2Row,
                "hint_editor_inspector-effect_shape-line-end", ResetVector2, _disposables);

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
            InspectorRowActions.Wrap(_spreadTypeDropdown, _spreadPanel,
                "hint_editor_inspector-effect_shape-spread-type", null, _disposables);
            var spreadRow = CreateFloatRow(_loc.Get("field_common_spread"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _spreadPanel, _loc);
            _spreadRow = spreadRow.row; _spreadView = spreadRow.view;
            InspectorRowActions.AttachTo(_spreadRow,
                "hint_editor_inspector-effect_shape-spread", ResetSpread, _disposables);
            var speedRow = CreateFloatRow(_loc.Get("field_common_speed"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _spreadPanel, _loc);
            _speedRow = speedRow.row; _speedView = speedRow.view;
            InspectorRowActions.AttachTo(_speedRow,
                "hint_editor_inspector-effect_shape-spread-speed", ResetSpreadSpeed, _disposables);

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-shape-actions");
            var groupReset = actions?.Q<Button>("effect-shape-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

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
            _value1Label.text = _loc.Get(_currentType switch
            {
                EffectShapeType.Circle => "field_common_radius",
                EffectShapeType.Cone => "field_common_top-radius",
                EffectShapeType.Torus => "field_common_radius-minor",
                _ => "field_common_value-1",
            });
            _value2Label.text = _loc.Get(_currentType switch
            {
                EffectShapeType.Circle => "field_common_thickness",
                EffectShapeType.Cone => "field_common_base-radius",
                EffectShapeType.Torus => "field_common_radius-major",
                _ => "field_common_value-2",
            });
            _heightLabel.text = _loc.Get(_currentType switch
            {
                EffectShapeType.Circle => "field_common_aspect",
                _ => "field_common_height",
            });
            _vector1Label.text = _loc.Get(_currentType == EffectShapeType.Rectangle
                ? "field_common_size"
                : "field_common_start");

            // Four of these rows are REUSED slots - value1 is a circle's radius, a cone's top
            // radius or a torus' minor radius - so the `?` beside them has to say which one it
            // currently is. Repointing the key here keeps the label and the hint from ever
            // describing two different fields, and ResetXxx reads the same switch for the default.
            SetHintKey(_value1Hint, _currentType switch
            {
                EffectShapeType.Circle => "hint_editor_inspector-effect_shape-circle-radius",
                EffectShapeType.Cone => "hint_editor_inspector-effect_shape-cone-top-radius",
                EffectShapeType.Torus => "hint_editor_inspector-effect_shape-torus-radius-minor",
                _ => "hint_editor_inspector-effect_shape-circle-radius",
            });
            SetHintKey(_value2Hint, _currentType switch
            {
                EffectShapeType.Circle => "hint_editor_inspector-effect_shape-circle-thickness",
                EffectShapeType.Cone => "hint_editor_inspector-effect_shape-cone-base-radius",
                EffectShapeType.Torus => "hint_editor_inspector-effect_shape-torus-radius-major",
                _ => "hint_editor_inspector-effect_shape-circle-thickness",
            });
            SetHintKey(_heightHint, _currentType == EffectShapeType.Circle
                ? "hint_editor_inspector-effect_shape-circle-aspect"
                : "hint_editor_inspector-effect_shape-cone-height");
            SetHintKey(_vector1Hint, _currentType == EffectShapeType.Rectangle
                ? "hint_editor_inspector-effect_shape-box-size"
                : "hint_editor_inspector-effect_shape-line-start");
        }

        private static void SetHintKey(HintTooltipButton hint, string key)
        {
            if (hint != null) hint.HintKey = key;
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

            var previousType = _currentType;
            _currentType = _typeChoices.Value.Value;
            SeedSlotsTheNewTypeAdds(previousType);
            UpdateLabels();
            UpdateVisibility();
            Commit();
        }

        // A SLOT THE PREVIOUS TYPE DID NOT USE HOLDS A ZERO, NOT A DEFAULT. The slots are generic
        // (value1 is a circle's radius, a cone's top radius and a torus' minor radius), so a shape
        // that has no radius at all leaves that slot at whatever EffectShapeState's conversion put
        // there, which is 0 - and a fresh EffectData ships as a Point, which uses none of them. So
        // choosing Circle on a new effect produced radius 0, thickness 0, aspect 0 and arc 0: an
        // emitter that draws nothing, with four numbers in the panel that all look deliberate.
        //
        // A slot the previous type DID use keeps what the author typed - Circle to Cone carries the
        // radius over, which is the whole reason the slots are shared in the first place.
        private void SeedSlotsTheNewTypeAdds(EffectShapeType previousType)
        {
            if (ShowValue1(_currentType) && !ShowValue1(previousType)) ResetValue1Value();
            if (ShowValue2(_currentType) && !ShowValue2(previousType)) ResetValue2Value();
            if (ShowArc(_currentType) && !ShowArc(previousType)) ResetArcValue();
            if (ShowHeight(_currentType) && !ShowHeight(previousType)) ResetHeightValue();
            if (ShowVector1(_currentType) && !ShowVector1(previousType)) ResetVector1Value();
            if (ShowVector2(_currentType) && !ShowVector2(previousType)) ResetVector2Value();

            if (ShowSpread(_currentType) && !ShowSpread(previousType))
            {
                ResetSpreadValue();
                ResetSpreadSpeedValue();
            }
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

        // Every reset writes into the cached slot and re-commits the WHOLE group, because that is
        // the only granularity this family has - OpLevelObjectEffectShape carries an IEffectShape,
        // not a field of one. So a field reset and the group reset differ in how much they change,
        // never in how they get there, and both are one undo step by construction.
        //
        // Four of the defaults switch on the current type for the reason UpdateLabels does: the
        // slot is one row and three different fields.

        private void ResetValue1()
        {
            if (!IsBind) return;
            ResetValue1Value();
            Commit();
        }
        private void ResetValue1Value()
        {
            _value1 = DefaultValue1();
            _value1View.Bind(_value1);
        }
        private void ResetValue2()
        {
            if (!IsBind) return;
            ResetValue2Value();
            Commit();
        }
        private void ResetValue2Value()
        {
            _value2 = DefaultValue2();
            _value2View.Bind(_value2);
        }
        private void ResetArc()
        {
            if (!IsBind) return;
            ResetArcValue();
            Commit();
        }
        private void ResetArcValue()
        {
            _arc = DefaultArc();
            _arcView.Bind(_arc);
        }
        private void ResetHeight()
        {
            if (!IsBind) return;
            ResetHeightValue();
            Commit();
        }
        private void ResetHeightValue()
        {
            _height = DefaultHeight();
            _heightView.Bind(_height);
        }
        private void ResetVector1()
        {
            if (!IsBind) return;
            ResetVector1Value();
            Commit();
        }
        private void ResetVector1Value()
        {
            _vector1 = DefaultVector1();
            _vector1View.Bind(_vector1);
        }
        private void ResetVector2()
        {
            if (!IsBind) return;
            ResetVector2Value();
            Commit();
        }
        private void ResetVector2Value()
        {
            _vector2 = DefaultVector2();
            _vector2View.Bind(_vector2);
        }
        private void ResetSpread()
        {
            if (!IsBind) return;
            ResetSpreadValue();
            Commit();
        }
        private void ResetSpreadValue()
        {
            _spreadSpread = DefaultSpread();
            _spreadView.Bind(_spreadSpread);
        }
        private void ResetSpreadSpeed()
        {
            if (!IsBind) return;
            ResetSpreadSpeedValue();
            Commit();
        }
        private void ResetSpreadSpeedValue()
        {
            _spreadSpeed = DefaultSpreadSpeed();
            _speedView.Bind(_spreadSpeed);
        }

        // Both types go back too, which is what makes this the group's reset rather than "all of
        // its fields": EffectRules.Shape.Type_Default and ShapeSpread.Type_Default are as much a
        // part of what the SDK ships as any number below them. They are written FIRST, since four
        // of the defaults below are asked in terms of them.
        private void ResetGroup()
        {
            if (!IsBind) return;

            _currentType = (EffectShapeType)EffectRules.Shape.Type_Default;
            _currentSpreadType = (EffectShapeSpreadType)EffectRules.ShapeSpread.Type_Default;

            _value1 = DefaultValue1();
            _value2 = DefaultValue2();
            _arc = DefaultArc();
            _height = DefaultHeight();
            _vector1 = DefaultVector1();
            _vector2 = DefaultVector2();
            _spreadSpread = DefaultSpread();
            _spreadSpeed = DefaultSpreadSpeed();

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

            Commit();
        }

        // A fresh instance per call rather than a shared static: these are polymorphic Values and
        // the model keeps whichever instance it is handed, so one shared object would put the same
        // reference into every preset the reset reaches.
        private IFloat DefaultValue1() => new FloatValue(_currentType switch
        {
            EffectShapeType.Cone => EffectRules.Shape.ConeTopRadius_Default,
            EffectShapeType.Torus => EffectRules.Shape.TorusRadiusMinor_Default,
            _ => EffectRules.Shape.CircleRadius_Default,
        });
        private IFloat DefaultValue2() => new FloatValue(_currentType switch
        {
            EffectShapeType.Cone => EffectRules.Shape.ConeBaseRadius_Default,
            EffectShapeType.Torus => EffectRules.Shape.TorusRadiusMajor_Default,
            _ => EffectRules.Shape.CircleThickness_Default,
        });
        private static IFloat DefaultArc() => new FloatValue(EffectRules.Shape.Arc_Default);
        private IFloat DefaultHeight() => new FloatValue(_currentType == EffectShapeType.Circle
            ? EffectRules.Shape.CircleAspect_Default
            : EffectRules.Shape.ConeHeight_Default);
        private IVector2 DefaultVector1() => _currentType == EffectShapeType.Rectangle
            ? new Vector2Value(EffectRules.Shape.BoxSize_X_Default, EffectRules.Shape.BoxSize_Y_Default)
            : new Vector2Value(EffectRules.Shape.LineStart_X_Default, EffectRules.Shape.LineStart_Y_Default);
        private static IVector2 DefaultVector2() =>
            new Vector2Value(EffectRules.Shape.LineEnd_X_Default, EffectRules.Shape.LineEnd_Y_Default);
        private static IFloat DefaultSpread() => new FloatValue(EffectRules.ShapeSpread.Spread_Default);
        private static IFloat DefaultSpreadSpeed() => new FloatValue(EffectRules.ShapeSpread.Speed_Default);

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
