using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing
{
    public class InspectorEventKeyVignetteView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly Color3ValueView _color;
        private readonly Vector2ValueView _center;
        private readonly BoundedFieldRow _intensity;
        private readonly BoundedFieldRow _smoothness;
        private readonly Toggle _rounded;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly List<int> _frames = new();
        private readonly List<VignetteKey> _keyframes = new();

        private EaseType _ease;
        private IColor3 _currentColor3;
        private IVector2 _currentCenter;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyVignetteView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-vignette-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _color = new Color3ValueView(settings.Templates.Color3ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _center = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, loc, ValueRange.Of(PostProcessingRules.Vignette.CenterMin, PostProcessingRules.Vignette.CenterMax), "Vignette.Center") { style = { flexGrow = 1 } };
            _intensity = new BoundedFieldRow(loc.Get("field_common_intensity"),
                ValueRange.Of(PostProcessingRules.Vignette.IntensityMin, PostProcessingRules.Vignette.IntensityMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "Vignette.Intensity");
            binder.Bind(_intensity, "field_common_intensity", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _smoothness = new BoundedFieldRow(loc.Get("field_common_smoothness"),
                ValueRange.Of(PostProcessingRules.Vignette.SmoothnessMin, PostProcessingRules.Vignette.SmoothnessMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "Vignette.Smoothness");
            binder.Bind(_smoothness, "field_common_smoothness", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _rounded = new Toggle(loc.Get("field_common_rounded"));
            binder.BindLabel(_rounded, "field_common_rounded");
            _rounded.AddToClassList("toggle1");
            _foldout.Add(_active);
            _foldout.Add(_color);
            _foldout.Add(_center);
            _foldout.Add(_intensity);
            _foldout.Add(_smoothness);
            _foldout.Add(_rounded);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _intensity.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _smoothness.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _rounded.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _color.ValueChanged.Subscribe(OnColorChanged).AddTo(_disposables);
            _center.ValueChanged.Subscribe(OnCenterChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.Vignettes, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;
            _currentColor3 = keyframe.Color3;
            _currentCenter = keyframe.Center;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            _color.SetGlobalFrame(_frames[0]); // PostProcessingEvents is level-global - frame is already global
            _color.Bind(keyframe.Color3);
            _color.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Color3)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _center.Bind(keyframe.Center);
            _center.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Center)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _intensity.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Intensity));
            _smoothness.SetValueWithoutNotify(keyframe.Smoothness);
            _smoothness.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Smoothness));
            MixedValueUI.Write(_rounded, !MixedValue.AllEqual(_keyframes, k => k.Rounded), keyframe.Rounded);
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
            _color.Unbind();
            _center.Unbind();
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            Execute();
        }
        private void OnColorChanged(IColor3 value)
        {
            if (!IsBind) return;
            _currentColor3 = value;
            Execute();
        }
        private void OnCenterChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentCenter = value;
            Execute();
        }
        private void OnFieldChanged(float value)
        {
            if (!IsBind) return;
            Execute();
        }
        private void Execute()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound frame, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's frame.
        private void AddEdits(GroupBuilder builder)
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyVignetteValue>(builder, _frames,
                frame => new VignetteKey(_currentColor3, _currentCenter, _intensity.Value, _smoothness.Value,
                _rounded.value, _active.value, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
            _intensity.Dispose();
            _smoothness.Dispose();
            _color.Dispose();
            _center.Dispose();
        }
    }
}
