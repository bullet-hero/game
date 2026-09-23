using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorAudio.Groups;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Audio;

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
        private readonly SearchPickerView _picker;
        private readonly ReferenceNameService _names;
        private readonly AppAudioService _editorAudio;
        private readonly EditorSettings _editorSettings;
        private readonly FrameSpanContextService _spanContext;
        private readonly ILocalizedText _loc;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly BriefInfoView _brief;
        private readonly Button _delete;
        private readonly TextField _name;
        private readonly FrameSpanView _span;
        private readonly Button _spanFit;
        private readonly Button _spanFitLevel;
        private static readonly ValueRange OffsetTimeRange =
            ValueRange.Of(AudioRules.MinOffsetTime, AudioRules.MaxOffsetTime, 0f, "s");
        private static readonly ValueRange AudioLayerRange =
            ValueRange.Of(AudioRules.MinAudioLayer, AudioRules.MaxAudioLayer);

        private readonly FloatField _offsetTime;
        private readonly Slider _speed;
        private readonly Slider _volume;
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
        private readonly AsyncRunner<ChangeEvent<float>> _volumeRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerRunner;

        private readonly CompositeDisposable _disposables = new(16);

        // AudioSource currently playing the bound track's own resource, if the preview button was
        // used - stopped on Unbind (same "leaving always resets progress" policy AudioSelectorView/
        // LevelAudiosView use for their own previews).
        private AudioSource _previewSource;

        private readonly List<AudioId> _audioIds = new();
        private readonly List<LevelTrack> _tracks = new();

        private IVisualElementScheduledItem _pendingRebind;

        public InspectorAudioView(GameData gameData, AudioSelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings editorSettings, RegistryManager registryManager,
            SearchPickerView picker, ReferenceNameService names, AppAudioService editorAudio,
            FrameSpanContextService spanContext, ILocalizedText loc, VisualElement root) : base(root)
        {
            _names = names;
            _spanContext = spanContext;
            _loc = loc;
            _gameData = gameData;
            _selection = selection;
            _editor = editor;
            _operationPool = operationPool;
            _registryManager = registryManager;
            _picker = picker;
            _editorAudio = editorAudio;
            _editorSettings = editorSettings;

            _core = root.Q<VisualElement>("audio-core");
            _core.style.display = DisplayStyle.None; // hidden until Bind() - nothing selected yet
            _placeholder = root.Q<VisualElement>("audio-placeholder");
            _placeholder.style.display = DisplayStyle.Flex;
            _brief = new BriefInfoView(root, loc);
            _delete = root.Q<Button>("inspector-delete");
            _name = root.Q<TextField>("inspector-audio-name");
            _span = new FrameSpanView(editorSettings.Templates.FrameSpanView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay)
            {
                FramerateSource = () => _gameData.ValidLevel ? _gameData.Level.Settings.Fps : 0,
            };
            root.Q<VisualElement>("inspector-audio-span")?.Add(_span);
            _spanFit = root.Q<Button>("inspector-audio-span-fit");
            _spanFitLevel = root.Q<Button>("inspector-audio-span-fit-level");
            // Both come from EditorScreen.uxml, so the bound is applied on commit and shown on
            // hover rather than as a BoundedFieldRow - see InspectorRectView's Layer.
            _offsetTime = root.Q<FloatField>("inspector-offset-time");
            ValueFieldClamp.SetRangeTooltip(_offsetTime, OffsetTimeRange);
            _speed = root.Q<Slider>("inspector-audio-speed");
            _volume = root.Q<Slider>("inspector-audio-volume");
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
            _volume.lowValue = AudioRules.MinVolume;
            _volume.highValue = AudioRules.MaxVolume;

            _nameRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _offsetTimeRunner = new AsyncRunner<ChangeEvent<float>>(OnOffsetTimeChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _speedRunner = new AsyncRunner<ChangeEvent<float>>(OnSpeedChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _volumeRunner = new AsyncRunner<ChangeEvent<float>>(OnVolumeChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _layerRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _lowpassView = new InspectorAudioLowpassView(root, editorSettings, editor, operationPool, gameData, loc);
            _highpassView = new InspectorAudioHighpassView(root, editorSettings, editor, operationPool, gameData, loc);
            _echoView = new InspectorAudioEchoView(root, editorSettings, editor, operationPool, gameData, loc);
            _reverbView = new InspectorAudioReverbView(root, editorSettings, editor, operationPool, gameData, loc);
            _chorusView = new InspectorAudioChorusView(root, editorSettings, editor, operationPool, gameData, loc);
            _pitchShifterView = new InspectorAudioPitchShifterView(root, editorSettings, editor, operationPool, gameData, loc);
            _distortionView = new InspectorAudioDistortionView(root, editorSettings, editor, operationPool, gameData, loc);
            _flangeView = new InspectorAudioFlangeView(root, editorSettings, editor, operationPool, gameData, loc);
            _compressorView = new InspectorAudioCompressorView(root, editorSettings, editor, operationPool, gameData, loc);
            _normalizeView = new InspectorAudioNormalizeView(root, editorSettings, editor, operationPool, gameData, loc);
            _paramEQView = new InspectorAudioParamEQView(root, editorSettings, editor, operationPool, gameData, loc);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // OnChanged, not OnAdd/OnRemove - one rebind per real selection change rather than one
            // per id, and coalesced onto the next frame so a bulk change costs a single rebind.
            _selection.OnChanged.Subscribe(_ => MarkDirty()).AddTo(_disposables);
            var refreshGate = new HiddenRefreshGate(Root, OnOperationApplied).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);
            _editorAudio.Finished.Subscribe(OnAudioFinished).AddTo(_disposables);

            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(_disposables);
            _name.SubscribeCallbackValue(_nameRunner.CallAsync).AddTo(_disposables);
            _span.ValueChanged.Subscribe(OnSpanChanged).AddTo(_disposables);
            _spanFit.SubscribeCallback<ClickEvent>(OnSpanFitClicked).AddTo(_disposables);
            _spanFitLevel.SubscribeCallback<ClickEvent>(OnSpanFitLevelClicked).AddTo(_disposables);
            _offsetTime.SubscribeCallbackValue(_offsetTimeRunner.CallAsync).AddTo(_disposables);
            _speed.SubscribeCallbackValue(_speedRunner.CallAsync).AddTo(_disposables);
            _volume.SubscribeCallbackValue(_volumeRunner.CallAsync).AddTo(_disposables);
            _layer.SubscribeCallbackValue(_layerRunner.CallAsync).AddTo(_disposables);
            _audioId.SubscribeCallback<ClickEvent>(OnAudioIdClicked).AddTo(_disposables);
            _previewPlay.SubscribeCallback<ClickEvent>(OnPreviewPlayClicked).AddTo(_disposables);
            _effectsActive.SubscribeCallbackValue<bool>(OnEffectsActiveChanged).AddTo(_disposables);

            Rebind(); // a selection can already exist by the time this view initializes
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _pendingRebind?.Pause();
            _pendingRebind = null;
            _disposables.Dispose();
            _brief.Dispose();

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

        private void MarkDirty()
        {
            _pendingRebind?.Pause();
            _pendingRebind = Root.schedule.Execute(Rebind);
        }

        private void Rebind()
        {
            _pendingRebind?.Pause();
            _pendingRebind = null;

            _audioIds.Clear();
            _tracks.Clear();
            if (_gameData.Level != null)
            {
                foreach (var audioId in _selection.SelectedIds)
                {
                    var track = FindTrack(audioId);
                    if (track == null) continue; // the selection outlived this track - skip it
                    _audioIds.Add(audioId);
                    _tracks.Add(track);
                }
            }

            BindTracks();
        }

        private void BindTracks()
        {
            var any = _tracks.Count > 0;
            _core.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;

            if (!any)
            {
                UnbindCurrent();
                return;
            }

            RefreshFields(_tracks[0]);

            _lowpassView.Bind(_audioIds, _tracks[0]);
            _highpassView.Bind(_audioIds, _tracks[0]);
            _echoView.Bind(_audioIds, _tracks[0]);
            _reverbView.Bind(_audioIds, _tracks[0]);
            _chorusView.Bind(_audioIds, _tracks[0]);
            _pitchShifterView.Bind(_audioIds, _tracks[0]);
            _distortionView.Bind(_audioIds, _tracks[0]);
            _flangeView.Bind(_audioIds, _tracks[0]);
            _compressorView.Bind(_audioIds, _tracks[0]);
            _normalizeView.Bind(_audioIds, _tracks[0]);
            _paramEQView.Bind(_audioIds, _tracks[0]);
        }
        private void UnbindCurrent()
        {
            StopPreview();
            _brief.Clear();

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
        private void OnOperationApplied()
        {
            if (_tracks.Count == 0) return;
            Rebind();
        }

        private void RefreshFields(LevelTrack track)
        {
            // The clip's own title and whether the registry actually holds it - neither is in the
            // model, and a track whose resource never decoded is silent in exactly the way a track
            // the author muted is.
            _brief.Set(BriefInfoFormatter.ForAudio(_tracks,
                _names.Name(track.AudioResourceId), TryGetClip(track, out _)));

            MixedValueUI.Write(_name, !MixedValue.AllEqual(_tracks, t => t.Name), track.Name);

            _span.Bind(track.Span, _spanContext.GetTrackParentSpan(), track.AudioId.value);
            _span.SetMixed(MixedValue.Mask(_tracks,
                    t => t.Span.StartFrame, t => t.Span.EndFrame, t => t.Span.FrameDuration),
                !MixedValue.AllEqual(_tracks, t => t.Span.IsAnchoredStart),
                !MixedValue.AllEqual(_tracks, t => t.Span.IsAnchoredEnd));

            MixedValueUI.Write(_offsetTime, !MixedValue.AllEqual(_tracks, t => t.OffsetTime), track.OffsetTime);
            MixedValueUI.Write(_speed, !MixedValue.AllEqual(_tracks, t => t.Speed), track.Speed);
            MixedValueUI.Write(_volume, !MixedValue.AllEqual(_tracks, t => t.Volume), track.Volume);
            MixedValueUI.Write(_layer, !MixedValue.AllEqual(_tracks, t => t.AudioLayer), track.AudioLayer);

            // Nothing to fit against without a clip, and a frozen track has no length at all - its
            // playhead never moves, so "as much as it can play" is undefined rather than infinite.
            // With several bound, one fittable track is enough to offer the button: the fan-out
            // skips the rest per target.
            var anyFittable = false;
            for (var i = 0; i < _tracks.Count; i++)
                if (TryGetClip(_tracks[i], out _) && _tracks[i].Speed != 0f) anyFittable = true;
            _spanFit.SetEnabled(anyFittable);
            // The same condition, not a weaker one: growing the level for a track that cannot say
            // how long it is would move the timeline's end for no reason anybody could point at.
            _spanFitLevel.SetEnabled(anyFittable);

            MixedValueUI.Write(_audioId, !MixedValue.AllEqual(_tracks, t => t.AudioResourceId),
                _names.Format(_loc.Get("field_common_audio"), track.AudioResourceId));
            MixedValueUI.Write(_effectsActive, !MixedValue.AllEqual(_tracks, t => t.Effects.Active),
                track.Effects.Active);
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

        // Deselect AFTER snapshotting but BEFORE executing, same ordering and reason as
        // DeleteSelectionService: AnyApplied fires synchronously and a listener re-reading the live
        // selection would find tracks this delete just removed.
        private void OnDeleteClicked(ClickEvent evt)
        {
            if (_audioIds.Count == 0) return;

            var ids = _audioIds.ToArray();
            foreach (var audioId in ids) _selection.Deselect(audioId);

            _editor.ExecuteForEach<OpLevelDeleteAudioTrack, AudioId>(_operationPool, _gameData, ids,
                (operation, audioId) => operation.Init(audioId));
        }

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            var value = _name.value;
            ExecuteForAll<OpLevelAudioTrackName>((operation, audioId, track) =>
            {
                if (track.Name == value) return false;
                operation.Init(audioId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }
        // No clamping here: an illegal span is unrepresentable, and the track is bounded by
        // nothing but the format's own limits - unlike an object, it has no parent.
        private void OnSpanChanged(FrameSpan span)
        {
            ExecuteForAll<OpLevelAudioTrackSpan>((operation, audioId, track) =>
            {
                if (track.Span.Equals(span)) return false;
                operation.Init(audioId, span);
                return true;
            });
        }
        // The button only ever asks for the clip's own length - every other input (OffsetTime, Speed,
        // the level's framerate and length) is the operation's own to read, see its Fit().
        private void OnSpanFitClicked(ClickEvent evt)
        {
            // Each track fits to ITS OWN clip - the length is the one input the operation cannot
            // read for itself, so a shared value would fit every track to the first one's clip.
            ExecuteForAll<OpLevelAudioTrackSpanFit>((operation, audioId, track) =>
            {
                if (!TryGetClip(track, out var clip) || track.Speed == 0f) return false;
                operation.Init(audioId, clip.length);
                return true;
            });
        }
        // THE LEVEL GROWS FIRST AND THE TRACKS FIT INTO IT AFTERWARDS, and that order is the whole
        // mechanism: OpLevelAudioTrackSpanFit clips its own answer to the end of the level, so the
        // same operation that shortens a track to what is left over (the button beside this one)
        // lands on the clip's real length once the level is long enough to hold it. Undo runs the
        // group backwards, which puts the tracks back before the level shrinks - also correct.
        //
        // It only ever GROWS. A level long enough already, with every track already covering its
        // clip, commits nothing at all rather than leaving an undo step that undoes nothing.
        private void OnSpanFitLevelClicked(ClickEvent evt)
        {
            if (_tracks.Count == 0 || !_gameData.ValidLevel) return;

            var settings = _gameData.Level.Settings;
            var required = settings.FrameDuration;
            for (var i = 0; i < _tracks.Count; i++)
            {
                if (!TryFullFit(_tracks[i], out var full, out _)) continue;

                var needed = FrameRules.CountOf(full.LastFrame);
                if (needed > required) required = needed;
            }

            using var builder = _editor.BeginGroup(_operationPool, _gameData,
                "op_level_audio_track_span_fit_level");

            if (required > settings.FrameDuration)
                builder.Add<OpLevelSettingsFrameDuration>().Init(required);

            for (var i = 0; i < _tracks.Count; i++)
            {
                var track = _tracks[i];
                var operation = builder.Add<OpLevelAudioTrackSpanFit>();

                // Skipped when this track already plays its whole clip - the level may still be
                // growing for a sibling, and re-writing an unchanged span would fill the history
                // with edits that changed nothing.
                if (!TryFullFit(track, out var full, out var clipLength) || full.Equals(track.Span))
                {
                    builder.Discard(operation);
                    continue;
                }

                operation.Init(track.AudioId, clipLength);
            }

            builder.Commit();
        }

        // The span this track would take if nothing clipped it - MaxFrameDuration stands in for the
        // level's own end, which is the thing this button is about to move. False for a track with
        // no clip to measure or a speed of zero, exactly as the plain fit refuses those. The clip's
        // length comes back with it because the operation needs that number too, and reading the
        // registry twice for one track is how the two could come to disagree.
        private bool TryFullFit(LevelTrack track, out FrameSpan full, out float clipLength)
        {
            full = default;
            clipLength = 0f;
            if (!TryGetClip(track, out var clip) || track.Speed == 0f) return false;

            clipLength = clip.length;
            full = OpLevelAudioTrackSpanFit.Fit(track.Span, clipLength, track.OffsetTime,
                track.Speed, _gameData.Level.Settings.Fps, FrameRules.MaxFrameDuration);
            return true;
        }

        private UniTask OnOffsetTimeChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            var value = ValueFieldClamp.Apply(_offsetTime, OffsetTimeRange, "AudioTrack.OffsetTime");
            ExecuteForAll<OpLevelAudioTrackOffsetTime>((operation, audioId, track) =>
            {
                if (Mathf.Approximately(track.OffsetTime, value)) return false;
                operation.Init(audioId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }
        private UniTask OnSpeedChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            var value = Mathf.Clamp(_speed.value, AudioRules.MinSpeed, AudioRules.MaxSpeed);
            ExecuteForAll<OpLevelAudioTrackSpeed>((operation, audioId, track) =>
            {
                if (Mathf.Approximately(track.Speed, value)) return false;
                operation.Init(audioId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }
        // The track's own fader, NOT its keyframed volume - that one is authored on the Local
        // timeline's Volume track and animates inside whatever this leaves it (see LevelTrack.Volume).
        private UniTask OnVolumeChanged(ChangeEvent<float> evt, CancellationToken token)
        {
            var value = Mathf.Clamp(_volume.value, AudioRules.MinVolume, AudioRules.MaxVolume);
            ExecuteForAll<OpLevelAudioTrackVolume>((operation, audioId, track) =>
            {
                if (Mathf.Approximately(track.Volume, value)) return false;
                operation.Init(audioId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }
        private UniTask OnLayerChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var value = ValueFieldClamp.Apply(_layer, AudioLayerRange, "AudioTrack.Layer");
            ExecuteForAll<OpLevelAudioTrackLayer>((operation, audioId, track) =>
            {
                if (track.AudioLayer == value) return false;
                operation.Init(audioId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }
        private void OnEffectsActiveChanged(ChangeEvent<bool> evt)
        {
            var value = evt.newValue;
            ExecuteForAll<OpLevelAudioTrackEffectsActive>((operation, audioId, track) =>
            {
                if (track.Effects.Active == value) return false;
                operation.Init(audioId, value);
                return true;
            });
        }

        // One operation per bound track, as a single undo step. init returns false to skip a track -
        // the per-target "already this value" check every field below needs, since checking only the
        // representative would suppress a legitimate "make them all this".
        private bool ExecuteForAll<TOperation>(System.Func<TOperation, AudioId, LevelTrack, bool> init)
            where TOperation : LevelEditorOperation
        {
            if (_tracks.Count == 0) return false;
            return _editor.ExecuteForEach<TOperation, LevelTrack>(_operationPool, _gameData, _tracks,
                (operation, track) => init(operation, track.AudioId, track));
        }

        private void OnAudioIdClicked(ClickEvent evt)
        {
            if (_tracks.Count == 0) return;
            _picker.Open(SearchPickerRequest.For(SearchDomain.Audio,
                SearchPayload.Of(_tracks[0].AudioResourceId),
                payload => OnAudioResourcePicked(payload.AsAudioResourceId())));
        }
        private void OnAudioResourcePicked(AudioResourceId audioResourceId)
        {
            StopPreview();
            ExecuteForAll<OpLevelAudioTrackResourceId>((operation, audioId, track) =>
            {
                if (track.AudioResourceId == audioResourceId) return false;
                operation.Init(audioId, audioResourceId);
                return true;
            });
        }

        // ==================== Preview play (see LevelAudiosView for the same play/pause idea) ====================

        private void OnPreviewPlayClicked(ClickEvent evt)
        {
            if (_tracks.Count == 0) return;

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

            var track = _tracks.Count > 0 ? _tracks[0] : null;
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
        // Reflects a source that finished playing on its own (AppAudioService already released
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
            _previewPlay.style.backgroundImage = new StyleBackground(isPlaying ? _editorSettings.Icons.PlayEnable : _editorSettings.Icons.PlayDisable);
        }
    }
}
