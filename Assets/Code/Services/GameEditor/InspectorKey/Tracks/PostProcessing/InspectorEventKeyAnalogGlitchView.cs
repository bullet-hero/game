using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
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
    public class InspectorEventKeyAnalogGlitchView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _scanLineJitter;
        private readonly BoundedFieldRow _verticalJump;
        private readonly BoundedFieldRow _horizontalShake;
        private readonly BoundedFieldRow _colorDrift;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(6);

        private readonly List<int> _frames = new();
        private readonly List<AnalogGlitchKey> _keyframes = new();

        private EaseType _ease;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyAnalogGlitchView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-analogglitch-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _scanLineJitter = new BoundedFieldRow(loc.Get("field_common_scan-line-jitter"),
                ValueRange.Of(PostProcessingRules.AnalogGlitch.ScanLineJitterMin,
                    PostProcessingRules.AnalogGlitch.ScanLineJitterMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "AnalogGlitch.ScanLineJitter");
            binder.Bind(_scanLineJitter, "field_common_scan-line-jitter", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _verticalJump = new BoundedFieldRow(loc.Get("field_common_vertical-jump"),
                ValueRange.Of(PostProcessingRules.AnalogGlitch.VerticalJumpMin,
                    PostProcessingRules.AnalogGlitch.VerticalJumpMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "AnalogGlitch.VerticalJump");
            binder.Bind(_verticalJump, "field_common_vertical-jump", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _horizontalShake = new BoundedFieldRow(loc.Get("field_common_horizontal-shake"),
                ValueRange.Of(PostProcessingRules.AnalogGlitch.HorizontalShakeMin,
                    PostProcessingRules.AnalogGlitch.HorizontalShakeMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "AnalogGlitch.HorizontalShake");
            binder.Bind(_horizontalShake, "field_common_horizontal-shake", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _colorDrift = new BoundedFieldRow(loc.Get("field_common_color-drift"),
                ValueRange.Of(PostProcessingRules.AnalogGlitch.ColorDriftMin,
                    PostProcessingRules.AnalogGlitch.ColorDriftMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "AnalogGlitch.ColorDrift");
            binder.Bind(_colorDrift, "field_common_color-drift", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _foldout.Add(_active);
            _foldout.Add(_scanLineJitter);
            _foldout.Add(_verticalJump);
            _foldout.Add(_horizontalShake);
            _foldout.Add(_colorDrift);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _scanLineJitter.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _verticalJump.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _horizontalShake.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _colorDrift.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.AnalogGlitches, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            _scanLineJitter.SetValueWithoutNotify(keyframe.ScanLineJitter);
            _scanLineJitter.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.ScanLineJitter));
            _verticalJump.SetValueWithoutNotify(keyframe.VerticalJump);
            _verticalJump.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.VerticalJump));
            _horizontalShake.SetValueWithoutNotify(keyframe.HorizontalShake);
            _horizontalShake.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.HorizontalShake));
            _colorDrift.SetValueWithoutNotify(keyframe.ColorDrift);
            _colorDrift.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.ColorDrift));
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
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
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyAnalogGlitchValue>(builder, _frames,
                frame => new AnalogGlitchKey(_scanLineJitter.Value, _verticalJump.Value,
                _horizontalShake.Value, _colorDrift.Value, _active.value, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
            _scanLineJitter.Dispose();
            _verticalJump.Dispose();
            _horizontalShake.Dispose();
            _colorDrift.Dispose();
        }
    }
}
