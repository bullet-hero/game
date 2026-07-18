using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Models.Scriptables;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorKey.Tracks;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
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

        private readonly VisualElement _core;
        private readonly Label _briefInfo;
        private readonly IntegerField _frameField;
        private readonly Button _delete;
        private readonly Button _ease;
        private readonly EasePreviewCanvas _easePreview;

        private readonly AsyncRunner<ChangeEvent<int>> _frameChangedRunner;
        private readonly Dictionary<KeyTrack, IInspectorKeyTrackView> _trackViews;
        private readonly Dictionary<KeyTrack, IInspectorAudioKeyTrackView> _audioTrackViews;
        private readonly CompositeDisposable _disposables = new(8);

        private KeyId? _boundKey;
        private RectObject _boundObject;
        private LevelTrack _boundAudioTrack;

        public InspectorKeyView(GameData gameData, GameResources gameResources, KeySelectionService keySelection, LevelEditor editor,
            OperationPool operationPool, EaseSelectorView easeSelector, EditorSettings settings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _keySelection = keySelection;
            _editor = editor;
            _operationPool = operationPool;
            _easeSelector = easeSelector;

            _core = root.Q<VisualElement>("keyframe-core");
            _core.style.display = DisplayStyle.None; // hidden until Bind() - nothing selected yet
            _briefInfo = root.Q<Label>("brief-info");
            _frameField = root.Q<IntegerField>("keyframe-frame");
            _delete = root.Q<Button>("keyframe-delete");
            _ease = root.Q<Button>("keyframe-ease");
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
                { KeyTrack.Color, new InspectorKeyColorView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.UV, new InspectorKeyUVView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.FontSize, new InspectorKeyFontSizeView(root, settings, editor, operationPool, gameData) },
            };
            _audioTrackViews = new Dictionary<KeyTrack, IInspectorAudioKeyTrackView>
            {
                { KeyTrack.Volume, new InspectorKeyVolumeView(root, settings, editor, operationPool, gameData) },
                { KeyTrack.StereoPan, new InspectorKeyStereoPanView(root, settings, editor, operationPool, gameData) },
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
            _frameField.SubscribeCallbackValue(_frameChangedRunner.CallAsync).AddTo(_disposables);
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
        }

        private void OnKeyAdd(KeyId key)
        {
            if (key.IsEventKey) return; // event-domain keys have no RectObject/LevelTrack data to bind here
            if (_gameData.Level == null) return;

            if (key.IsAudioKey)
            {
                var track = FindTrack(key.AsAudioId);
                if (track == null) return;

                UnbindCurrent();
                _boundKey = key;
                _boundAudioTrack = track;

                _core.style.display = DisplayStyle.Flex;
                RefreshBaseFields();
                if (_audioTrackViews.TryGetValue((KeyTrack)key.Track, out var audioTrackView))
                    audioTrackView.Bind(track, key.Frame);
                return;
            }

            if (!_gameData.Level.Game.Objects.TryGetValue(key.AsObjectId, out var obj)) return;

            UnbindCurrent();
            _boundKey = key;
            _boundObject = obj;

            _core.style.display = DisplayStyle.Flex;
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

            if (_boundKey.Value.IsAudioKey)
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
        }

        private void OnOperationApplied(LevelEditorOperation operation)
        {
            if (_boundKey == null) return;

            // The bound audio track is a live reference into Level.Audio.Tracks - if this
            // operation deleted it, re-resolve (and bail if it's gone) instead of refreshing
            // against a stale/removed instance.
            if (_boundKey.Value.IsAudioKey)
            {
                var track = FindTrack(_boundKey.Value.AsAudioId);
                if (track == null) { UnbindCurrent(); return; }
                _boundAudioTrack = track;
            }

            RefreshBaseFields();
        }

        private void RefreshBaseFields()
        {
            if (_boundKey == null) return;
            var key = _boundKey.Value;

            if (key.IsAudioKey)
            {
                _briefInfo.text = $"audioId={key.AsAudioId.value}, track={(KeyTrack)key.Track}, global-frame={_boundAudioTrack.StartFrame + key.Frame}";
                _frameField.SetValueWithoutNotify(key.Frame);

                if (_audioTrackViews.TryGetValue((KeyTrack)key.Track, out var audioTrackView))
                    RefreshEasePreview(audioTrackView.CurrentEase);
                return;
            }

            _briefInfo.text = $"id={key.AsObjectId.value}, track={(KeyTrack)key.Track}, global-frame={_boundObject.StartFrame + key.Frame}";
            _frameField.SetValueWithoutNotify(key.Frame);

            if (_trackViews.TryGetValue((KeyTrack)key.Track, out var trackView))
                RefreshEasePreview(trackView.CurrentEase);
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
            var tracks = _gameData.Level.Audio.Tracks;
            for (var i = 0; i < tracks.Count; i++)
                if (tracks[i].AudioId == audioId)
                    return tracks[i];
            return null;
        }

        // Reuses the existing STRUCTURAL Move operation (Assets/Code/GameEditor/Operations/Keyframes)
        // - editing the frame moves where the keyframe sits, it doesn't touch its payload/Ease.
        // Reads _frameField.value (the live field), NOT evt.newValue - ChangeEvent<T> is pooled by
        // UI Toolkit and its fields get reset once the event finishes dispatching, so reading
        // evt.newValue after the AsyncRunner's debounce delay reads stale/reset data (always 0) -
        // same reasoning InspectorRectView's OnStartFrameChanged etc. already follow.
        private UniTask OnFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (_boundKey == null) return UniTask.CompletedTask;
            var key = _boundKey.Value;

            if (key.IsAudioKey)
            {
                var audioDuration = Mathf.Max(_boundAudioTrack.EndFrame - _boundAudioTrack.StartFrame, FrameRules.MinFrameLength);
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

            var duration = Mathf.Max(_boundObject.EndFrame - _boundObject.StartFrame, FrameRules.MinFrameLength);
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
