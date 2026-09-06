using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.GameEditor.Settings;
using BH.Shared.Localization;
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
        private readonly Color3ValueView _shadowsColor;
        private readonly Toggle _midtones;
        private readonly Color3ValueView _midtonesColor;
        private readonly Toggle _highlights;
        private readonly Color3ValueView _highlightsColor;
        /// <summary> Height of the luminance-split strip, in panel points - URP's own 80. </summary>
        private const float GraphHeight = 80f;

        private readonly ShadowsMidtonesHighlightsCanvas _graph;
        private readonly Vector2ValueView _shadowLimits;
        private readonly Vector2ValueView _highlightLimits;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(10);

        private readonly List<int> _frames = new();
        private readonly List<ShadowsMidtonesHighlightsKey> _keyframes = new();

        private EaseType _ease;
        private IColor3 _currentShadowsColor3;
        private IColor3 _currentMidtonesColor3;
        private IColor3 _currentHighlightsColor3;
        private IVector2 _currentShadowLimits;
        private IVector2 _currentHighlightLimits;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyShadowsMidtonesHighlightsView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-shadowsmidtoneshighlights-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _shadows = new Toggle(loc.Get("field_common_shadows"));
            binder.BindLabel(_shadows, "field_common_shadows");
            _shadows.AddToClassList("toggle1");
            _shadowsColor = new Color3ValueView(settings.Templates.Color3ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _midtones = new Toggle(loc.Get("field_common_midtones"));
            binder.BindLabel(_midtones, "field_common_midtones");
            _midtones.AddToClassList("toggle1");
            _midtonesColor = new Color3ValueView(settings.Templates.Color3ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _highlights = new Toggle(loc.Get("field_common_highlights"));
            binder.BindLabel(_highlights, "field_common_highlights");
            _highlights.AddToClassList("toggle1");
            _highlightsColor = new Color3ValueView(settings.Templates.Color3ValueView, settings.Templates.ColorWheelView, themeRefPicker, loc) { style = { flexGrow = 1 } };
            _shadowLimits = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, loc,
                ValueRange.Of(PostProcessingRules.ShadowsMidtonesHighlights.ShadowLimitMin,
                    PostProcessingRules.ShadowsMidtonesHighlights.ShadowLimitMax),
                "ShadowsMidtonesHighlights.ShadowLimits") { style = { flexGrow = 1 } };
            _highlightLimits = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, loc,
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
            // ABOVE the two limit fields, where URP's own inspector puts it: the strip is what the
            // four numbers under it mean, so it is read first and edited second.
            _graph = new ShadowsMidtonesHighlightsCanvas { style = { height = GraphHeight } };
            _foldout.Add(_graph);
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

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.ShadowsMidtonesHighlightses, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;
            _currentShadowsColor3 = keyframe.ShadowsColor3;
            _currentMidtonesColor3 = keyframe.MidtonesColor3;
            _currentHighlightsColor3 = keyframe.HighlightsColor3;
            _currentShadowLimits = keyframe.ShadowLimits;
            _currentHighlightLimits = keyframe.HighlightLimits;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);
            MixedValueUI.Write(_shadows, !MixedValue.AllEqual(_keyframes, k => k.Shadows), keyframe.Shadows);
            // PostProcessingEvents is level-global - frame is already global
            _shadowsColor.SetGlobalFrame(_frames[0]);
            _shadowsColor.Bind(keyframe.ShadowsColor3);
            _shadowsColor.SetMixed(MixedValue.AllEqual(_keyframes, k => k.ShadowsColor3)
                ? ValueMixedMask.None : ValueMixedMask.All);
            MixedValueUI.Write(_midtones, !MixedValue.AllEqual(_keyframes, k => k.Midtones), keyframe.Midtones);
            _midtonesColor.SetGlobalFrame(_frames[0]);
            _midtonesColor.Bind(keyframe.MidtonesColor3);
            _midtonesColor.SetMixed(MixedValue.AllEqual(_keyframes, k => k.MidtonesColor3)
                ? ValueMixedMask.None : ValueMixedMask.All);
            MixedValueUI.Write(_highlights, !MixedValue.AllEqual(_keyframes, k => k.Highlights), keyframe.Highlights);
            _highlightsColor.SetGlobalFrame(_frames[0]);
            _highlightsColor.Bind(keyframe.HighlightsColor3);
            _highlightsColor.SetMixed(MixedValue.AllEqual(_keyframes, k => k.HighlightsColor3)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _shadowLimits.Bind(keyframe.ShadowLimits);
            _shadowLimits.SetMixed(MixedValue.AllEqual(_keyframes, k => k.ShadowLimits)
                ? ValueMixedMask.None : ValueMixedMask.All);
            _highlightLimits.Bind(keyframe.HighlightLimits);
            _highlightLimits.SetMixed(MixedValue.AllEqual(_keyframes, k => k.HighlightLimits)
                ? ValueMixedMask.None : ValueMixedMask.All);
            PushGraph();
        }

        // THE GRAPH NEEDS FOUR NUMBERS AND THE MODEL DOES NOT ALWAYS HAVE THEM. A limit pair is an
        // IVector2, so it can be a random range rather than a literal - which has no single split to
        // draw - and the selection can disagree. Both are the same answer as everywhere else in this
        // inspector: a dash.
        private void PushGraph()
        {
            var agreed = MixedValue.AllEqual(_keyframes, k => k.ShadowLimits)
                         && MixedValue.AllEqual(_keyframes, k => k.HighlightLimits);

            if (!agreed
                || !(_currentShadowLimits is Vector2Value shadow)
                || !(_currentHighlightLimits is Vector2Value highlight))
            {
                _graph.SetMixed(true);
                return;
            }

            _graph.SetMixed(false);
            _graph.SetLimits(shadow.X, shadow.Y, highlight.X, highlight.Y);

            // A band the keyframes disagree about is drawn as ON: the graph is about the split, and
            // dimming on a disagreement would read as "off" rather than as "it depends".
            _graph.SetBands(
                !MixedValue.AllEqual(_keyframes, k => k.Shadows) || _keyframes[0].Shadows,
                !MixedValue.AllEqual(_keyframes, k => k.Midtones) || _keyframes[0].Midtones,
                !MixedValue.AllEqual(_keyframes, k => k.Highlights) || _keyframes[0].Highlights);
        }

        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
            _shadowsColor.Unbind();
            _midtonesColor.Unbind();
            _highlightsColor.Unbind();
            _shadowLimits.Unbind();
            _highlightLimits.Unbind();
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
        private void OnShadowsColorChanged(IColor3 value)
        {
            if (!IsBind) return;
            _currentShadowsColor3 = value;
            Execute();
        }
        private void OnMidtonesColorChanged(IColor3 value)
        {
            if (!IsBind) return;
            _currentMidtonesColor3 = value;
            Execute();
        }
        private void OnHighlightsColorChanged(IColor3 value)
        {
            if (!IsBind) return;
            _currentHighlightsColor3 = value;
            Execute();
        }
        private void OnShadowLimitsChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentShadowLimits = value;
            PushGraph();
            Execute();
        }
        private void OnHighlightLimitsChanged(IVector2 value)
        {
            if (!IsBind) return;
            _currentHighlightLimits = value;
            PushGraph();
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
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyShadowsMidtonesHighlightsValue>(builder, _frames,
                frame => new ShadowsMidtonesHighlightsKey(_shadows.value, _currentShadowsColor3,
                _midtones.value, _currentMidtonesColor3, _highlights.value, _currentHighlightsColor3,
                _currentShadowLimits, _currentHighlightLimits, _active.value, frame, _ease));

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
