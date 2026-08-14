using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorAudio.Groups;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorAudio
{
    /// <summary>
    /// Root of the audio track editor (inspector-audio-tab) - same Bind/Unbind-on-selection-change
    /// shape as InspectorEffectView, driven by AudioSelectionService instead of SelectionService
    /// (no ObjectType routing needed - every AudioId is a LevelTrack, there's only one shape).
    /// Effect groups (Lowpass..ParamEQ) live as child Foldouts in this SAME tab per the brief
    /// ("РёРјРїР»РµРјРµРЅС‚РёСЂРѕРІР°С‚СЊ РІ СЌС‚РѕРј Р¶Рµ РѕРєРЅРµ") - unlike EffectObject, which got its own separate tab.
    /// Volumes/StereoPans (LevelTrackEffects' own keyframed List&lt;FloatKey&gt; fields) are
    /// intentionally NOT editable here - they're animated tracks, not a single current value, and
    /// belong to a future timeline-based keyframe editor, not this Inspector.
    /// </summary>
    public class InspectorAudioView : View
    {
        private readonly GameData _gameData;
        private readonly AudioSelectionService _selection;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly RegistryManager _registryManager;
        private readonly AudioSelectorView _audioSelector;
        private readonly EditorAudioService _editorAudio;
        private readonly EditorSettings _editorSettings;
        private readonly FrameSpanContextService _spanContext;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly Label _briefInfo;
        private readonly Button _delete;
        private readonly TextField _name;
        private readonly FrameSpanView _span;
        private readonly Button _spanFit;
        private static readonly ValueRange OffsetTimeRange =
            ValueRange.Of(AudioRules.MinOffsetTime, AudioRules.MaxOffsetTime, 0f, "s");
        private static readonly ValueRange AudioLayerRange =
            ValueRange.Of(AudioRules.MinAudioLayer, AudioRules.MaxAudioLayer);

        private readonly FloatField _offsetTime;
        private readonly Slider _speed;
        private readonly IntegerField _layer;
        private readonly Button _audioId;
        private readonly Button _previewPlay;
        private readonly Toggle _effectsActive;

        private readonly InspectorAudioLowpassView _lowpassView;
        private readonly InspectorAudioHighpassView _highpassView;
        private readonly InspectorAudioEchoView _echoView;
        private readonly InspectorAudioReverbView _reverbView;
        private readonly InspectorAudioChorusView _chorusView;
        private readonly InspectorAudioPitchShifterView _pitchShifterView;
        private readonly InspectorAudioDistortionView _distortionView;
        private readonly InspectorAudioFlangeView _flangeView;
        private readonly InspectorAudioCompressorView _compressorView;
        private readonly InspectorAudioNormalizeView _normalizeView;
        private readonly InspectorAudioParamEQView _paramEQView;

        private readonly AsyncRunner<ChangeEvent<string>> _nameRunner;
        private readonly AsyncRunner<ChangeEvent<float>> _offsetTimeRunner;
        private readonly AsyncRunner<ChangeEvent<float>> _speedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerRunner;

        private readonly CompositeDisposable _disposables = new(16);

        // AudioSource currently playing the bound track's own resource, if the preview button was
        // used - stopped on Unbind (same "leaving always resets progress" policy AudioSelectorView/
        // LevelAudiosView use for their own previews).
        private AudioSource _previewSource;

        private AudioId _boundAudioId = AudioId.Null;
        private bool IsBound => _boundAudioId.IsValid();

        public InspectorAudioView(GameData gameData, AudioSelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings editorSettings, RegistryManager registryManager,
            AudioSelectorView audioSelector, EditorAudioService editorAudio,
            FrameSpanContextService spanContext, VisualElement root) : base(root)
        {
            _spanContext = spanContext;
            _gameData = gameData;
            _selection = selection;
            _editor = editor;
            _operationPool = operationPool;
            _registryManager = registryManager;
            _audioSelector = audioSelector;
            _editorAudio = editorAudio;
            _editorSettings = editorSettings;

            _core = root.Q<VisualElement>("audio-core");
            _core.style.display = DisplayStyle.None; // hidden until Bind() - nothing selected yet
            _placeholder = root.Q<VisualElement>("audio-placeholder");
            _placeholder.style.display = DisplayStyle.Flex;
            _briefInfo = root.Q<Label>("brief-info");
            _delete = root.Q<Button>("inspector-delete");
            _name = root.Q<TextField>("inspector-audio-name");
            _span = new FrameSpanView(editorSettings.FrameSpanViewTemplate, editorSettings.DirtyFieldDelay);
            root.Q<VisualElement>("inspector-audio-span")?.Add(_span);
            _spanFit = root.Q<Button>("inspector-audio-span-fit");
            // Both come from EditorScreen.uxml, so the bound is applied on commit and shown on
            // hover rather than as a BoundedFieldRow - see InspectorRectView's Layer.
            _offsetTime = root.Q<FloatField>("inspector-offset-time");
            ValueFieldClamp.SetRangeTooltip(_offsetTime, OffsetTimeRange);
            _speed = root.Q<Slider>("inspector-audio-speed");
            _layer = root.Q<IntegerField>("inspector-layer");
            ValueFieldClamp.SetRangeTooltip(_layer, AudioLayerRange);
            _audioId = root.Q<Button>("inspector-audio-id");
            _previewPlay = root.Q<Button>("inspector-audio-preview-play");
            _effectsActive = root.Q<Toggle>("inspector-audio-effects-active");

            _name.isDelayed = true;
            _offsetTime.isDelayed = true;
            _layer.isDelayed = true;

            _speed.lowValue = AudioRules.MinSpeed;
            _speed.highValue = AudioRules.MaxSpeed;

            _nameRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged, editorSettings.DirtyFieldDelay);
            _offsetTimeRunner = new AsyncRunner<ChangeEvent<float>>(OnOffsetTimeChanged, editorSettings.DirtyFieldDelay);
            _speedRunner = new AsyncRunner<ChangeEvent<float>>(OnSpeedChanged, editorSettings.DirtyFieldDelay);
            _layerRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged, editorSettings.DirtyFieldDelay);

            _lowpassView = new InspectorAudioLowpassView(root, editorSettings, editor, operationPool, gameData);
            _highpassView = new InspectorAudioHighpassView(root, editorSettings, editor, operationPool, gameData);
            _echoView = new InspectorAudioEchoView(root, editorSettings, editor, operationPool, gameData);
            _reverbView = new InspectorAudioReverbView(root, editorSettings, editor, operationPool, gameData);
            _chorusView = new InspectorAudioChorusView(root, editorSettings, editor, operationPool, gameData);
            _pitchShifterView = new InspectorAudioPitchShifterView(root, editorSettings, editor, operationPool, gameData);
            _distortionView = new InspectorAudioDistortionView(root, editorSettings, editor, operationPool, gameData);
            _flangeView = new InspectorAudioFlangeView(root, editorSettings, editor, operationPool, gameData);
            _compressorView = new InspectorAudioCompressorView(root, editorSettings, editor, operationPool, gameData);
            _normalizeView = new InspectorAudioNormalizeView(root, editorSettings, editor, operationPool, gameData);
            _paramEQView = new InspectorAudioParamEQView(root, editorSettings, editor, operationPool, gameData);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _selection.OnAdd.Subscribe(OnSelectionAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnSelectionRemove).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
            _editorAudio.Finished.Subscribe(OnAudioFinished).AddTo(_disposables);

            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(_disposables);
            _name.SubscribeCallbackValue(_nameRunner.CallAsync).AddTo(_disposables);
            _span.ValueChanged.Subscribe(OnSpanChanged).AddTo(_disposables);
            _spanFit.SubscribeCallback<ClickEvent>(OnSpanFitClicked).AddTo(_disposables);
            _offsetTime.SubscribeCallbackValue(_offsetTimeRunner.CallAsync).AddTo(_disposables);
            _speed.SubscribeCallbackValue(_speedRunner.CallAsync).AddTo(_disposables);
            _layer.SubscribeCallbackValue(_layerRunner.CallAsync).AddTo(_disposables);
            _audioId.SubscribeCallback<ClickEvent>(OnAudioIdClicked).AddTo(_disposables);
            _previewPlay.SubscribeCallback<ClickEvent>(OnPreviewPlayClicked).AddTo(_disposables);
            _effectsActive.SubscribeCallbackValue<bool>(OnEffectsActiveChanged).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();

            _lowpassView.Dispose();
            _highpassView.Dispose();
            _echoView.Dispose();
            _reverbView.Dispose();
            _chorusView.Dispose();
            _pitchShifterView.Dispose();
            _distortionView.Dispose();
            _flangeView.Dispose();
            _compressorView.Dispose();
            _normalizeView.Dispose();
            _paramEQView.Dispose();
        }

        // ==================== Bind / Unbind ====================

        private void OnSelectionAdd(AudioId audioId)
        {
            if (_gameData.Level == null) return;
            var track = FindTrack(audioId);
            if (track == null) return;

            UnbindCurrent();
            _boundAudioId = audioId;

            _core.style.display = DisplayStyle.Flex;
            _placeholder.style.display = DisplayStyle.None;
            RefreshFields(track);

            _lowpassView.Bind(audioId, track);
            _highpassView.Bind(audioId, track);
            _echoView.Bind(audioId, track);
            _reverbView.Bind(audioId, track);
            _chorusView.Bind(audioId, track);
            _pitchShifterView.Bind(audioId, track);
            _distortionView.Bind(audioId, track);
            _flangeView.Bind(audioId, track);
            _compressorView.Bind(audioId, track);
            _normalizeView.Bind(audioId, track);
            _paramEQView.Bind(audioId, track);
        }
        private void OnSelectionRemove(AudioId audioId)
        {
            if (_boundAudioId != audioId) return;
            UnbindCurrent();
        }
        private void UnbindCurrent()
        {
            if (!IsBound) return;
            _boundAudioId = AudioId.Null;
            StopPreview();
            _core.style.display = DisplayStyle.None;
            _placeholder.style.display = DisplayStyle.Flex;

            _lowpassView.Unbind();
            _highpassView.Unbind();
            _echoView.Unbind();
            _reverbView.Unbind();
            _chorusView.Unbind();
            _pitchShifterView.Unbind();
            _distortionView.Unbind();
            _flangeView.Unbind();
            _compressorView.Unbind();
            _normalizeView.Unbind();
            _paramEQView.Unbind();
        }

        // Any edit (including Undo/Redo) must refresh every field here too.
        private void OnOperationApplied(LevelEditorOperation operation)
        {
            if (!IsBound) return;
            var track = FindTrack(_boundAudioId);
            if (track == null) return;

            RefreshFields(track);
            _lowpassView.Refresh(track);
            _highpassView.Refresh(track);
            _echoView.Refresh(track);
            _reverbView.Refresh(track);
            _chorusView.Refresh(track);
            _pitchShifterView.Refresh(track);
            _distortionView.Refresh(track);
            _flangeView.Refresh(track);
            _compressorView.Refresh(track);
            _normalizeView.Refresh(track);
            _paramEQView.Refresh(track);
        }

        private void RefreshFields(LevelTrack track)
        {
            _briefInfo.text = $"AudioId={track.AudioId.value}";
            _name.SetValueWithoutNotify(track.Name);
            _span.Bind(track.Span, _spanContext.GetTrackParentSpan(), track.AudioId.value);
            _offsetTime.SetValueWithoutNotify(track.OffsetTime);
            _speed.SetValueWithoutNotify(track.Speed);
            _layer.SetValueWithoutNotify(track.AudioLayer);

            // Nothing to fit against without a clip, and a frozen track has no length at all - its
            // playhead never moves, so "as much as it can play" is undefined rather than infinite.
            _spanFit.SetEnabled(TryGetClip(track, out _) && track.Speed != 0f);
            _audioId.text = $"AudioResourceId={track.AudioResourceId.value}";
            _effectsActive.SetValueWithoutNotify(track.Effects.Active);
        }

        private LevelTrack FindTrack(AudioId audioId)
        {
            return _gameData.Level?.Audio.Tracks.GetValueOrDefault(audioId);
        }
        private bool TryGetClip(LevelTrack track, out AudioClip clip)
        {
            return _registryManager.Audios.TryGetClip(track.AudioResourceId, out clip);
        }

        // ==================== Field edits ====================

        private void OnDeleteClicked(ClickEvent evt)
        {
            var audioId = _boundAudioId;

            var operation = _operationPool.Get<OpLevelDeleteAudioTrack>();
            operation.Init(audioId);
            _editor.Execute(operation, _gameData);

            _selection.Deselect(audioId);
        }

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpLevelAudioTrackName>();
            operation.Init(_boundAudioId, _name.value);
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
        // No clamping here: an illegal span is unrepresentable, and the track is bounded by
        // nothing but the format's own limits - unlike an object, it has no parent.
        private void OnSpanChanged(FrameSpan span)
        {
            var operation = _operationPool.Get<OpLevelAudioTrackSpan>();
            operation.Init(_boundAudioId, span);
            _editor.Execute(operation, _gameData);
        }
        // The button only ever asks for the clip's own length - every other input (OffsetTime, Speed,
        // the level's framerate and length) is the operation's own to read, see its Fit().
        private void OnSpanFitClicked(ClickEvent evt)
        {
            if (!IsBound) return;
            var track = FindTrack(_boundAudioId);
            if (track == null || !TryGetClip(track, out var clip)) return;

            var operation = _operationPool.Get<OpLevelAudioTrackSpanFit>();
            operation.Init(_boundAudioId, clip.length);
            _editor.Execute(operation, _gameData);
        }
        private UniTask OnOffsetTimeChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpLevelAudioTrackOffsetTime>();
            operation.Init(_boundAudioId, ValueFieldClamp.Apply(_offsetTime, OffsetTimeRange, "AudioTrack.OffsetTime"));
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
        private UniTask OnSpeedChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpLevelAudioTrackSpeed>();
            operation.Init(_boundAudioId, Mathf.Clamp(_speed.value, AudioRules.MinSpeed, AudioRules.MaxSpeed));
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
        private UniTask OnLayerChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpLevelAudioTrackLayer>();
            operation.Init(_boundAudioId, ValueFieldClamp.Apply(_layer, AudioLayerRange, "AudioTrack.Layer"));
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
        private void OnEffectsActiveChanged(ChangeEvent<bool> evt)
        {
            if (!IsBound) return;

            var operation = _operationPool.Get<OpLevelAudioTrackEffectsActive>();
            operation.Init(_boundAudioId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }

        private void OnAudioIdClicked(ClickEvent evt)
        {
            if (!IsBound) return;
            var track = FindTrack(_boundAudioId);
            if (track == null) return;

            _audioSelector.Open(track.AudioResourceId, OnAudioResourcePicked);
        }
        private void OnAudioResourcePicked(AudioResourceId audioResourceId)
        {
            if (!IsBound) return;
            var track = FindTrack(_boundAudioId);
            if (track == null || audioResourceId == track.AudioResourceId) return;

            StopPreview();
            var operation = _operationPool.Get<OpLevelAudioTrackResourceId>();
            operation.Init(_boundAudioId, audioResourceId);
            _editor.Execute(operation, _gameData);
        }

        // ==================== Preview play (see LevelAudiosView for the same play/pause idea) ====================

        private void OnPreviewPlayClicked(ClickEvent evt)
        {
            if (!IsBound) return;

            if (_previewSource != null)
            {
                if (_previewSource.isPlaying)
                {
                    _editorAudio.Pause(_previewSource);
                    SetPreviewIcon(false);
                }
                else
                {
                    _editorAudio.Resume(_previewSource);
                    SetPreviewIcon(true);
                }
                return;
            }

            var track = FindTrack(_boundAudioId);
            if (track == null || !TryGetClip(track, out var clip)) return;

            _previewSource = _editorAudio.Play(clip);
            SetPreviewIcon(true);
        }
        private void StopPreview()
        {
            if (_previewSource == null) return;
            _editorAudio.Stop(_previewSource);
            _previewSource = null;
            SetPreviewIcon(false);
        }
        // Reflects a source that finished playing on its own (EditorAudioService already released
        // it back to the pool) back onto the preview button - same reason LevelAudiosView/
        // AudioSelectorView subscribe to Finished: without this, _previewSource stays non-null
        // pointing at a released AudioSource, so the next click hits the Pause/Resume branch and
        // calls Resume() on a released source instead of starting playback again.
        private void OnAudioFinished(AudioSource source)
        {
            if (_previewSource != source) return;
            _previewSource = null;
            SetPreviewIcon(false);
        }
        private void SetPreviewIcon(bool isPlaying)
        {
            _previewPlay.style.backgroundImage = new StyleBackground(isPlaying ? _editorSettings.PlayEnable : _editorSettings.PlayDisable);
        }
    }
}
