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
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing
{
    public class InspectorEventKeyShadowsMidtonesHighlightsView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly Toggle _shadows;
        private readonly Color4ValueView _shadowsColor;
        private readonly Toggle _midtones;
        private readonly Color4ValueView _midtonesColor;
        private readonly Toggle _highlights;
        private readonly Color4ValueView _highlightsColor;
        private readonly Vector2ValueView _shadowLimits;
        private readonly Vector2ValueView _highlightLimits;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(10);

        private int _frame;
        private EaseType _ease;
        private IColor4 _currentShadowsColor4;
        private IColor4 _currentMidtonesColor4;
        private IColor4 _currentHighlightsColor4;
        private IVector2 _currentShadowLimits;
        private IVector2 _currentHighlightLimits;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyShadowsMidtonesHighlightsView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker)
        {
            _foldout = root.Q<Foldout>("keyframe-shadowsmidtoneshighlights-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle("Active");
            _active.AddToClassList("toggle1");
            _shadows = new Toggle("Shadows");
            _shadows.AddToClassList("toggle1");
            _shadowsColor = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _midtones = new Toggle("Midtones");
            _midtones.AddToClassList("toggle1");
            _midtonesColor = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _highlights = new Toggle("Highlights");
            _highlights.AddToClassList("toggle1");
            _highlightsColor = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker) { style = { flexGrow = 1 } };
            _shadowLimits = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay,
                ValueRange.Of(PostProcessingRules.ShadowsMidtonesHighlights.ShadowLimitMin,
                    PostProcessingRules.ShadowsMidtonesHighlights.ShadowLimitMax),
                "ShadowsMidtonesHighlights.ShadowLimits") { style = { flexGrow = 1 } };
            _highlightLimits = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay,
                ValueRange.Of(PostProcessingRules.ShadowsMidtonesHighlights.HighlightLimitMin,
                    PostProcessingRules.ShadowsMidtonesHighlights.HighlightLimitMax),
                "ShadowsMidtonesHighlights.HighlightLimits") { style = { flexGrow = 1 } };
            _foldout.Add(_active);
            _foldout.Add(_shadows);
            _foldout.Add(_shadowsColor);
            _foldout.Add(_midtones);
            _foldout.Add(_midtonesColor);
            _foldout.Add(_highlights);
            _foldout.Add(_highlightsColor);
            _foldout.Add(_shadowLimits);
            _foldout.Add(_highlightLimits);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _active.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _shadows.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _midtones.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _highlights.SubscribeCallbackValue(OnToggleChanged).AddTo(_disposables);
            _shadowsColor.ValueChanged.Subscribe(OnShadowsColorChanged).AddTo(_disposables);
            _midtonesColor.ValueChanged.Subscribe(OnMidtonesColorChanged).AddTo(_disposables);
            _highlightsColor.ValueChanged.Subscribe(OnHighlightsColorChanged).AddTo(_disposables);
            _shadowLimits.ValueChanged.Subscribe(OnShadowLimitsChanged).AddTo(_disposables);
            _highlightLimits.ValueChanged.Subscribe(OnHighlightLimitsChanged).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.PostProcessingEvents.ShadowsMidtonesHighlightses;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            _currentShadowsColor4 = keyframe.ShadowsColor4;
            _currentMidtonesColor4 = keyframe.MidtonesColor4;
            _currentHighlightsColor4 = keyframe.HighlightsColor4;
            _currentShadowLimits = keyframe.ShadowLimits;
            _currentHighlightLimits = keyframe.HighlightLimits;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _active.SetValueWithoutNotify(keyframe.Active);
            _shadows.SetValueWithoutNotify(keyframe.Shadows);
            // PostProcessingEvents is level-global - frame is already global
            _shadowsColor.SetGlobalFrame(frame);
            _shadowsColor.Bind(keyframe.ShadowsColor4);
            _midtones.SetValueWithoutNotify(keyframe.Midtones);
            _midtonesColor.SetGlobalFrame(frame);
            _midtonesColor.Bind(keyframe.MidtonesColor4);
            _highlights.SetValueWithoutNotify(keyframe.Highlights);
            _highlightsColor.SetGlobalFrame(frame);
            _highlightsColor.Bind(keyframe.HighlightsColor4);
            _shadowLimits.Bind(keyframe.ShadowLimits);
            _highlightLimits.Bind(keyframe.HighlightLimits);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
            _shadowsColor.Unbind();
            _midtonesColor.Unbind();
            _highlightsColor.Unbind();
            _shadowLimits.Unbind();
            _highlightLimits.Unbind();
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
        private void OnShadowsColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentShadowsColor4 = value;
            Execute();
        }
        private void OnMidtonesColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentMidtonesColor4 = value;
            Execute();
        }
        private void OnHighlightsColorChanged(IColor4 value)
        {
            if (!IsBind) return;
            _currentHighlightsColor4 = value;
            Execute();
        }
        private void OnShadowLimitsChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentShadowLimits = value;
            Execute();
        }
        private void OnHighlightLimitsChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentHighlightLimits = value;
            Execute();
        }
        private void Execute()
        {
            var keyframe = new ShadowsMidtonesHighlightsKey(_shadows.value, _currentShadowsColor4,
                _midtones.value, _currentMidtonesColor4, _highlights.value, _currentHighlightsColor4,
                _currentShadowLimits, _currentHighlightLimits, _active.value, _frame, _ease);
            var operation = _operationPool.Get<OpPostKeyShadowsMidtonesHighlightsValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<ShadowsMidtonesHighlightsKey> list, int frame)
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
            _shadowsColor.Dispose();
            _midtonesColor.Dispose();
            _highlightsColor.Dispose();
            _shadowLimits.Dispose();
            _highlightLimits.Dispose();
        }
    }
}
