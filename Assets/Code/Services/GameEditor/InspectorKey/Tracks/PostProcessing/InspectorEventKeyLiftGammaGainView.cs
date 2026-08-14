using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.PostProcessing;
using BH.Services.GameEditor.Settings;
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

        private int _frame;
        private EaseType _ease;
        private IColor4 _currentLiftColor4;
        private IColor4 _currentGammaColor4;
        private IColor4 _currentGainColor4;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyLiftGammaGainView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker)
        {
            _foldout = root.Q<Foldout>("keyframe-liftgammagain-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _lift = new Toggle("Lift");
            _lift.AddToClassList("toggle1");
            _liftColor = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _gamma = new Toggle("Gamma");
            _gamma.AddToClassList("toggle1");
            _gammaColor = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _gain = new Toggle("Gain");
            _gain.AddToClassList("toggle1");
            _gainColor = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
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

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.LiftGammaGains;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            _currentLiftColor4 = keyframe.LiftColor4;
            _currentGammaColor4 = keyframe.GammaColor4;
            _currentGainColor4 = keyframe.GainColor4;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _lift.SetValueWithoutNotify(keyframe.Lift);
            // PostProcessingEvents is level-global - frame is already global
            _liftColor.SetGlobalFrame(frame);
            _liftColor.Bind(keyframe.LiftColor4);
            _gamma.SetValueWithoutNotify(keyframe.Gamma);
            _gammaColor.SetGlobalFrame(frame);
            _gammaColor.Bind(keyframe.GammaColor4);
            _gain.SetValueWithoutNotify(keyframe.Gain);
            _gainColor.SetGlobalFrame(frame);
            _gainColor.Bind(keyframe.GainColor4);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
            _liftColor.Unbind();
            _gammaColor.Unbind();
            _gainColor.Unbind();
        }

        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute();
        }

        private void OnToggleChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            Execute();
        }
        private void OnLiftColorChanged(IColor4 value)
        {
            _currentLiftColor4 = value;
            if (!IsBind) return;
            Execute();
        }
        private void OnGammaColorChanged(IColor4 value)
        {
            _currentGammaColor4 = value;
            if (!IsBind) return;
            Execute();
        }
        private void OnGainColorChanged(IColor4 value)
        {
            _currentGainColor4 = value;
            if (!IsBind) return;
            Execute();
        }
        private void Execute()
        {
            var keyframe = new LiftGammaGainKey(_lift.value, _currentLiftColor4, _gamma.value, _currentGammaColor4,
                _gain.value, _currentGainColor4, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyLiftGammaGainValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<LiftGammaGainKey> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _liftColor.Dispose();
            _gammaColor.Dispose();
            _gainColor.Dispose();
        }
    }
}
