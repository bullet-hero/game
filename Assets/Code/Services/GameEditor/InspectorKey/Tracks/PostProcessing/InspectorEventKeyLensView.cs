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
    public class InspectorEventKeyLensView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _intensity;
        private readonly Vector2ValueView _multiplier;
        private readonly Vector2ValueView _center;
        private readonly BoundedFieldRow _scale;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly List<int> _frames = new();
        private readonly List<LensDistortionKey> _keyframes = new();

        private EaseType _ease;
        private IVector2 _currentMultiplier;
        private IVector2 _currentCenter;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyLensView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-lens-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _intensity = new BoundedFieldRow(loc.Get("field_common_intensity"),
                ValueRange.Of(PostProcessingRules.LensDistortion.IntensityMin,
                    PostProcessingRules.LensDistortion.IntensityMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "LensDistortion.Intensity");
            binder.Bind(_intensity, "field_common_intensity", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _multiplier = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, loc,
                ValueRange.Of(PostProcessingRules.LensDistortion.MultiplierMin,
                    PostProcessingRules.LensDistortion.MultiplierMax), "LensDistortion.Multiplier") { style = { flexGrow = 1 } };
            _center = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, loc,
                ValueRange.Of(PostProcessingRules.LensDistortion.CenterMin,
                    PostProcessingRules.LensDistortion.CenterMax), "LensDistortion.Center") { style = { flexGrow = 1 } };
            _scale = new BoundedFieldRow(loc.Get("field_common_scale"),
                ValueRange.Of(PostProcessingRules.LensDistortion.ScaleMin, PostProcessingRules.LensDistortion.ScaleMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "LensDistortion.Scale");
            binder.Bind(_scale, "field_common_scale", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _foldout.Add(_active);
            _foldout.Add(_intensity);
            _foldout.Add(_multiplier);
            _foldout.Add(_center);
            _foldout.Add(_scale);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _intensity.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _scale.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
            _multiplier.ValueChanged.Subscribe(OnMultiplierChanged).AddTo(_disposables);
            _center.ValueChanged.Subscribe(OnCenterChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.Lenses, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;
            _currentMultiplier = keyframe.Multiplier;
            _currentCenter = keyframe.Center;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _intensity.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Intensity));
            _multiplier.Bind(keyframe.Multiplier);
            _multiplier.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Multiplier)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _center.Bind(keyframe.Center);
            _center.SetMixed(MixedValue.AllEqual(_keyframes, k => k.Center)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _scale.SetValueWithoutNotify(keyframe.Scale);
            _scale.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Scale));
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
            _multiplier.Unbind();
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
        private void OnMultiplierChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentMultiplier = value;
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
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyLensValue>(builder, _frames,
                frame => new LensDistortionKey(_intensity.Value, _currentMultiplier, _currentCenter, _scale.Value, _active.value, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
            _intensity.Dispose();
            _scale.Dispose();
            _multiplier.Dispose();
            _center.Dispose();
        }
    }
}
