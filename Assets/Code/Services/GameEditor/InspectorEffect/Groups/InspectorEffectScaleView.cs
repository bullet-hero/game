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
using BH.Services.Shared.Elements;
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
    /// EffectData.Scale group - EffectScaleType dropdown (Value/CurvesOverLife/
    /// CurvesBySpeed/RandomUniform/RandomPerComponent) swaps which generic slot fields are shown,
    /// mirroring EffectScaleState's own Show* mapping. Note scaleA is a reused slot: it means
    /// "Scale" for Value, "Speed Range" for CurvesBySpeed, and "Scale A" for the two Random
    /// variants - see EffectScaleState's own constructor for the same reuse. CurveX/CurveY each
    /// open the shared modal CurveEditorView (Inspector/Contextual/) rather than embedding a
    /// curve editor inline in the foldout. Bound by EffectId (resolved to EffectData via
    /// Level.Resources.Effects) rather than EffectObject - see InspectorEffectView (tab root)
    /// for the Bind/Unbind lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectScaleView : IDisposable
    {
        private static readonly List<string> TypeChoices = new()
        {
            nameof(EffectScaleType.Value), nameof(EffectScaleType.CurvesOverLife), nameof(EffectScaleType.CurvesBySpeed),
            nameof(EffectScaleType.RandomUniform), nameof(EffectScaleType.RandomPerComponent),
        };
        // The offered values, in the order the dropdown lists them - the wrapper reads the
        // selection back BY INDEX into this, never by parsing the (translated) text.
        private static readonly EffectScaleType[] EffectScaleTypeValues = { EffectScaleType.Value, EffectScaleType.CurvesOverLife, EffectScaleType.CurvesBySpeed, EffectScaleType.RandomUniform, EffectScaleType.RandomPerComponent };


        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CurveEditorView _curveEditor;

        private readonly Foldout _foldout;
        private readonly DropdownField _typeDropdown;
        private readonly LocalizedEnumDropdown<EffectScaleType> _typeChoices;

        private readonly VisualElement _curveXRow;
        private readonly Label _curveXSummary;
        private readonly VisualElement _curveYRow;
        private readonly Label _curveYSummary;
        private readonly VisualElement _scaleARow;
        private readonly Label _scaleALabel;
        private readonly Vector2ValueView _scaleAView;
        private readonly VisualElement _scaleBRow;
        private readonly Vector2ValueView _scaleBView;

        private readonly HintTooltipButton _scaleAHint;
        private readonly CompositeDisposable _disposables = new(8);

        private CurveValue _curveX = new();
        private CurveValue _curveY = new();
        private IVector2 _scaleA = new Vector2Value(1f, 1f);
        private IVector2 _scaleB = new Vector2Value(1f, 1f);
        private EffectScaleType _currentType;

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        private readonly ILocalizedText _loc;

        public InspectorEffectScaleView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, CurveEditorView curveEditor,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _loc = loc;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _curveEditor = curveEditor;

            _foldout = root.Q<Foldout>("effect-scale-foldout");

            _typeDropdown = new DropdownField(loc.Get("field_common_type"), new List<string>(TypeChoices), 0);
            _typeChoices = new LocalizedEnumDropdown<EffectScaleType>(_typeDropdown, loc, EffectScaleTypeValues);
            binder.BindLabel(_typeDropdown, "field_common_type");
            _typeDropdown.AddToClassList("dropdown1");
            _typeDropdown.StretchWidth();

            // A spacer rather than a reset: putting the type back to its default DISCARDS the whole
            // sub-object (both curves, a random range), which is the GROUP reset's job and reads as
            // a different action from the field resets beside it.
            InspectorRowActions.Wrap(_typeDropdown, _foldout,
                "hint_editor_inspector-effect_scale-type", null, _disposables);

            var curveXRow = CreateCurveRow(OnCurveXEditClicked, _foldout, _loc);
            _curveXRow = curveXRow.row; _curveXSummary = curveXRow.summary;
            InspectorRowActions.AttachTo(_curveXRow,
                "hint_editor_inspector-effect_scale-curve-x", ResetCurveX, _disposables);
            var curveYRow = CreateCurveRow(OnCurveYEditClicked, _foldout, _loc);
            _curveYRow = curveYRow.row; _curveYSummary = curveYRow.summary;
            InspectorRowActions.AttachTo(_curveYRow,
                "hint_editor_inspector-effect_scale-curve-y", ResetCurveY, _disposables);

            var scaleARow = CreateVector2Row(_loc.Get("field_common_scale"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _scaleARow = scaleARow.row; _scaleALabel = scaleARow.label; _scaleAView = scaleARow.view;
            _scaleAHint = InspectorRowActions.AttachTo(_scaleARow,
                "hint_editor_inspector-effect_scale-a", ResetScaleA, _disposables);
            var scaleBRow = CreateVector2Row(_loc.Get("field_common_scale-b"), settings, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _foldout, _loc);
            _scaleBRow = scaleBRow.row; _scaleBView = scaleBRow.view;
            InspectorRowActions.AttachTo(_scaleBRow,
                "hint_editor_inspector-effect_scale-b", ResetScaleB, _disposables);

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-scale-actions");
            var groupReset = actions?.Q<Button>("effect-scale-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            _typeChoices.Register().AddTo(_disposables);
            _typeDropdown.SubscribeCallbackValue(OnTypeChanged).AddTo(_disposables);
            _scaleAView.ValueChanged.Subscribe(value => { _scaleA = value; Commit(); }).AddTo(_disposables);
            _scaleBView.ValueChanged.Subscribe(value => { _scaleB = value; Commit(); }).AddTo(_disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        // Same 2-child row shape InspectorEffectAngleView's single curve row uses (summary label +
        // Edit button) - an earlier 3-child version (a fixed-width "Curve X"/"Curve Y" Label
        // plus the summary plus the button) squeezed the summary label too narrow on the right
        // panel's default width and clipped its "N key(s)" text; the X/Y distinction is folded
        // into the summary text itself instead (see RefreshCurveSummaries).
        private static (VisualElement row, Label summary) CreateCurveRow(Action onEditClicked,
            VisualElement parent, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
            row.AddToClassList("inspector-fields");
            var summary = new Label { style = { flexGrow = 1 } };
            summary.AddToClassList("text1");
            var edit = new Button(onEditClicked) { text = loc.Get("editor_effect_edit-curve") };
            edit.AddToClassList("btn1");
            row.Add(summary);
            row.Add(edit);
            parent.Add(row);
            return (row, summary);
        }
        private static (VisualElement row, Label label, Vector2ValueView view) CreateVector2Row(string label, EditorSettings settings, float dirtyFieldDelay, VisualElement parent, ILocalizedText loc)
        {
            var row = new VisualElement { style = { flexGrow = 1 } };
            row.AddToClassList("inspector-fields");
            var labelElement = new Label(label);
            labelElement.AddToClassList("text1");
            row.Add(labelElement);
            var view = new Vector2ValueView(settings.Templates.Vector2ValueView, dirtyFieldDelay, loc, ValueRange.Unbounded, "Effect.Scale") { style = { flexGrow = 1 } };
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

            var state = new EffectScaleState(effectData.Scale);
            _currentType = state.type;
            CurvesGroup.ExtractScale(effectData.Scale, out var authoredX, out var authoredY);
            _curveX = authoredX ?? new CurveValue();
            _curveY = authoredY ?? new CurveValue();
            _scaleA = state.scaleA.ToIVector2();
            _scaleB = state.scaleB.ToIVector2();

            _typeChoices.SetValueWithoutNotify(_currentType);
            RefreshCurveSummaries();
            _scaleAView.Bind(_scaleA);
            _scaleBView.Bind(_scaleB);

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
            _scaleAView.Unbind();
            _scaleBView.Unbind();
        }

        private void RefreshCurveSummaries()
        {
            _curveXSummary.text = _loc.Get("editor_effect_curve-x-keys", _curveX.KeyFrames.Count);
            _curveYSummary.text = _loc.Get("editor_effect_curve-y-keys", _curveY.KeyFrames.Count);
        }

        private static bool ShowCurve(EffectScaleType type) => type is EffectScaleType.CurvesOverLife or EffectScaleType.CurvesBySpeed;
        private static bool ShowScaleA(EffectScaleType type) => type is EffectScaleType.Value or EffectScaleType.CurvesBySpeed or EffectScaleType.RandomUniform or EffectScaleType.RandomPerComponent;
        private static bool ShowScaleB(EffectScaleType type) => type is EffectScaleType.RandomUniform or EffectScaleType.RandomPerComponent;

        // The A slot is REUSED - it is the scale under Value and the two Random types, and the
        // speed window under CurvesBySpeed - so its label, its hint and its default all move with
        // the type. All three are written here, in one place, so they cannot disagree about which
        // field the row currently is.
        private void UpdateLabels()
        {
            _scaleALabel.text = _loc.Get(_currentType switch
            {
                EffectScaleType.Value => "field_common_scale",
                EffectScaleType.CurvesBySpeed => "field_common_speed-range",
                _ => "field_common_scale-a",
            });

            if (_scaleAHint != null)
                _scaleAHint.HintKey = _currentType == EffectScaleType.CurvesBySpeed
                    ? "hint_editor_inspector-effect_scale-speed-range"
                    : "hint_editor_inspector-effect_scale-a";
        }
        private void UpdateVisibility()
        {
            _curveXRow.style.display = ShowCurve(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _curveYRow.style.display = ShowCurve(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _scaleARow.style.display = ShowScaleA(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
            _scaleBRow.style.display = ShowScaleB(_currentType) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnTypeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind) return;
            _currentType = _typeChoices.Value.Value;
            UpdateLabels();
            UpdateVisibility();
            Commit();
        }
        private void OnCurveXEditClicked()
        {
            if (!IsBind) return;
            _curveEditor.Open("editor_curve-editor_scale-x", _curveX).Subscribe(value =>
            {
                _curveX = value;
                RefreshCurveSummaries();
                Commit();
            }).AddTo(_disposables);
        }
        private void OnCurveYEditClicked()
        {
            if (!IsBind) return;
            _curveEditor.Open("editor_curve-editor_scale-y", _curveY).Subscribe(value =>
            {
                _curveY = value;
                RefreshCurveSummaries();
                Commit();
            }).AddTo(_disposables);
        }

        private void Commit()
        {
            if (!IsBind) return;

            var state = new EffectScaleState
            {
                type = _currentType,
                scaleA = new Vector2State(_scaleA),
                scaleB = new Vector2State(_scaleB),
            };

            ExecuteOrApply<OpLevelObjectEffectScale>((operation, effectId) => operation.Init(effectId, state.ToIEffectScale(_curveX, _curveY)));
        }

        // Every reset writes into the cached slot and re-commits the WHOLE group, because that is
        // the only granularity this family has - OpLevelObjectEffectScale carries an IEffectScale,
        // not a field of one. So a field reset and the group reset differ in how much they change,
        // never in how they get there, and both are one undo step by construction.

        private void ResetCurveX()
        {
            if (!IsBind) return;
            _curveX = EffectRules.GetCurve_Default();
            RefreshCurveSummaries();
            Commit();
        }
        private void ResetCurveY()
        {
            if (!IsBind) return;
            _curveY = EffectRules.GetCurve_Default();
            RefreshCurveSummaries();
            Commit();
        }
        private void ResetScaleA()
        {
            if (!IsBind) return;
            _scaleA = DefaultScaleA();
            _scaleAView.Bind(_scaleA);
            Commit();
        }
        private void ResetScaleB()
        {
            if (!IsBind) return;
            _scaleB = DefaultScaleB();
            _scaleBView.Bind(_scaleB);
            Commit();
        }

        // The type goes back too, which is what makes this the group's reset rather than "all of
        // its fields": EffectRules.Scale.Type_Default is as much a part of what the SDK ships as
        // any number below it. It is written BEFORE DefaultScaleA is asked, since that answer
        // depends on it.
        private void ResetGroup()
        {
            if (!IsBind) return;

            _currentType = (EffectScaleType)EffectRules.Scale.Type_Default;
            _curveX = EffectRules.GetCurve_Default();
            _curveY = EffectRules.GetCurve_Default();
            _scaleA = DefaultScaleA();
            _scaleB = DefaultScaleB();

            _typeChoices.SetValueWithoutNotify(_currentType);
            _scaleAView.Bind(_scaleA);
            _scaleBView.Bind(_scaleB);
            RefreshCurveSummaries();
            UpdateLabels();
            UpdateVisibility();

            Commit();
        }

        // A fresh instance per call rather than a shared static: these are polymorphic Values and
        // the model keeps whichever instance it is handed, so one shared object would put the same
        // reference into every preset the reset reaches.
        private IVector2 DefaultScaleA() => _currentType == EffectScaleType.CurvesBySpeed
            ? new Vector2Value(EffectRules.Scale.BySpeedRange_X_Default, EffectRules.Scale.BySpeedRange_Y_Default)
            : new Vector2Value(EffectRules.Scale.A_X_Default, EffectRules.Scale.A_Y_Default);
        private static IVector2 DefaultScaleB() =>
            new Vector2Value(EffectRules.Scale.B_X_Default, EffectRules.Scale.B_Y_Default);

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
            _scaleAView.Dispose();
            _scaleBView.Dispose();
        }
    }
}
