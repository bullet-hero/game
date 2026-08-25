using BH.GameEditor.Composites.Fields;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.PostProcessing;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing
{
    public class InspectorEventKeyLiftGammaGainView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly Toggle _lift;
        private readonly Color4ValueView _liftColor;
        private readonly Toggle _gamma;
        private readonly Color4ValueView _gammaColor;
        private readonly Toggle _gain;
        private readonly Color4ValueView _gainColor;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly List<int> _frames = new();
        private readonly List<LiftGammaGainKey> _keyframes = new();

        private EaseType _ease;
        private IColor4 _currentLiftColor4;
        private IColor4 _currentGammaColor4;
        private IColor4 _currentGainColor4;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyLiftGammaGainView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-liftgammagain-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _lift = new Toggle(loc.Get("field_common_lift"));
            binder.BindLabel(_lift, "field_common_lift");
            _lift.AddToClassList("toggle1");
            _liftColor = new Color4ValueView(settings.Templates.Color4ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _gamma = new Toggle(loc.Get("field_common_gamma"));
            binder.BindLabel(_gamma, "field_common_gamma");
            _gamma.AddToClassList("toggle1");
            _gammaColor = new Color4ValueView(settings.Templates.Color4ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _gain = new Toggle(loc.Get("field_common_gain"));
            binder.BindLabel(_gain, "field_common_gain");
            _gain.AddToClassList("toggle1");
            _gainColor = new Color4ValueView(settings.Templates.Color4ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _foldout.Add(_active);
            _foldout.Add(_lift);
            _foldout.Add(_liftColor);
            _foldout.Add(_gamma);
            _foldout.Add(_gammaColor);
            _foldout.Add(_gain);
            _foldout.Add(_gainColor);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _active.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _lift.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _gamma.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _gain.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _liftColor.ValueChanged.Subscribe(OnLiftColorChanged).AddTo(_disposables);
            _gammaColor.ValueChanged.Subscribe(OnGammaColorChanged).AddTo(_disposables);
            _gainColor.ValueChanged.Subscribe(OnGainColorChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.LiftGammaGains, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;
            _currentLiftColor4 = keyframe.LiftColor4;
            _currentGammaColor4 = keyframe.GammaColor4;
            _currentGainColor4 = keyframe.GainColor4;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            MixedValueUI.Write(_lift, !MixedValue.AllEqual(_keyframes, k => k.Lift), keyframe.Lift);
            // PostProcessingEvents is level-global - frame is already global
            _liftColor.SetGlobalFrame(_frames[0]);
            _liftColor.Bind(keyframe.LiftColor4);
            _liftColor.SetMixed(MixedValue.AllEqual(_keyframes, k => k.LiftColor4)
                ? ValueMixedMask.None : ValueMixedMask.All);
            MixedValueUI.Write(_gamma, !MixedValue.AllEqual(_keyframes, k => k.Gamma), keyframe.Gamma);
            _gammaColor.SetGlobalFrame(_frames[0]);
            _gammaColor.Bind(keyframe.GammaColor4);
            _gammaColor.SetMixed(MixedValue.AllEqual(_keyframes, k => k.GammaColor4)
                ? ValueMixedMask.None : ValueMixedMask.All);
            MixedValueUI.Write(_gain, !MixedValue.AllEqual(_keyframes, k => k.Gain), keyframe.Gain);
            _gainColor.SetGlobalFrame(_frames[0]);
            _gainColor.Bind(keyframe.GainColor4);
            _gainColor.SetMixed(MixedValue.AllEqual(_keyframes, k => k.GainColor4)
                ? ValueMixedMask.None : ValueMixedMask.All);
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
            _liftColor.Unbind();
            _gammaColor.Unbind();
            _gainColor.Unbind();
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnToggleChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            Execute();
        }
        private void OnLiftColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentLiftColor4 = value;
            Execute();
        }
        private void OnGammaColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentGammaColor4 = value;
            Execute();
        }
        private void OnGainColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentGainColor4 = value;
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
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyLiftGammaGainValue>(builder, _frames,
                frame => new LiftGammaGainKey(_lift.value, _currentLiftColor4, _gamma.value, _currentGammaColor4,
                _gain.value, _currentGainColor4, _active.value, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
            _liftColor.Dispose();
            _gammaColor.Dispose();
            _gainColor.Dispose();
        }
    }
}
