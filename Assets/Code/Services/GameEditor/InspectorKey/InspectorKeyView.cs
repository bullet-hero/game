using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Models.Scriptables;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorKey.Tracks;
using BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey
{
    /// <summary>
    /// Root of the keyframe inspector (inspector-keyframe-tab) - Bind/Unbind pattern like
    /// InspectorView, but driven by KeySelectionService/KeyId instead of SelectionService/ObjectId.
    /// The "keyframe-core" wrapper (base fields) is hidden until a key is selected (mirrors
    /// BaseInspectorObjectView's Hide/Show); once bound, routes to exactly one of 10 RectObject
    /// track views OR one of 2 audio (LevelTrack) track views (Assets/Code/Services/GameEditor/
    /// InspectorKey/Tracks/*.cs) matching KeyId.Track, picking the dictionary by KeyId.IsAudioKey -
    /// each track view hides its own Foldout except while it's the one currently bound.
    /// </summary>
    public class InspectorKeyView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly KeySelectionService _keySelection;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly EaseSelectorView _easeSelector;
        private readonly ThemeSelectorView _themeSelector;
        private readonly LocalTimelineView _localTimeline;
        private readonly EventsTimelineView _eventsTimeline;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly Label _briefInfo;
        private readonly IntegerField _frameField;
        private readonly Button _delete;
        private readonly Button _ease;
        private readonly Button _prev;
        private readonly Button _next;
        private readonly EasePreviewCanvas _easePreview;

        private readonly AsyncRunner<ChangeEvent<int>> _frameChangedRunner;
        private readonly Dictionary<KeyTrack, IInspectorKeyTrackView> _trackViews;
        private readonly Dictionary<KeyTrack, IInspectorAudioKeyTrackView> _audioTrackViews;
        private readonly Dictionary<KeyTrack, IInspectorEventKeyTrackView> _eventTrackViews;
        private readonly CompositeDisposable _disposables = new(8);

        private KeyId? _boundKey;
        private RectObject _boundObject;
        private LevelTrack _boundAudioTrack;

        public InspectorKeyView(GameData gameData, GameResources gameResources, KeySelectionService keySelection, LevelEditor editor,
            OperationPool operationPool, EaseSelectorView easeSelector, ThemeSelectorView themeSelector,
            ThemeRefSelectorView themeRefSelector, LocalTimelineView localTimeline, EventsTimelineView eventsTimeline,
            EditorSettings settings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _keySelection = keySelection;
            _editor = editor;
            _operationPool = operationPool;
            _easeSelector = easeSelector;
            _themeSelector = themeSelector;
            _localTimeline = localTimeline;
            _eventsTimeline = eventsTimeline;

            _core = root.Q<VisualElement>("keyframe-core");
            _core.style.display = DisplayStyle.None; // hidden until Bind() - nothing selected yet
            _placeholder = root.Q<VisualElement>("keyframe-placeholder");
            _placeholder.style.display = DisplayStyle.Flex;
            _briefInfo = root.Q<Label>("brief-info");
            _frameField = root.Q<IntegerField>("keyframe-frame");
            _delete = root.Q<Button>("keyframe-delete");
            _ease = root.Q<Button>("keyframe-ease");
            _prev = root.Q<Button>("keyframe-prev");
            _next = root.Q<Button>("keyframe-next");
            _frameField.isDelayed = true;

            // The button only had a click handler to OPEN the picker - nothing ever showed which
            // Ease is currently assigned. Same EasePreviewCanvas the picker's own grid cells use
            // (see EaseSelectorView.CreateCell), sized to fill the button.
            _easePreview = new EasePreviewCanvas(settings) { style = { width = Length.Percent(100), height = Length.Percent(100) } };
            _ease.Add(_easePreview);

            _frameChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnFrameChanged, settings.DirtyFieldDelay);

            _trackViews = new Dictionary<KeyTrack, IInspectorKeyTrackView>
            {
                { KeyTrack.Position, new InspectorKeyPositionView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Rotation, new InspectorKeyRotationView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Scale, new InspectorKeyScaleView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Size, new InspectorKeySizeView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.AnchorMin, new InspectorKeyAnchorMinView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.AnchorMax, new InspectorKeyAnchorMaxView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Pivot, new InspectorKeyPivotView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Color, new InspectorKeyColorView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.UV, new InspectorKeyUVView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.FontSize, new InspectorKeyFontSizeView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Fillment, new InspectorKeyFillmentView(root, editor, operationPool, gameData) },
                { KeyTrack.Appearing, new InspectorKeyAppearingView(root, editor, operationPool, gameData) },
            };
            _audioTrackViews = new Dictionary<KeyTrack, IInspectorAudioKeyTrackView>
            {
                { KeyTrack.Volume, new InspectorKeyVolumeView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.StereoPan, new InspectorKeyStereoPanView(root, settings, editor, operationPool, gameData) },
            };
            _eventTrackViews = new Dictionary<KeyTrack, IInspectorEventKeyTrackView>
            {
                { KeyTrack.CameraPosition, new InspectorEventKeyCameraPositionView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.CameraRotation, new InspectorEventKeyCameraRotationView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.CameraZoom, new InspectorEventKeyCameraZoomView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.CameraPivot, new InspectorEventKeyCameraPivotView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.CameraShake, new InspectorEventKeyCameraShakeView(root, settings, editor, operationPool, gameData) },

                { KeyTrack.Marker, new InspectorEventKeyMarkerView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Checkpoint, new InspectorEventKeyCheckpointView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.ScreenLimit, new InspectorEventKeyScreenLimitView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Background, new InspectorEventKeyBackgroundView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.Theme, new InspectorEventKeyThemeView(root, settings, editor, operationPool, gameData, gameResources, themeSelector) },

                { KeyTrack.Bloom, new InspectorEventKeyBloomView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.Chromatic, new InspectorEventKeyChromaticView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Vignette, new InspectorEventKeyVignetteView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.Lens, new InspectorEventKeyLensView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.Grain, new InspectorEventKeyGrainView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.MotionBlur, new InspectorEventKeyMotionBlurView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.ColorCurves, new InspectorEventKeyColorCurvesView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.LiftGammaGain, new InspectorEventKeyLiftGammaGainView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.ShadowsMidtonesHighlights, new InspectorEventKeyShadowsMidtonesHighlightsView(root, settings, editor, operationPool, gameData, themeRefSelector) },
                { KeyTrack.WhiteBalance, new InspectorEventKeyWhiteBalanceView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.AnalogGlitch, new InspectorEventKeyAnalogGlitchView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.DigitalGlitch, new InspectorEventKeyDigitalGlitchView(root, settings, editor, operationPool, gameData) },

                { KeyTrack.PlayerVisible, new InspectorEventKeyBoolTrackView(root, "keyframe-playervisible-foldout", "Visible",
                    level => level.Game.PlayerEvents.Visibles, typeof(OpPlayerKeyVisibleValue), editor, operationPool, gameData) },
                { KeyTrack.PlayerControl, new InspectorEventKeyBoolTrackView(root, "keyframe-playercontrol-foldout", "Control",
                    level => level.Game.PlayerEvents.Controls, typeof(OpPlayerKeyControlValue), editor, operationPool, gameData) },
                { KeyTrack.PlayerCollision, new InspectorEventKeyBoolTrackView(root, "keyframe-playercollision-foldout", "Collision",
                    level => level.Game.PlayerEvents.Collisions, typeof(OpPlayerKeyCollisionValue), editor, operationPool, gameData) },
            };
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _keySelection.OnAdd.Subscribe(OnKeyAdd).AddTo(_disposables);
            _keySelection.OnRemove.Subscribe(OnKeyRemove).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);

            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(_disposables);
            _ease.SubscribeCallback<ClickEvent>(OnEaseClicked).AddTo(_disposables);
            _prev.SubscribeCallback<ClickEvent>(OnPrevClicked).AddTo(_disposables);
            _next.SubscribeCallback<ClickEvent>(OnNextClicked).AddTo(_disposables);
            _frameField.SubscribeCallbackValue(_frameChangedRunner.CallAsync).AddTo(_disposables);

            RefreshNavigation(); // nothing selected yet - replaces the UXML placeholder text/enabled state
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _frameChangedRunner.Dispose();
            foreach (var trackView in _trackViews.Values)
                trackView.Dispose();
            foreach (var trackView in _audioTrackViews.Values)
                trackView.Dispose();
            foreach (var trackView in _eventTrackViews.Values)
                trackView.Dispose();
        }

        private void OnKeyAdd(KeyId key)
        {
            if (_gameData.Level == null) return;

            if (key.IsEventKey)
            {
                UnbindCurrent();
                _boundKey = key;

                _core.style.display = DisplayStyle.Flex;
                _placeholder.style.display = DisplayStyle.None;
                RefreshBaseFields();
                if (_eventTrackViews.TryGetValue((KeyTrack)key.Track, out var eventTrackView))
                    eventTrackView.Bind(key.Frame);
                return;
            }

            if (key.IsAudioKey)
            {
                var track = FindTrack(key.AsAudioId);
                if (track == null) return;

                UnbindCurrent();
                _boundKey = key;
                _boundAudioTrack = track;

                _core.style.display = DisplayStyle.Flex;
                _placeholder.style.display = DisplayStyle.None;
                RefreshBaseFields();
                if (_audioTrackViews.TryGetValue((KeyTrack)key.Track, out var audioTrackView))
                    audioTrackView.Bind(track, key.Frame);
                return;
            }

            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(key.AsObjectId, out var obj)) return;

            UnbindCurrent();
            _boundKey = key;
            _boundObject = obj;

            _core.style.display = DisplayStyle.Flex;
            _placeholder.style.display = DisplayStyle.None;
            RefreshBaseFields();
            if (_trackViews.TryGetValue((KeyTrack)key.Track, out var trackView))
                trackView.Bind(obj, key.Frame);
        }
        private void OnKeyRemove(KeyId key)
        {
            if (_boundKey != key) return;
            UnbindCurrent();
        }
        private void UnbindCurrent()
        {
            if (_boundKey == null) return;

            if (_boundKey.Value.IsEventKey)
            {
                if (_eventTrackViews.TryGetValue((KeyTrack)_boundKey.Value.Track, out var eventTrackView))
                    eventTrackView.Unbind();
            }
            else if (_boundKey.Value.IsAudioKey)
            {
                if (_audioTrackViews.TryGetValue((KeyTrack)_boundKey.Value.Track, out var audioTrackView))
                    audioTrackView.Unbind();
            }
            else if (_trackViews.TryGetValue((KeyTrack)_boundKey.Value.Track, out var trackView))
            {
                trackView.Unbind();
            }

            _boundKey = null;
            _boundObject = null;
            _boundAudioTrack = null;
            _briefInfo.text = string.Empty;
            _easePreview.SetPoints(System.Array.Empty<Vector2>());
            _core.style.display = DisplayStyle.None;
            _placeholder.style.display = DisplayStyle.Flex;
            RefreshNavigation();
        }

        // Undo/Redo (and any other Execute) routes through AnyApplied same as a fresh edit - the
        // currently bound track leaf must be re-Bind()'ed here or its displayed value goes stale
        // whenever the operation that changed it wasn't the leaf's own edit (e.g. an Undo reverting
        // a value this view never itself pushed). Every leaf's Bind is safe/cheap to call again
        // while already bound (same reasoning InspectorRectView's OnOperationApplied documents).
        private void OnOperationApplied(LevelEditorOperation operation)
        {
            if (_boundKey == null) return;
            var key = _boundKey.Value;

            if (key.IsEventKey)
            {
                if (_eventTrackViews.TryGetValue((KeyTrack)key.Track, out var eventTrackView))
                    eventTrackView.Bind(key.Frame);
                RefreshBaseFields();
                return;
            }

            // The bound audio track is a live reference into Level.Audio.Tracks - if this
            // operation deleted it, re-resolve (and bail if it's gone) instead of refreshing
            // against a stale/removed instance.
            if (key.IsAudioKey)
            {
                var track = FindTrack(key.AsAudioId);
                if (track == null) { UnbindCurrent(); return; }
                _boundAudioTrack = track;

                if (_audioTrackViews.TryGetValue((KeyTrack)key.Track, out var audioTrackView))
                    audioTrackView.Bind(track, key.Frame);
                RefreshBaseFields();
                return;
            }

            if (_trackViews.TryGetValue((KeyTrack)key.Track, out var trackView))
                trackView.Bind(_boundObject, key.Frame);
            RefreshBaseFields();
        }

        private void RefreshBaseFields()
        {
            if (_boundKey == null) return;
            var key = _boundKey.Value;

            if (key.IsEventKey)
            {
                _briefInfo.text = $"event, track={(KeyTrack)key.Track}, frame={key.Frame}";
                _frameField.SetValueWithoutNotify(key.Frame);

                if (_eventTrackViews.TryGetValue((KeyTrack)key.Track, out var eventTrackView))
                {
                    _ease.SetEnabled(eventTrackView.HasEase);
                    if (eventTrackView.HasEase) RefreshEasePreview(eventTrackView.CurrentEase);
                    else _easePreview.SetPoints(System.Array.Empty<Vector2>());
                }
                RefreshNavigation();
                return;
            }

            if (key.IsAudioKey)
            {
                _briefInfo.text = $"audioId={key.AsAudioId.value}, track={(KeyTrack)key.Track}, global-frame={_boundAudioTrack.Span.ToGlobalFrame(key.Frame)}";
                _frameField.SetValueWithoutNotify(key.Frame);

                _ease.SetEnabled(true);
                if (_audioTrackViews.TryGetValue((KeyTrack)key.Track, out var audioTrackView))
                    RefreshEasePreview(audioTrackView.CurrentEase);
                RefreshNavigation();
                return;
            }

            _briefInfo.text = $"id={key.AsObjectId.value}, track={(KeyTrack)key.Track}, global-frame={_boundObject.Span.ToGlobalFrame(key.Frame)}";
            _frameField.SetValueWithoutNotify(key.Frame);

            _ease.SetEnabled(true);
            if (_trackViews.TryGetValue((KeyTrack)key.Track, out var trackView))
                RefreshEasePreview(trackView.CurrentEase);
            RefreshNavigation();
        }

        // ==================== Prev/Next keyframe navigation (keyframe-prev/keyframe-next buttons) ====================

        // Every domain (object/audio -> LocalTimelineView, event -> EventsTimelineView) already
        // maintains its own KeyId <-> (frame, lane) picture for whatever it currently shows - see
        // ITimelineKeyNavigation - so navigation here never needs its own copy of "sorted frames
        // per track", just picks which of the two timelines is relevant to the bound key's domain.
        private ITimelineKeyNavigation ResolveTimeline(KeyId key) => key.IsEventKey ? _eventsTimeline : _localTimeline;

        private void RefreshNavigation()
        {
            if (_boundKey == null)
            {
                SetNavButton(_prev, false, null, "◀ Prev");
                SetNavButton(_next, false, null, "Next ▶");
                return;
            }

            var key = _boundKey.Value;
            var timeline = ResolveTimeline(key);

            var hasPrev = timeline.TryGetNeighborKey(key, -1, out var prevKey);
            var hasNext = timeline.TryGetNeighborKey(key, 1, out var nextKey);

            SetNavButton(_prev, hasPrev, hasPrev ? prevKey.Frame : null, "◀ Prev");
            SetNavButton(_next, hasNext, hasNext ? nextKey.Frame : null, "Next ▶");
        }

        private static void SetNavButton(Button button, bool enabled, int? targetFrame, string baseText)
        {
            button.SetEnabled(enabled);
            button.text = enabled && targetFrame.HasValue ? $"{baseText} ({targetFrame.Value})" : baseText;
        }

        private void OnPrevClicked(ClickEvent evt) => NavigateTo(-1);
        private void OnNextClicked(ClickEvent evt) => NavigateTo(1);

        private void NavigateTo(int direction)
        {
            if (_boundKey == null) return;
            var key = _boundKey.Value;
            var timeline = ResolveTimeline(key);
            if (!timeline.TryGetNeighborKey(key, direction, out var neighbor)) return;

            // Re-selecting rebinds everything (OnKeyRemove/OnKeyAdd -> RefreshBaseFields ->
            // RefreshNavigation), same pattern OnFrameChanged's own re-select already follows.
            _keySelection.Deselect(key);
            _keySelection.Select(neighbor);
            timeline.TryFocusKey(neighbor);
        }

        private void RefreshEasePreview(EaseType ease)
        {
            foreach (var preset in _gameResources.EasePresets)
            {
                if (preset.Ease != ease) continue;
                _easePreview.SetPoints(preset.Points);
                return;
            }
            _easePreview.SetPoints(System.Array.Empty<Vector2>()); // no matching preset asset assigned yet
        }

        private LevelTrack FindTrack(AudioId audioId)
        {
            if (_gameData.Level == null) return null;
            return _gameData.Level.Audio.Tracks.GetValueOrDefault(audioId);
        }

        // Reuses the existing STRUCTURAL Move operation (Assets/Code/GameEditor/Operations/Keyframes)
        // - editing the frame moves where the keyframe sits, it doesn't touch its payload/Ease.
        // Reads _frameField.value (the live field), NOT evt.newValue - ChangeEvent<T> is pooled by
        // UI Toolkit and its fields get reset once the event finishes dispatching, so reading
        // evt.newValue after the AsyncRunner's debounce delay reads stale/reset data (always 0) -
        // same reasoning InspectorRectView's span field already follows.
        private UniTask OnFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (_boundKey == null) return UniTask.CompletedTask;
            var key = _boundKey.Value;

            if (key.IsEventKey)
            {
                var track = (KeyTrack)key.Track;
                var maxFrame = _gameData.Level.Settings.FrameDuration - 1;
                var newEventFrame = Mathf.Clamp(_frameField.value, FrameRules.MinFrame, maxFrame);
                if (newEventFrame == key.Frame)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                var eventOperation = (ILevelKeyframeOperation)_operationPool.Get(LevelKeyOperationTypes.GetStructural(track));
                eventOperation.InitMove(key.Frame, newEventFrame);
                _editor.Execute((LevelEditorOperation)eventOperation, _gameData);

                if (eventOperation.MoveSkipped)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                _keySelection.Deselect(key);
                _keySelection.Select(KeyId.Event((int)track, newEventFrame));
                return UniTask.CompletedTask;
            }

            if (key.IsAudioKey)
            {
                var audioDuration = _boundAudioTrack.Span.FrameDuration;
                var newAudioFrame = Mathf.Clamp(_frameField.value, FrameRules.MinFrame, audioDuration);
                if (newAudioFrame == key.Frame)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                var audioOperation = (IAudioKeyframeOperation)_operationPool.Get(AudioKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                audioOperation.InitMove(key.AsAudioId, key.Frame, newAudioFrame);
                _editor.Execute((LevelEditorOperation)audioOperation, _gameData);

                if (audioOperation.MoveSkipped)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                _keySelection.Deselect(key);
                _keySelection.Select(new KeyId(key.AsAudioId, key.Track, newAudioFrame));
                return UniTask.CompletedTask;
            }

            var duration = _boundObject.Span.FrameDuration;
            var newFrame = Mathf.Clamp(_frameField.value, FrameRules.MinFrame, duration);
            if (newFrame == key.Frame)
            {
                _frameField.SetValueWithoutNotify(key.Frame);
                return UniTask.CompletedTask;
            }

            var operation = (IKeyframeOperation)_operationPool.Get(KeyOperationTypes.GetStructural((KeyTrack)key.Track, _boundObject));
            operation.InitMove(key.AsObjectId, key.Frame, newFrame);
            _editor.Execute((LevelEditorOperation)operation, _gameData);

            // Target frame already held a different keyframe on this track - the operation
            // rejected the move (RuleCollectionUnique), so nothing actually moved. Reset the field
            // instead of re-selecting a KeyId no keyframe exists at.
            if (operation.MoveSkipped)
            {
                _frameField.SetValueWithoutNotify(key.Frame);
                return UniTask.CompletedTask;
            }

            // KeyId is (ObjectId, Track, Frame) - moving the frame changes identity, so re-select
            // the moved key (this also re-binds via OnKeyRemove/OnKeyAdd above).
            _keySelection.Deselect(key);
            _keySelection.Select(new KeyId(key.AsObjectId, key.Track, newFrame));
            return UniTask.CompletedTask;
        }

        private void OnDeleteClicked(ClickEvent evt)
        {
            if (_boundKey == null) return;
            var key = _boundKey.Value;

            if (key.IsEventKey)
            {
                var eventOperation = (ILevelKeyframeOperation)_operationPool.Get(LevelKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                eventOperation.InitRemove(key.Frame);
                _editor.Execute((LevelEditorOperation)eventOperation, _gameData);

                _keySelection.Deselect(key);
                return;
            }

            if (key.IsAudioKey)
            {
                var audioOperation = (IAudioKeyframeOperation)_operationPool.Get(AudioKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                audioOperation.InitRemove(key.AsAudioId, key.Frame);
                _editor.Execute((LevelEditorOperation)audioOperation, _gameData);

                _keySelection.Deselect(key);
                return;
            }

            var operation = (IKeyframeOperation)_operationPool.Get(KeyOperationTypes.GetStructural((KeyTrack)key.Track, _boundObject));
            operation.InitRemove(key.AsObjectId, key.Frame);
            _editor.Execute((LevelEditorOperation)operation, _gameData);

            _keySelection.Deselect(key);
        }

        private void OnEaseClicked(ClickEvent evt)
        {
            if (_boundKey == null) return;
            var key = _boundKey.Value;
            var track = (KeyTrack)key.Track;

            if (key.IsEventKey)
            {
                if (!_eventTrackViews.TryGetValue(track, out var eventTrackView) || !eventTrackView.HasEase) return;
                _easeSelector.Open(eventTrackView.CurrentEase, ease => eventTrackView.SetEase(ease));
                return;
            }

            if (key.IsAudioKey)
            {
                if (!_audioTrackViews.TryGetValue(track, out var audioTrackView)) return;
                _easeSelector.Open(audioTrackView.CurrentEase, ease => audioTrackView.SetEase(ease));
                return;
            }

            if (!_trackViews.TryGetValue(track, out var trackView)) return;
            _easeSelector.Open(trackView.CurrentEase, ease => trackView.SetEase(ease));
        }
    }
}
