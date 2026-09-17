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
    /// EffectData.Color group - EffectColorType dropdown (Value/GradientOverLife/
    /// GradientBySpeed/RandomUniform/RandomPerComponent/GradientRandom) swaps which generic slot
    /// fields are shown, mirroring EffectColorState's own Show* mapping. Gradient opens the
    /// shared modal GradientEditorView (Inspector/Contextual/) rather than embedding a gradient
    /// editor inline in the foldout. colorA/colorB reuse the existing Color4ValueView (IColor is
    /// already Value/ThemeRef/RandomMinMax polymorphic, same composite as everywhere else). Bound
    /// by EffectId (resolved to EffectData via Level.Resources.Effects) rather than EffectObject
    /// - see InspectorEffectView (tab root) for the Bind/Unbind lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectColorView : IDisposable
    {
        private static readonly List<string> TypeChoices = new()
        {
            nameof(EffectColorType.Value), nameof(EffectColorType.GradientOverLife), nameof(EffectColorType.GradientBySpeed),
            nameof(EffectColorType.RandomUniform), nameof(EffectColorType.RandomPerComponent), nameof(EffectColorType.GradientRandom),
        };
        // The offered values, in the order the dropdown lists them - the wrapper reads the
        // selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly EffectColorType[] EffectColorTypeValues = { EffectColorType.Value, EffectColorType.GradientOverLife, EffectColorType.GradientBySpeed, EffectColorType.RandomUniform, EffectColorType.RandomPerComponent, EffectColorType.GradientRandom };


        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly GradientEditorView _gradientEditor;

        private readonly Foldout _foldout;
        private readonly DropdownField _typeDropdown;
        private readonly LocalizedEnumDropdown<EffectColorType> _typeChoices;

        private readonly VisualElement _gradientRow;
        private readonly Label _gradientSummary;
        private readonly VisualElement _colorARow;
        private readonly Label _colorALabel;
        private readonly Color4ValueView _colorAView;
        private readonly VisualElement _colorBRow;
        private readonly Color4ValueView _colorBView;
        private readonly VisualElement _speedRangeRow;
        private readonly Vector2ValueView _speedRangeView;

        private readonly CompositeDisposable _disposables = new(8);

        private GradientValue _gradient = new();
        private IColor4 _color4A = new Color4Value(1f, 1f, 1f, 1f);
        private IColor4 _color4B = new Color4Value(1f, 1f, 1f, 1f);
        private IVector2 _speedRange = new Vector2Value(0f, 0f);
        private EffectColorType _currentType;

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        private readonly ILocalizedText _loc;

        public InspectorEffectColorView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, GradientEditorView gradientEditor,
            IThemeRefPicker themeRefPicker,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _loc = loc;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _gradientEditor = gradientEditor;

            _foldout = root.Q<Foldout>("effect-color-foldout");

            _typeDropdown = new DropdownField(loc.Get("field_common_type"), new List<string>(TypeChoices), 0);
            _typeChoices = new LocalizedEnumDropdown<EffectColorType>(_typeDropdown, loc, EffectColorTypeValues);
            binder.BindLabel(_typeDropdown, "field_common_type");
            _typeDropdown.AddToClassList("dropdown1");
            _typeDropdown.StretchWidth();

            // A spacer rather than a reset: putting the type back to its default DISCARDS the whole
            // sub-object (a gradient's stops, a random pair), which is the GROUP reset's job and
            // reads as a different action from the field resets beside it.
            InspectorRowActions.Wrap(_typeDropdown, _foldout,
                "hint_editor_inspector-effect_color-type", null, _disposables);

            _gradientRow = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
            _gradientRow.AddToClassList("inspector-fields");
            _gradientSummary = new Label { style = { flexGrow = 1 } };
            _gradientSummary.AddToClassList("text1");
            var gradientEdit = new Button(OnGradientEditClicked) { text = _loc.Get("editor_effect_edit-gradient") };
            gradientEdit.AddToClassList("btn1");
            _gradientRow.Add(_gradientSummary);
            _gradientRow.Add(gradientEdit);
            _foldout.Add(_gradientRow);
            InspectorRowActions.AttachTo(_gradientRow,
                "hint_editor_inspector-effect_color-gradient", ResetGradient, _disposables);

            var colorARow = CreateColorRow(_loc.Get("field_common_color"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, themeRefPicker, _loc);
            _colorARow = colorARow.row; _colorALabel = colorARow.label; _colorAView = colorARow.view;
            InspectorRowActions.AttachTo(_colorARow,
                "hint_editor_inspector-effect_color-a", ResetColorA, _disposables);
            var colorBRow = CreateColorRow(_loc.Get("field_common_color-b"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, themeRefPicker, _loc);
            _colorBRow = colorBRow.row; _colorBView = colorBRow.view;
            InspectorRowActions.AttachTo(_colorBRow,
                "hint_editor_inspector-effect_color-b", ResetColorB, _disposables);
            var speedRangeRow = CreateVector2Row(_loc.Get("field_common_speed-range"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _speedRangeRow = speedRangeRow.row; _speedRangeView = speedRangeRow.view;
            InspectorRowActions.AttachTo(_speedRangeRow,
                "hint_editor_inspector-effect_color-speed-range", ResetSpeedRange, _disposables);

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-color-actions");
            var groupReset = actions?.Q<Button>("effect-color-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            _typeChoices.Register().AddTo(_disposables);
            _typeDropdown.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _colorAView.ValueChanged.Subscribe(value => { _color4A = value; Commit(); }).AddTo(_disposables);
            _colorBView.ValueChanged.Subscribe(value => { _color4B = value; Commit(); }).AddTo(_disposables);
            _speedRangeView.ValueChanged.Subscribe(value => { _speedRange = value; Commit(); }).AddTo(_disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        private static (VisualElement row, Label label, Color4ValueView view) CreateColorRow(string label, EditorSettings settings, float dirtyFieldDelay, VisualElement parent, IThemeRefPicker themeRefPicker, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");
            var labelElement = new Label(label);
            labelElement.AddToClassList("text1");
            row.Add(labelElement);
            var view = new Color4ValueView(settings.Templates.Color4ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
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
            var view = new Vector2ValueView(settings.Templates.Vector2ValueView, dirtyFieldDelay, loc, ValueRange.Unbounded, "Effect.Color") { style = { flexGrow = 1 } };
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

            var state = new EffectColorState(effectData.Color);
            _currentType = state.type;
            _gradient = CurvesGroup.ExtractColor(effectData.Color) ?? new GradientValue();
            _color4A = state.colorA.ToIColor();
            _color4B = state.colorB.ToIColor();
            _speedRange = state.speedRange.ToIVector2();

            _typeChoices.SetValueWithoutNotify(_currentType);
            RefreshGradientSummary();
            // EffectColor is a shared resource (EffectData), not one object's own config - there
            // is no single meaningful "current frame" to preview a ThemeRef color at anymore, so
            // this just previews at the first frame rather than picking one arbitrary referencing
            // object.
            _colorAView.SetGlobalFrame(FrameRules.MinFrame);
            _colorAView.Bind(_color4A);
            _colorBView.SetGlobalFrame(FrameRules.MinFrame);
            _colorBView.Bind(_color4B);
            _speedRangeView.Bind(_speedRange);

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
            _colorAView.Unbind();
            _colorBView.Unbind();
            _speedRangeView.Unbind();
        }

        private void RefreshGradientSummary() => _gradientSummary.text = $"{_gradient.ColorKeys.Count} color, {_gradient.AlphaKeys.Count} alpha";

        private static bool ShowGradient(EffectColorType type) => type is EffectColorType.GradientOverLife or EffectColorType.GradientBySpeed or EffectColorType.GradientRandom;
        private static bool ShowColorA(EffectColorType type) => type is EffectColorType.Value or EffectColorType.RandomUniform or EffectColorType.RandomPerComponent;
        private static bool ShowColorB(EffectColorType type) => type is EffectColorType.RandomUniform or EffectColorType.RandomPerComponent;
        private static bool ShowSpeedRange(EffectColorType type) => type == EffectColorType.GradientBySpeed;

        private void UpdateLabels()
        {
            _colorALabel.text = _loc.Get(_currentType == EffectColorType.Value
                ? "field_common_color"
                : "field_common_color-a");
        }
        private void UpdateVisibility()
        {
            _gradientRow.style.display = ShowGradient(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _colorARow.style.display = ShowColorA(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _colorBRow.style.display = ShowColorB(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _speedRangeRow.style.display = ShowSpeedRange(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            _currentType = _typeChoices.Value.Value;
            UpdateLabels();
            UpdateVisibility();
            Commit();
        }
        private void OnGradientEditClicked()
        {
            if (!IsBind) return;
            _gradientEditor.Open("editor_gradient-editor_color", _gradient).Subscribe(value =>
            {
                _gradient = value;
                RefreshGradientSummary();
                Commit();
            }).AddTo(_disposables);
        }

        private void Commit()
        {
            if (!IsBind) return;

            var state = new EffectColorState
            {
                type = _currentType,
                colorA = new Color4State(_color4A),
                colorB = new Color4State(_color4B),
                speedRange = new Vector2State(_speedRange),
            };

            ExecuteOrApply<OpLevelObjectEffectColor>((operation, effectId) => operation.Init(effectId, state.ToIEffectColor(_gradient)));
        }

        // Every reset writes into the cached slot and re-commits the WHOLE group, because that is
        // the only granularity this family has - OpLevelObjectEffectColor carries an IEffectColor,
        // not a field of one. So a field reset and the group reset differ in how much they change,
        // never in how they get there, and both are one undo step by construction.
        //
        // Unlike Scale, no slot here is shared between types: the speed window has a row of its own
        // and the two colours mean the same thing under every type that shows them, so no default
        // depends on _currentType.

        private void ResetGradient()
        {
            if (!IsBind) return;
            _gradient = EffectRules.GetGradient_Default();
            RefreshGradientSummary();
            Commit();
        }
        private void ResetColorA()
        {
            if (!IsBind) return;
            _color4A = DefaultColorA();
            _colorAView.Bind(_color4A);
            Commit();
        }
        private void ResetColorB()
        {
            if (!IsBind) return;
            _color4B = DefaultColorB();
            _colorBView.Bind(_color4B);
            Commit();
        }
        private void ResetSpeedRange()
        {
            if (!IsBind) return;
            _speedRange = DefaultSpeedRange();
            _speedRangeView.Bind(_speedRange);
            Commit();
        }

        // The type goes back too, which is what makes this the group's reset rather than "all of
        // its fields": EffectRules.Color.Type_Default is as much a part of what the SDK ships as
        // any number below it.
        private void ResetGroup()
        {
            if (!IsBind) return;

            _currentType = (EffectColorType)EffectRules.Color.Type_Default;
            _gradient = EffectRules.GetGradient_Default();
            _color4A = DefaultColorA();
            _color4B = DefaultColorB();
            _speedRange = DefaultSpeedRange();

            _typeChoices.SetValueWithoutNotify(_currentType);
            _colorAView.Bind(_color4A);
            _colorBView.Bind(_color4B);
            _speedRangeView.Bind(_speedRange);
            RefreshGradientSummary();
            UpdateLabels();
            UpdateVisibility();

            Commit();
        }

        // A fresh instance per call rather than a shared static: these are polymorphic Values and
        // the model keeps whichever instance it is handed, so one shared object would put the same
        // reference into every preset the reset reaches.
        private static IColor4 DefaultColorA() => new Color4Value(
            EffectRules.Color.A_R_Default, EffectRules.Color.A_G_Default,
            EffectRules.Color.A_B_Default, EffectRules.Color.A_A_Default);
        private static IColor4 DefaultColorB() => new Color4Value(
            EffectRules.Color.B_R_Default, EffectRules.Color.B_G_Default,
            EffectRules.Color.B_B_Default, EffectRules.Color.B_A_Default);
        private static IVector2 DefaultSpeedRange() =>
            new Vector2Value(EffectRules.Color.BySpeedRange_X_Default, EffectRules.Color.BySpeedRange_Y_Default);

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
            _colorAView.Dispose();
            _colorBView.Dispose();
            _speedRangeView.Dispose();
        }
    }
}
