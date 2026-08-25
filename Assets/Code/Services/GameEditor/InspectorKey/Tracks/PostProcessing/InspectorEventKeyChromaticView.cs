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
    /// <summary>
    /// Hand-rolled leaf for the PostProcessingEvents.Chromatics track - ChromaticAberrationKey's
    /// payload (Active + Intensity) isn't a single polymorphic Value, so this doesn't fit
    /// InspectorEventKeyValueTrackView&lt;,,&gt; (same reasoning as InspectorKeyColorView/UVView for
    /// the object-domain hierarchy).
    /// </summary>
    public class InspectorEventKeyChromaticView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly BoundedFieldRow _intensity;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(4);

        private readonly List<int> _frames = new();
        private readonly List<ChromaticAberrationKey> _keyframes = new();

        private EaseType _ease;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyChromaticView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-chromatic-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _intensity = new BoundedFieldRow(loc.Get("field_common_intensity"),
                ValueRange.Of(PostProcessingRules.ChromaticAberration.IntensityMin,
                    PostProcessingRules.ChromaticAberration.IntensityMax),
                settings.Inspector.MaxSliderSpan, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, "ChromaticAberration.Intensity");
            binder.Bind(_intensity, "field_common_intensity", static (element, text) => ((BoundedFieldRow)element).SetLabel(text));
            _foldout.Add(_active);
            _foldout.Add(_intensity);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _intensity.ValueChanged.Subscribe(OnFieldChanged).AddTo(_disposables);
            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.Chromatics, frames, _frames, _keyframes);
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
            _intensity.SetValueWithoutNotify(keyframe.Intensity);
            _intensity.SetMixed(!MixedValue.AllEqual(_keyframes, k => k.Intensity));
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
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyChromaticValue>(builder, _frames,
                frame => new ChromaticAberrationKey(_intensity.Value, _active.value, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
            _intensity.Dispose();
        }
    }
}
