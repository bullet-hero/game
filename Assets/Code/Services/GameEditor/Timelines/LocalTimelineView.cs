using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Timeline for editing the keyframes of a SINGLE bound thing at a time - either a RectObject
    /// (SelectionService) or a LevelTrack/audio track (AudioSelectionService), same lifecycle idea
    /// as InspectorView/InspectorKeyView, but as its own BaseTimelineView instead of a plain View.
    /// The two domains are mutually exclusive (selecting one deselects the other, see
    /// OnObjectSelected/OnAudioTrackSelected) since only one thing's tracks can be shown at once.
    /// Reuses the same virtualization/query machinery as GlobalTimelineView; unlike it, lanes here
    /// are field tracks (KeyTrack), not object layers, and items are small point markers
    /// (Width = a fixed small frame constant, centered on the exact keyframe) rather than clips
    /// spanning a duration.
    /// </summary>
    public class LocalTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource, ITimelineKeyNavigation
    {
        // Visual width of a point marker, in frame-units вЂ” TimelineItemsDrawer sizes/positions
        // items purely in frame-space (pixels = Width/StartX * pixelsPerFrame * scale), so a
        // "point" is just a very narrow clip, geometrically centered on its real Frame via
        // StartX = Frame - PointWidthFrames/2 (zero drawer changes needed for this)
        private const float PointWidthFrames = 1f;

        private static readonly KeyTrack[] RectTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
        };
        private static readonly KeyTrack[] TextureTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot, KeyTrack.Color, KeyTrack.UV,
        };
        private static readonly KeyTrack[] TextTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot, KeyTrack.Color, KeyTrack.FontSize,
        };
        private static readonly KeyTrack[] AudioTracks =
        {
            KeyTrack.Volume, KeyTrack.StereoPan,
        };

        private readonly GameData _gameData;
        private readonly KeySelectionService _keySelection;
        private readonly SelectionService _selection;
        private readonly AudioSelectionService _audioSelection;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly KeybindingsService _keybindings;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<KeyId> _bindings = new();
        private readonly Dictionary<KeyId, int> _keyIdToTimelineId = new();
        private readonly List<int> _frameBuffer = new();

        private ObjectId _boundObjectId = ObjectId.Null;
        private RectObject _boundObject;
        private AudioId _boundAudioId = AudioId.Null;
        private LevelTrack _boundAudioTrack;
        // RectObject and LevelTrack both implement IFrameBounds (StartFrame/EndFrame) - this is
        // the one bound-thing-agnostic reference used for frame-range math (GetBoundDurationFrames,
        // the time-arrow<->PlayData conversion), so that math doesn't need its own IsAudioBound
        // branch on top of the ones already needed for track lists/keyframe collection/CRUD.
        private IFrameBounds _boundBounds;
        private KeyTrack[] _activeTracks = Array.Empty<KeyTrack>();
        private int _dataVersion;

        private bool IsAudioBound => _boundAudioId.IsValid();
        private bool IsBound => _boundObjectId.IsValid() || IsAudioBound;

        // "local-timeline-content" wraps the whole toolbar+scrollviews block (see EditorScreen.uxml's
        // "Local" tab) - swapped out for _placeholder whenever nothing is bound, see UpdateBoundVisibility.
        private readonly VisualElement _content;
        private readonly VisualElement _placeholder;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;
        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public LocalTimelineView(GameData gameData, KeySelectionService keySelection, SelectionService selection,
            AudioSelectionService audioSelection, EditorSettings settings, KeybindingsService keybindings,
            LevelEditor levelEditor, OperationPool operationPool, PlayData playData, PlayerService playerService,
            VisualElement root)
            : base(keybindings, settings.TimelineConfig, root)
        {
            _gameData = gameData;
            _keySelection = keySelection;
            _selection = selection;
            _audioSelection = audioSelection;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playData = playData;
            _playerService = playerService;
            _keybindings = keybindings;

            _frameLinesDrawer = new FrameLinesDrawer(settings.FrameLinesDrawerConfig);
            _laneLinesDrawer = new LaneLinesDrawer(settings.LocalLaneLinesDrawerConfig);
            _itemsDrawer = new TimelineItemsDrawer(settings.LocalTimelineItemsDrawerConfig, this);
            _frameTextDrawer = new FrameTextDrawer(settings.FrameTextDrawerConfig);
            _laneTextDrawer = new LaneTextDrawer(settings.LocalLaneTextDrawerConfig, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.TimeArrowDrawerConfig, 0);

            _content = Root.Q<VisualElement>("local-timeline-content");
            _placeholder = Root.Q<VisualElement>("local-timeline-placeholder");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupBinding();
            SetupKeySelection();
            SetupTimeArrowSync();

            SetLaneRange(0, 1); // placeholder until an object/audio track is bound
            UpdateBoundVisibility(); // nothing bound yet at startup - show the placeholder, not an empty timeline
        }

        /// <summary> Swaps the whole timeline (toolbar + scrollviews) for a "Select something" placeholder while nothing is bound. </summary>
        private void UpdateBoundVisibility()
        {
            _content.style.display = IsBound ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = IsBound ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // ==================== Bind / Unbind (single selected object OR audio track) ====================

        private void SetupBinding()
        {
            _selection.OnAdd.Subscribe(OnObjectSelected).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnObjectDeselected).AddTo(Disposables);
            _audioSelection.OnAdd.Subscribe(OnAudioTrackSelected).AddTo(Disposables);
            _audioSelection.OnRemove.Subscribe(OnAudioTrackDeselected).AddTo(Disposables);

            // Any edit (this object's/track's own fields, OR a keyframe CRUD op from this same
            // view) can change which keyframes exist вЂ” full rebuild, same policy as GlobalTimelineView.
            _levelEditor.AnyApplied.Subscribe(_ =>
            {
                if (IsBound) RebuildTracks();
            }).AddTo(Disposables);
            _playerService.LevelInitialized.Subscribe(_ =>
            {
                if (IsBound) RebuildTracks();
            }).AddTo(Disposables);
        }

        private void OnObjectSelected(ObjectId objectId)
        {
            if (_gameData.Level == null || !_gameData.Level.Game.Objects.TryGetValue(objectId, out var obj)) return;

            _audioSelection.DeselectAll(); // mutual exclusion - only one domain's tracks shown at once

            _boundObjectId = objectId;
            _boundObject = obj;
            _boundBounds = obj;
            _activeTracks = GetTracksFor(obj);

            SetLaneRange(0, _activeTracks.Length);
            RebuildTracks();
            UpdateBoundVisibility();
        }
        private void OnObjectDeselected(ObjectId objectId)
        {
            if (objectId != _boundObjectId) return;

            _boundObjectId = ObjectId.Null;
            _boundObject = null;
            ClearBoundTracks();
        }

        private void OnAudioTrackSelected(AudioId audioId)
        {
            var track = FindAudioTrack(audioId);
            if (track == null) return;

            _selection.DeselectAll(); // mutual exclusion - only one domain's tracks shown at once

            _boundAudioId = audioId;
            _boundAudioTrack = track;
            _boundBounds = track;
            _activeTracks = AudioTracks;

            SetLaneRange(0, _activeTracks.Length);
            RebuildTracks();
            UpdateBoundVisibility();
        }
        private void OnAudioTrackDeselected(AudioId audioId)
        {
            if (audioId != _boundAudioId) return;

            _boundAudioId = AudioId.Null;
            _boundAudioTrack = null;
            ClearBoundTracks();
        }

        private void ClearBoundTracks()
        {
            _boundBounds = null;
            _activeTracks = Array.Empty<KeyTrack>();

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();
            unchecked { _dataVersion++; }

            SetLaneRange(0, 1);
            _timeArrowDrawer.MaxFrame = 0;
            UpdateBoundVisibility();
        }

        private static KeyTrack[] GetTracksFor(RectObject obj) => obj switch
        {
            TextureObject => TextureTracks,
            TextObject => TextTracks,
            _ => RectTracks, // RectObject / EffectObject вЂ” base tracks only (EffectInstancesGroup has no keyframe tracks yet)
        };

        private LevelTrack FindAudioTrack(AudioId audioId)
        {
            if (_gameData.Level == null) return null;
            return _gameData.Level.Audio.Tracks.GetValueOrDefault(audioId);
        }

        /// <summary> [0, EndFrame - StartFrame] вЂ” the bound thing's own local duration (via IFrameBounds), clamped to at least 1 frame. </summary>
        private int GetBoundDurationFrames() => Mathf.Max(_boundBounds.EndFrame - _boundBounds.StartFrame, FrameRules.MinFrameLength);

        // ==================== Rebuild (one TimelineItem per existing keyframe) ====================

        private void RebuildTracks()
        {
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();

            if (!IsBound || !_gameData.LevelState.Initialized)
            {
                unchecked { _dataVersion++; }
                return;
            }

            // +PointWidthFrames of scroll-content padding, NOT reflected in _timeArrowDrawer.MaxFrame
            // or anywhere else (grid lines, frame labels, arrow all stay exactly [0, duration]) - a
            // point is drawn centered on its frame (StartX = Frame - PointWidthFrames/2, see below),
            // so a point sitting exactly at frame 0 or at the last frame visually overhangs past the
            // scroll content's own [0, duration] bounds by half a point width. Without this padding,
            // at "fit all frames" zoom the content width lands EXACTLY on the viewport width - a
            // razor's-edge case where the ScrollView's own "does this need a scrollbar" boundary
            // jitters a pixel or two on relayout, and that same x=0 boundary is also exactly where
            // the frame-0 point gets clipped - so the jitter reads as the point flickering in/out of
            // view. Padding the content width unambiguously past the viewport makes that boundary
            // decision stable; the frame-0/last-frame point still renders half-clipped at the edge
            // (by design, not a bug), just without the flicker.
            SetSizeHorizontal(GetBoundDurationFrames() + Mathf.CeilToInt(PointWidthFrames));
            _timeArrowDrawer.MaxFrame = GetBoundDurationFrames();

            var nextId = 0;
            for (var lane = 0; lane < _activeTracks.Length; lane++)
            {
                var track = _activeTracks[lane];
                CollectFramesForTrack(track, _frameBuffer);

                foreach (var frame in _frameBuffer)
                {
                    var id = nextId++;
                    var item = new TimelineItem(id, frame - PointWidthFrames * 0.5f, PointWidthFrames, lane);
                    var keyId = IsAudioBound ? new KeyId(_boundAudioId, track, frame) : new KeyId(_boundObjectId, track, frame);
                    _items[id] = item;
                    AddTimelineItem(item);
                    BindItem(id, keyId);

                    // Local ids are ephemeral - regenerated from scratch on every rebuild (any
                    // Add/Remove/Move, including Undo/Redo, triggers a full RebuildTracks via
                    // LevelEditor.AnyApplied), so a given numeric id can end up pointing at a
                    // completely different keyframe than before. TimelineItemsDrawer._selectedIds
                    // is keyed by that same ephemeral id and never learns about the remapping on
                    // its own, so without this explicit resync a stale :checked could bleed onto
                    // an unrelated point - e.g. Undo-ing a deleted keyframe brings it back with a
                    // freshly (re)assigned id that happens to match one still marked selected from
                    // before it was removed, even though KeySelectionService was never told to
                    // (re)select it.
                    _itemsDrawer.SetItemSelected(id, _keySelection.IsSelected(keyId));
                }
            }

            unchecked { _dataVersion++; }
        }

        private void CollectFramesForTrack(KeyTrack track, List<int> buffer)
        {
            buffer.Clear();
            ref var levelState = ref _gameData.LevelState;

            if (IsAudioBound)
            {
                switch (track)
                {
                    case KeyTrack.Volume: CollectFrames(levelState.Audio.VolumeStates, _boundAudioId, buffer); break;
                    case KeyTrack.StereoPan: CollectFrames(levelState.Audio.StereoPanStates, _boundAudioId, buffer); break;
                    default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
                }
                return;
            }

            switch (track)
            {
                case KeyTrack.Position: CollectFrames(levelState.Instances.Positions, _boundObjectId, buffer); break;
                case KeyTrack.Rotation: CollectFrames(levelState.Instances.Rotations, _boundObjectId, buffer); break;
                case KeyTrack.Scale: CollectFrames(levelState.Instances.Scales, _boundObjectId, buffer); break;
                case KeyTrack.Size: CollectFrames(levelState.Instances.Sizes, _boundObjectId, buffer); break;
                case KeyTrack.AnchorMin: CollectFrames(levelState.Instances.AnchorsMin, _boundObjectId, buffer); break;
                case KeyTrack.AnchorMax: CollectFrames(levelState.Instances.AnchorsMax, _boundObjectId, buffer); break;
                case KeyTrack.Pivot: CollectFrames(levelState.Instances.Pivots, _boundObjectId, buffer); break;
                case KeyTrack.Color:
                    if (_boundObject is TextureObject) CollectFrames(levelState.TextureInstances.ColorStates, _boundObjectId, buffer);
                    else CollectFrames(levelState.TextInstances.ClrStates, _boundObjectId, buffer);
                    break;
                case KeyTrack.UV: CollectFrames(levelState.TextureInstances.UVStates, _boundObjectId, buffer); break;
                case KeyTrack.FontSize: CollectFrames(levelState.TextInstances.FontSizeStates, _boundObjectId, buffer); break;
                default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
            }
        }
        private static void CollectFrames<TKey, TKeyState>(NativeListedHashMap<TKey, TKeyState> group, TKey key, List<int> buffer)
            where TKey : unmanaged, IEquatable<TKey>
            where TKeyState : unmanaged, BH.Core.Models.Interfaces.IKeyframeState
        {
            if (!group.TryGetSlice(key, out var slice)) return;
            for (var i = 0; i < slice.Length; i++)
                buffer.Add(slice[i].GetFrame());
        }

        private void BindItem(int id, KeyId keyId)
        {
            _bindings.Bind(id, keyId);
            _keyIdToTimelineId[keyId] = id;
        }

        // ==================== Selection (KeySelectionService, not SelectionService) ====================

        private void SetupKeySelection()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnPointClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(OnEmptyLaneClicked).AddTo(Disposables);
            _itemsDrawer.ItemRightClicked.Subscribe(OnPointRightClicked).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);
            _keySelection.OnAdd.Subscribe(OnKeySelectionAdd).AddTo(Disposables);
            _keySelection.OnRemove.Subscribe(OnKeySelectionRemove).AddTo(Disposables);
        }

        // Vertical drag is disabled at the drawer level (EditorSettings.LocalTimelineItemsDrawerConfig
        // .allowVerticalDrag = false) - lanes here are field tracks, not something a keyframe can
        // move between - so drag.deltaLane is always 0 here and only Frame ever needs applying.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (!IsBound || drag.deltaFrame == 0) return;
            var duration = GetBoundDurationFrames();

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var keyId)) continue;

                var newFrame = Mathf.Clamp(keyId.Frame + drag.deltaFrame, FrameRules.MinFrame, duration);
                if (newFrame == keyId.Frame) continue;

                if (keyId.IsAudioKey)
                {
                    var audioOperation = (IAudioKeyframeOperation)_operationPool.Get(AudioKeyOperationTypes.GetStructural((KeyTrack)keyId.Track));
                    audioOperation.InitMove(keyId.AsAudioId, keyId.Frame, newFrame);
                    _levelEditor.Execute((LevelEditorOperation)audioOperation, _gameData);

                    if (audioOperation.MoveSkipped) continue;
                    _keySelection.Deselect(keyId);
                    _keySelection.Select(new KeyId(keyId.AsAudioId, keyId.Track, newFrame));
                    continue;
                }

                var operation = (IKeyframeOperation)_operationPool.Get(KeyOperationTypes.GetStructural((KeyTrack)keyId.Track, _boundObject));
                operation.InitMove(keyId.AsObjectId, keyId.Frame, newFrame);
                _levelEditor.Execute((LevelEditorOperation)operation, _gameData);

                // KeyId is (ObjectId, Track, Frame) - moving the frame changes identity, so
                // re-select the moved key at its new KeyId (mirrors InspectorKeyView.OnFrameChanged).
                if (operation.MoveSkipped) continue;
                _keySelection.Deselect(keyId);
                _keySelection.Select(new KeyId(keyId.AsObjectId, keyId.Track, newFrame));
            }
        }

        private void OnPointClicked(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            if (_keybindings.ShiftAction.IsPressed())
            {
                _keySelection.ToggleSelect(keyId);
            }
            else if (_keySelection.IsSelected(keyId))
            {
                // Clicking the already-selected key again deselects it instead of re-selecting
                // the same thing (a no-op plain DeselectAll+Select wouldn't visibly toggle off).
                _keySelection.Deselect(keyId);
            }
            else
            {
                _keySelection.DeselectAll();
                _keySelection.Select(keyId);
            }
        }
        private void OnPointRightClicked(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            ExecuteRemove((KeyTrack)keyId.Track, keyId.Frame);
            _keySelection.Deselect(keyId);
        }
        // Click on empty lane space -> add a new keyframe at that (frame, track), then select it.
        private void OnEmptyLaneClicked((float frame, int lane) click)
        {
            if (!IsBound) return;
            if (click.lane < 0 || click.lane >= _activeTracks.Length) return;

            var frame = Mathf.Clamp(Mathf.RoundToInt(click.frame), FrameRules.MinFrame, GetBoundDurationFrames());
            var track = _activeTracks[click.lane];
            var keyId = IsAudioBound ? new KeyId(_boundAudioId, track, frame) : new KeyId(_boundObjectId, track, frame);

            if (_keyIdToTimelineId.ContainsKey(keyId)) return; // already a key there

            ExecuteAdd(track, frame);

            _keySelection.DeselectAll();
            _keySelection.Select(keyId);
        }

        private void OnKeySelectionAdd(KeyId key)
        {
            if (_keyIdToTimelineId.TryGetValue(key, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }
        private void OnKeySelectionRemove(KeyId key)
        {
            if (_keyIdToTimelineId.TryGetValue(key, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // ==================== Keyframe CRUD (one OpKeyXxx per track, see GameEditor.Operations.Keyframes) ====================

        private void ExecuteAdd(KeyTrack track, int frame)
        {
            if (IsAudioBound)
            {
                var audioOperation = _operationPool.Get(AudioKeyOperationTypes.GetStructural(track));
                ((IAudioKeyframeOperation)audioOperation).InitAdd(_boundAudioId, frame);
                _levelEditor.Execute(audioOperation, _gameData);
                return;
            }

            var operation = _operationPool.Get(KeyOperationTypes.GetStructural(track, _boundObject));
            ((IKeyframeOperation)operation).InitAdd(_boundObjectId, frame);
            _levelEditor.Execute(operation, _gameData);
        }
        private void ExecuteRemove(KeyTrack track, int frame)
        {
            if (IsAudioBound)
            {
                var audioOperation = _operationPool.Get(AudioKeyOperationTypes.GetStructural(track));
                ((IAudioKeyframeOperation)audioOperation).InitRemove(_boundAudioId, frame);
                _levelEditor.Execute(audioOperation, _gameData);
                return;
            }

            var operation = _operationPool.Get(KeyOperationTypes.GetStructural(track, _boundObject));
            ((IKeyframeOperation)operation).InitRemove(_boundObjectId, frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // ==================== Time cursor <-> PlayData (same pattern as GlobalTimelineView) ====================

        private const int TimeSyncIntervalMs = 33;

        private void SetupTimeArrowSync()
        {
            _timeArrowDrawer.CurrentFrameChanged.Subscribe(OnArrowFrameChanged).AddTo(Disposables);

            var scheduled = Root.schedule.Execute(SyncArrowFromPlayData).Every(TimeSyncIntervalMs);
            Disposable.Create(() => scheduled.Pause()).AddTo(Disposables);

            SyncArrowFromPlayData();
        }

        // The arrow here is drawn in the SAME local frame-space as everything else on this
        // timeline ([0, EndFrame - StartFrame], see RebuildTracks/GetBoundDurationFrames) -
        // PlayData.timeLevel is always a GLOBAL level time, so it has to be converted through
        // the bound object's/audio track's own StartFrame each way, same as the runtime itself
        // does (see FrameMath.GetGlobalFloat2 -> FrameUtils.ToLocalFrame/ToGlobalFrame).
        private void OnArrowFrameChanged(int frame)
        {
            if (_gameData.Level == null || !IsBound) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var localFrame = math.clamp(frame, 0, GetBoundDurationFrames()); // FrameUtils.AssertFrame rejects negatives
            var globalFrame = FrameUtils.ToGlobalFrame(localFrame, _boundBounds.StartFrame);
            _playData.timeLevel = globalFrame / (float)framerate;
        }
        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null || !IsBound) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var globalFrame = (int)math.round(_playData.timeLevel * framerate);
            var boundStartFrame = _boundBounds.StartFrame;
            // ToLocalFrame asserts its RESULT (frame - startFrame) isn't negative, so the global
            // playhead has to be clamped up to the bound thing's own StartFrame BEFORE the
            // subtraction whenever the playhead sits earlier than its clip - clamping the local
            // frame afterwards (as done below for the upper bound) is too late, it would still
            // throw first. Mirrors OnArrowFrameChanged's pre-clamp for the opposite conversion.
            var clampedGlobalFrame = math.max(globalFrame, boundStartFrame);
            var frame = math.clamp(FrameUtils.ToLocalFrame(clampedGlobalFrame, boundStartFrame), 0, GetBoundDurationFrames());
            if (frame == _timeArrowDrawer.CurrentFrame) return;

            _timeArrowDrawer.SetFrame(frame);
        }

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);
        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);
        string ITimelineItemsSource.GetItemText(int id) => string.Empty; // points don't show inline text in this pass

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;
        string ITimelineLaneSource.GetLaneText(int lane)
            => lane >= 0 && lane < _activeTracks.Length ? _activeTracks[lane].ToString() : string.Empty;

        // ==================== ITimelineKeyNavigation (InspectorKeyView's prev/next keyframe buttons) ====================

        public bool TryGetNeighborKey(KeyId current, int direction, out KeyId neighbor)
        {
            neighbor = default;
            if (!_keyIdToTimelineId.TryGetValue(current, out var currentId) || !_items.TryGetValue(currentId, out var currentItem))
                return false;

            var currentFrame = currentItem.StartX + PointWidthFrames * 0.5f;
            var found = false;
            var bestFrame = 0f;
            var bestKeyId = default(KeyId);

            foreach (var pair in _items)
            {
                if (pair.Key == currentId || pair.Value.Lane != currentItem.Lane) continue;
                if (!_bindings.TryGet(pair.Key, out var keyId)) continue;

                var frame = pair.Value.StartX + PointWidthFrames * 0.5f;
                if (direction < 0 ? frame >= currentFrame : frame <= currentFrame) continue;

                if (!found || (direction < 0 ? frame > bestFrame : frame < bestFrame))
                {
                    found = true;
                    bestFrame = frame;
                    bestKeyId = keyId;
                }
            }

            if (found) neighbor = bestKeyId;
            return found;
        }

        public bool TryFocusKey(KeyId key)
        {
            if (!_keyIdToTimelineId.TryGetValue(key, out var id) || !_items.TryGetValue(id, out var item)) return false;

            Focus(Mathf.RoundToInt(item.StartX + PointWidthFrames * 0.5f));
            FocusLane(item.Lane);
            return true;
        }
    }
}
