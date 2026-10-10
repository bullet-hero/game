using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.Shared.Localization;
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Keyframe timeline of ONE bound RectObject or audio LevelTrack (mutually exclusive). Lanes are
    /// KeyTrack fields, items point markers.
    /// </summary>
    public class LocalTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource,
        ITimelineKeyNavigation, ITimelineMarkerSource
    {
        // A point is a very narrow clip centered on its Frame (StartX = Frame - PointWidthFrames/2).
        private const float PointWidthFrames = 1f;

        private static readonly KeyTrack[] RectTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
        };

        private static readonly KeyTrack[] ShapeTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot, KeyTrack.Color, KeyTrack.UV,
        };

        private static readonly KeyTrack[] TextTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot, KeyTrack.Color, KeyTrack.FontSize,
            KeyTrack.Fillment, KeyTrack.Appearing,
        };

        private static readonly KeyTrack[] AudioTracks =
        {
            KeyTrack.Volume, KeyTrack.StereoPan,
        };

        private readonly GameData _gameData;
        private readonly KeySelectionService _keySelection;
        private readonly SelectionService _selection;
        private readonly AudioSelectionService _audioSelection;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly EditorPanelsService _panels;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;
        private readonly MarkersDrawer _markersDrawer;
        private readonly BeatGridDrawer _beatGridDrawer;
        private readonly TimelineMarqueeDrawer _marqueeDrawer;
        private readonly TimelineBeatBinding _beats;
        private readonly TimelineBarIndex _barIndex;
        private readonly TimelineTimeFormatBinding _timeFormat;

        // Markers are LEVEL-global, this timeline is not - rebased into the bound thing's own span
        // and clipped to it, so only the ones the selected object actually spans are drawn (see
        // RebuildMarkers). Same conversion CollectSnapFrames already does for snap candidates.
        private readonly List<TimelineMarker> _markers = new();

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<KeyId> _bindings = new();
        private readonly Dictionary<KeyId, int> _keyIdToTimelineId = new();
        private readonly List<int> _frameBuffer = new();

        private ObjectId _boundObjectId = ObjectId.Null;
        private RectObject _boundObject;
        private AudioId _boundAudioId = AudioId.Null;

        private LevelTrack _boundAudioTrack;

        // One IFrameBounds (RectObject and LevelTrack both implement it) for frame-range math, so that math
        // needs no IsAudioBound branch of its own.
        private IFrameBounds _boundBounds;
        private readonly FrameSpanContextService _spanContext;
        private readonly ILocalizedText _text;
        private KeyTrack[] _activeTracks = Array.Empty<KeyTrack>();

        private int _dataVersion;

        // Per-LANE flag, recomputed every RebuildTracks, drives GetItemTint: tinted = still what the
        // template says (inherited), not overridden. Rule: PrefabTintRules.IsTrackInherited
        // (Docs/Editor/PREFAB_MODE.md). Never true for audio.
        private bool[] _laneIsPrefabRelated = Array.Empty<bool>();

        private bool IsAudioBound => _boundAudioId.IsValid();

        // ObjectId.PrefabRoot is a reserved address, not IsValid(), and still a BOUND object
        // (Docs/Editor/PREFAB_MODE.md).
        private bool IsObjectBound => _boundObjectId.IsValid() || _boundObjectId == ObjectId.PrefabRoot;
        private bool IsBound => IsObjectBound || IsAudioBound;

        // "local-timeline-content" wraps the whole toolbar+scrollviews block (see EditorScreen.uxml's
        // "Local" tab) - swapped out for _placeholder whenever nothing is bound, see UpdateBoundVisibility.
        private readonly VisualElement _content;
        private readonly VisualElement _placeholder;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;

        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public LocalTimelineView(GameData gameData, KeySelectionService keySelection, SelectionService selection,
            AudioSelectionService audioSelection, EditorSettings settings, KeybindingsService keybindings,
            MultiSelectModeService multiSelectMode,
            TimelineToolModeService toolMode, LevelEditor levelEditor, OperationPool operationPool,
            PlayData playData, PlayerService playerService, ContextMenuView contextMenu,
            EditorAvatarService avatar, EditorPanelsService panels, FrameSpanContextService spanContext,
            ILocalizedText text, PlayheadScrubTracker scrubTracker, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar, settings.Timeline.LocalConfig,
                settings.Timeline,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx,
                gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _gameData = gameData;
            _keySelection = keySelection;
            _selection = selection;
            _audioSelection = audioSelection;
            _editorSettings = settings;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playData = playData;
            _playerService = playerService;
            _multiSelectMode = multiSelectMode;
            _panels = panels;
            _spanContext = spanContext;
            _text = text;

            // Rebased into the bound thing's own span, exactly like the markers above it: a beat the
            // selection cannot reach does not exist on this timeline.
            _beats = new TimelineBeatBinding(gameData, toolMode);
            _barIndex = new TimelineBarIndex(_beats);
            _timeFormat = new TimelineTimeFormatBinding(gameData);

            _frameLinesDrawer = new FrameLinesDrawer(settings.Timeline.FrameLines, _timeFormat, _barIndex);
            _laneLinesDrawer = new LaneLinesDrawer(settings.Timeline.LocalLaneLines);
            _itemsDrawer = new TimelineItemsDrawer(settings.Timeline.LocalItems, this,
                edgeScrollDelaySeconds: settings.Timeline.EdgeScrollDelaySeconds)
            {
                // Every item here is a point, so no IsPointItem predicate - see PointWidthPx.
                PointWidthPx = settings.Timeline.LocalItems.laneHeight,
            };
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat, _barIndex);
            _laneTextDrawer = new LaneTextDrawer(settings.Timeline.LocalLaneText, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.Timeline.TimeArrow, FrameRules.MinFrame);
            Disposables.Add(scrubTracker.Bind(this, _timeArrowDrawer));
            _markersDrawer = new MarkersDrawer(settings.Timeline.Markers, this);

            _beatGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _beats);

            // LocalItems, which is this tab's own config for the reason its header records - the
            // shared one is 24 and these lanes are 26.
            _marqueeDrawer = new TimelineMarqueeDrawer(settings.Timeline.Marquee
                .WithGrid(settings.Timeline.LocalItems.pixelsPerFrame,
                    settings.Timeline.LocalItems.laneHeight));

            _content = Root.Q<VisualElement>("local-timeline-content");
            _placeholder = Root.Q<VisualElement>("local-timeline-placeholder");
        }

        protected override ITimelineTimeFormatSource TimeFormat => _timeFormat;

        // HALF A NOTCH, because these lanes are the shortest in the editor and a full one walked past
        // whole groups of tracks at a time. It is the rung this timeline reads the wheel at; the
        // pinch, the scrollbar and the keyboard are untouched by it.
        protected override float WheelScrollScale => 0.5f;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Same registration order (= z-order) as LevelTimelineView - see its own comment.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_beatGridDrawer);
            RegisterDrawer(_markersDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            RegisterMarquee(_marqueeDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            // The lane labels are rewritten only when the lane version moves (LaneTextDrawer), so a
            // language switch has to move it or the old language stays on screen until the next edit.
            _text.LanguageChanged.Subscribe(_ =>
            {
                _dataVersion++;
                MarkDirty();
            }).AddTo(Disposables);

            SetupBinding();
            SetupKeySelection();
            SetupSnapping();
            SetupTimeArrowSync();

            SetLaneRange(0, 1); // placeholder until an object/audio track is bound
            UpdateBoundVisibility(); // nothing bound yet at startup - show the placeholder, not an empty timeline
        }

        /// <summary> Swaps the whole timeline (button row + scrollviews) for a "Select something"
        /// placeholder while nothing is bound. The button row is a SIBLING of the content now, so it
        /// needs hiding explicitly - left alone it floats over the placeholder. </summary>
        private void UpdateBoundVisibility()
        {
            _content.style.display = IsBound ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = IsBound ? DisplayStyle.None : DisplayStyle.Flex;
            SetChromeVisible(IsBound);

            // Prefab Mode has no live preview, so no clock to scrub: the arrow follows the mode on every
            // bind.
            _timeArrowDrawer.Visible = _gameData.ActivePrefabId == null;
        }

        // ==================== Bind / Unbind (single selected object OR audio track) ====================

        private void SetupBinding()
        {
            _selection.OnAdd.Subscribe(OnObjectSelected).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnObjectDeselected).AddTo(Disposables);
            _audioSelection.OnAdd.Subscribe(OnAudioTrackSelected).AddTo(Disposables);
            _audioSelection.OnRemove.Subscribe(OnAudioTrackDeselected).AddTo(Disposables);

            // Any edit (this object's/track's own fields, OR a keyframe CRUD op from this same
            // view) can change which keyframes exist вЂ” full rebuild, same policy as LevelTimelineView.
            _levelEditor.AnyApplied.Subscribe(_ => RebuildOrDefer()).AddTo(Disposables);
            _playerService.LevelInitialized.Subscribe(_ =>
            {
                if (IsBound) RebuildTracks();
            }).AddTo(Disposables);
        }

        private void OnObjectSelected(ObjectId objectId)
        {
            if (_gameData.Level == null) return;
            // TryGetObject, not Objects[..]: ObjectId.PrefabRoot is a FIELD of the template (Prefab.Root).
            if (!_gameData.ActiveObjectScope.TryGetObject(objectId, out var obj)) return;

            BindObjectImpl(objectId, obj);
        }

        private void OnObjectDeselected(ObjectId objectId)
        {
            if (objectId != _boundObjectId) return;

            _boundObjectId = ObjectId.Null;
            _boundObject = null;
            ClearBoundTracks();
        }

        private void BindObjectImpl(ObjectId objectId, RectObject obj)
        {
            // Re-adding the already bound id is not a new binding: it would wipe the keyframe selection.
            if (_boundObjectId == objectId) return;

            _audioSelection.DeselectAll(); // mutual exclusion - only one domain's tracks shown at once
            _keySelection.DeselectAll(); // the previously bound thing's keyframe selection is now stale

            _boundObjectId = objectId;
            _boundObject = obj;
            _boundBounds = obj;
            _activeTracks = GetTracksFor(obj);

            SetLaneRange(0, _activeTracks.Length);
            RebuildTracks();
            UpdateBoundVisibility();
        }

        // See _laneIsPrefabRelated's own doc comment for the three cases. Called once per lane from
        // RecomputeLaneTints (RebuildTracks), not cached beyond that - stays live across edits.
        private bool ComputeLaneIsPrefabRelated(KeyTrack track, PlacementOwnerIndex owners)
        {
            if (IsAudioBound) return false;

            return PrefabTintRules.IsTrackInherited(_gameData.ActiveObjectScope, _boundObjectId,
                _boundObject, track, owners);
        }

        private void RecomputeLaneTints()
        {
            if (_laneIsPrefabRelated.Length != _activeTracks.Length)
                _laneIsPrefabRelated = new bool[_activeTracks.Length];
            // One owner index for every lane - each lane's question is the same scope-wide lookup.
            var owners = IsAudioBound ? null : _levelEditor.GetPlacementOwners(_gameData.ActiveObjectScope);
            for (var lane = 0; lane < _activeTracks.Length; lane++)
                _laneIsPrefabRelated[lane] = ComputeLaneIsPrefabRelated(_activeTracks[lane], owners);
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
            _laneIsPrefabRelated = Array.Empty<bool>();

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();
            _markers.Clear();
            _beats.Clear();
            unchecked
            {
                _dataVersion++;
            }

            SetLaneRange(0, 1);
            // The horizontal size has to be reset with the rest of it: it is not recomputed until
            // something is bound again, so without this an unbound timeline goes on drawing a ruler
            // as long as whatever was bound last.
            SetSizeHorizontal(FrameRules.MinFrameDuration,
                startPadFrames: Mathf.CeilToInt(PointWidthFrames),
                endPadFrames: Mathf.CeilToInt(PointWidthFrames));
            _timeArrowDrawer.MaxFrame = FrameRules.MinFrame;
            UpdateBoundVisibility();
        }

        private static KeyTrack[] GetTracksFor(RectObject obj) => obj switch
        {
            ShapeObject => ShapeTracks,
            TextObject => TextTracks,
            _ => RectTracks, // RectObject / EffectObject вЂ” base tracks only (EffectInstancesGroup has no keyframe tracks yet)
        };

        private LevelTrack FindAudioTrack(AudioId audioId)
        {
            if (_gameData.Level == null) return null;
            return _gameData.Level.Audio.Tracks.GetValueOrDefault(audioId);
        }

        // An anchored edge follows the parent and a template root has no authored span of its own:
        // FrameSpanContextService.GetShownSpan answers both.
        private FrameSpan ShownSpan()
        {
            // An audio track has no parent to follow and is not an object at all.
            if (_boundObject == null) return _boundBounds.Span;

            return _spanContext.GetShownSpan(_boundObject);
        }

        /// <summary> The bound thing's own duration as the editor shows it, never below one frame. </summary>
        private int GetBoundDurationFrames() => ShownSpan().FrameDuration;

        // ==================== Snapping ====================

        // Edges and Scissors are unsupported here (and their buttons are display:none in this tab): a
        // clip on this timeline is one keyframe - a point with no span to resize and no content of
        // its own to slip. Snapping still applies, to the ordinary keyframe move drag.
        private void SetupSnapping()
        {
            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;
        }

        protected override void OnBeatGridChanged()
        {
            RebuildMarkers();
            MarkDirty();
        }

        // Everything is in the bound thing's LOCAL frame space; the beat grid arrives already rebased
        // (RebuildMarkers), so the drawn grid and the snapped one agree.
        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer); // the arrow is already local, see OnArrowFrameChanged
            if (!IsBound || _gameData.Level == null) return;

            TimelineSnapMath.AddCandidate(buffer, FrameRules.LastFrameOf(GetBoundDurationFrames()));

            var span = ShownSpan(); // the same frame space RebuildMarkers rebases into
            var markers = _gameData.Level.Game.Events.Markers;
            for (var i = 0; i < markers.Count; i++)
            {
                if (!span.Contains(markers[i].Frame)) continue;
                TimelineSnapMath.AddCandidate(buffer, span.ToLocalFrame(markers[i].Frame));
            }

            _beats.CollectSnapFrames(buffer);
        }

        // ==================== Markers ====================

        // Level-global marker frames -> this timeline's local space, dropping what the bound thing doesn't
        // span. No Prefab Mode branch: EnterPrefabMode deselects and selection is refused there. Mirrors
        // CollectSnapFrames.
        private void RebuildMarkers()
        {
            // Guarded on IsBound too: OnBeatGridChanged calls this with nothing bound, where _boundBounds
            // is null.
            if (_gameData.Level == null || !IsBound || _boundBounds == null)
            {
                _markers.Clear();
                _beats.Clear();
                return;
            }

            // ShownSpan(), not the authored one: a template root's authored span is the empty default, and
            // an anchored end is the parent's edge - the frame space the ruler is sized in.
            var bound = ShownSpan();
            _beats.RebuildLocal(bound);
            TimelineMarkerMath.CollectLocal(_gameData.Level.Game.Events.Markers, bound, _markers);
        }

        // ==================== Rebuild (one TimelineItem per existing keyframe) ====================

        protected override void RebuildData()
        {
            RefreshBoundObject();
            if (IsBound) RebuildTracks();
        }

        // An edit can REPLACE or REMOVE the bound object with the selection unchanged (type change, delete)
        // and nothing re-announces it (OnReaffirm is visual only), so every rebuild re-reads the binding
        // from the id.

        /// <summary> Re-reads the bound object by id: unbinds when it is gone, rebinds its tracks when
        /// the instance was replaced. Audio bindings are left alone. </summary>
        private void RefreshBoundObject()
        {
            if (!IsObjectBound) return;

            var scope = _gameData.ActiveObjectScope;
            if (scope == null || !scope.TryGetObject(_boundObjectId, out var obj))
            {
                OnObjectDeselected(_boundObjectId);
                return;
            }

            if (ReferenceEquals(obj, _boundObject)) return;

            _boundObject = obj;
            _boundBounds = obj;
            _activeTracks = GetTracksFor(obj);
            SetLaneRange(0, _activeTracks.Length);
        }

        private void RebuildTracks()
        {
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();

            if (!IsBound || !_gameData.LevelState.Initialized)
            {
                _markers.Clear();
                _beats.Clear();
                unchecked
                {
                    _dataVersion++;
                }

                return;
            }

            RecomputeLaneTints();
            RebuildMarkers();

            // +PointWidthFrames of scroll padding at the end, NOT in _timeArrowDrawer.MaxFrame: a point on
            // the last frame overhangs by half its width, and a content width EXACTLY the viewport's makes
            // the scrollbar jitter. Mirrored before the first frame via BaseTimelineView.StartPadFrames.
            SetSizeHorizontal(GetBoundDurationFrames(),
                startPadFrames: Mathf.CeilToInt(PointWidthFrames),
                endPadFrames: Mathf.CeilToInt(PointWidthFrames));
            _timeArrowDrawer.MaxFrame = FrameRules.LastFrameOf(GetBoundDurationFrames());

            var nextId = 0;
            for (var lane = 0; lane < _activeTracks.Length; lane++)
            {
                var track = _activeTracks[lane];
                CollectFramesForTrack(track, _frameBuffer);

                foreach (var frame in _frameBuffer)
                {
                    var id = nextId++;
                    var item = new TimelineItem(id, frame - PointWidthFrames * 0.5f, PointWidthFrames, lane);
                    var keyId = IsAudioBound
                        ? new KeyId(_boundAudioId, track, frame)
                        : new KeyId(_boundObjectId, track, frame);
                    _items[id] = item;
                    BindItem(id, keyId);

                    // Local ids are ephemeral: regenerated on every rebuild (Add/Remove/Move, Undo/Redo),
                    // so a number can name another keyframe. TimelineItemsDrawer._selectedIds never learns
                    // of that, hence this resync, or a stale :checked bleeds onto an unrelated point.
                    _itemsDrawer.SetItemSelected(id, _keySelection.IsSelected(keyId));
                }
            }

            RebuildTimeline(_items.Values);

            unchecked
            {
                _dataVersion++;
            }
        }

        private void CollectFramesForTrack(KeyTrack track, List<int> buffer)
        {
            buffer.Clear();

            if (IsAudioBound)
            {
                ref var levelState = ref _gameData.LevelState;
                switch (track)
                {
                    case KeyTrack.Volume: CollectFrames(levelState.Audio.VolumeStates, _boundAudioId, buffer); break;
                    case KeyTrack.StereoPan:
                        CollectFrames(levelState.Audio.StereoPanStates, _boundAudioId, buffer); break;
                    default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
                }

                return;
            }

            // A Prefab-scoped object has no LevelState entry (only a placement's materialized copy does),
            // so read frames off the SDK model's List<TKeyframe> fields, which every keyframe CRUD op keeps
            // current. Anything bound while ActivePrefabId is set is template-scoped.
            if (_gameData.ActivePrefabId != null)
            {
                CollectFramesFromModel(track, buffer);
                return;
            }

            ref var levelStateInstances = ref _gameData.LevelState;
            switch (track)
            {
                case KeyTrack.Position:
                    CollectFrames(levelStateInstances.Instances.Positions, _boundObjectId, buffer); break;
                case KeyTrack.Rotation:
                    CollectFrames(levelStateInstances.Instances.Rotations, _boundObjectId, buffer); break;
                case KeyTrack.Scale: CollectFrames(levelStateInstances.Instances.Scales, _boundObjectId, buffer); break;
                case KeyTrack.Size: CollectFrames(levelStateInstances.Instances.Sizes, _boundObjectId, buffer); break;
                case KeyTrack.AnchorMin:
                    CollectFrames(levelStateInstances.Instances.AnchorsMin, _boundObjectId, buffer); break;
                case KeyTrack.AnchorMax:
                    CollectFrames(levelStateInstances.Instances.AnchorsMax, _boundObjectId, buffer); break;
                case KeyTrack.Pivot: CollectFrames(levelStateInstances.Instances.Pivots, _boundObjectId, buffer); break;
                case KeyTrack.Color:
                    if (_boundObject is ShapeObject)
                        CollectFrames(levelStateInstances.ShapeInstances.ColorStates, _boundObjectId, buffer);
                    else CollectFrames(levelStateInstances.TextInstances.ClrStates, _boundObjectId, buffer);
                    break;
                case KeyTrack.UV:
                    CollectFrames(levelStateInstances.ShapeInstances.UVStates, _boundObjectId, buffer); break;
                case KeyTrack.FontSize:
                    CollectFrames(levelStateInstances.TextInstances.FontSizeStates, _boundObjectId, buffer); break;
                case KeyTrack.Fillment:
                    CollectFrames(levelStateInstances.TextInstances.FillmentStates, _boundObjectId, buffer); break;
                case KeyTrack.Appearing:
                    CollectFrames(levelStateInstances.TextInstances.AppearingStates, _boundObjectId, buffer); break;
                default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
            }
        }

        private static void CollectFrames<TKey, TKeyState>(NativeListedHashMap<TKey, TKeyState> group, TKey key,
            List<int> buffer)
            where TKey : unmanaged, IEquatable<TKey>
            where TKeyState : unmanaged, BH.Core.Models.Interfaces.IKeyframeState
        {
            if (!group.TryGetSlice(key, out var slice)) return;
            for (var i = 0; i < slice.Length; i++)
                buffer.Add(slice[i].GetFrame());
        }

        private void CollectFramesFromModel(KeyTrack track, List<int> buffer)
        {
            switch (track)
            {
                case KeyTrack.Position: CollectFramesList(_boundObject.Positions, buffer); break;
                case KeyTrack.Rotation: CollectFramesList(_boundObject.Rotations, buffer); break;
                case KeyTrack.Scale: CollectFramesList(_boundObject.Scales, buffer); break;
                case KeyTrack.Size: CollectFramesList(_boundObject.Sizes, buffer); break;
                case KeyTrack.AnchorMin: CollectFramesList(_boundObject.AnchorsMin, buffer); break;
                case KeyTrack.AnchorMax: CollectFramesList(_boundObject.AnchorsMax, buffer); break;
                case KeyTrack.Pivot: CollectFramesList(_boundObject.Pivots, buffer); break;
                case KeyTrack.Color:
                    if (_boundObject is ShapeObject texture) CollectFramesList(texture.Colors, buffer);
                    else if (_boundObject is TextObject text) CollectFramesList(text.Colors, buffer);
                    break;
                case KeyTrack.UV:
                    if (_boundObject is ShapeObject textureUV) CollectFramesList(textureUV.UVs, buffer);
                    break;
                case KeyTrack.FontSize:
                    if (_boundObject is TextObject textFont) CollectFramesList(textFont.FontSizes, buffer);
                    break;
                case KeyTrack.Fillment:
                    if (_boundObject is TextObject textFill) CollectFramesList(textFill.Fillments, buffer);
                    break;
                case KeyTrack.Appearing:
                    if (_boundObject is TextObject textAppear) CollectFramesList(textAppear.Appearings, buffer);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
            }
        }

        private static void CollectFramesList<TKeyframe>(List<TKeyframe> list, List<int> buffer)
            where TKeyframe : IFrame
        {
            foreach (var keyframe in list)
                buffer.Add(keyframe.Frame);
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
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);
            _keySelection.OnAdd.Subscribe(OnKeySelectionAdd).AddTo(Disposables);
            _keySelection.OnRemove.Subscribe(OnKeySelectionRemove).AddTo(Disposables);
        }

        // Vertical drag is disabled at the drawer level (EditorSettings.Timeline.LocalItems
        // .allowVerticalDrag = false) - lanes here are field tracks, not something a keyframe can
        // move between - so drag.deltaLane is always 0 here and only Frame ever needs applying.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (!IsBound || drag.deltaFrame == 0) return;
            var duration = GetBoundDurationFrames();

            // One drag is one undo step, re-selection included. Moves are collected first: MoveSkipped
            // (target frame occupied) is knowable only after the batch ran, and a skipped key must keep its
            // old KeyId.
            using var group = _levelEditor.BeginGroup(_operationPool, _gameData);
            var moves =
                new List<(IKeyframeOperation objectOp, IAudioKeyframeOperation audioOp, KeyId oldId, KeyId newId)>();

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var keyId)) continue;

                var newFrame = Mathf.Clamp(keyId.Frame + drag.deltaFrame, FrameRules.MinFrame, FrameRules.LastFrameOf(duration));
                if (newFrame == keyId.Frame) continue;

                if (keyId.IsAudioKey)
                {
                    var audioOperation =
                        (IAudioKeyframeOperation)group.Add(AudioKeyOperationTypes.GetStructural((KeyTrack)keyId.Track));
                    audioOperation.InitMove(keyId.AsAudioId, keyId.Frame, newFrame);
                    moves.Add((null, audioOperation, keyId, new KeyId(keyId.AsAudioId, keyId.Track, newFrame)));
                    continue;
                }

                // KeyId is (ObjectId, Track, Frame) - moving the frame changes identity, so
                // re-select the moved key at its new KeyId (mirrors InspectorKeyView.OnFrameChanged).
                var operation =
                    (IKeyframeOperation)group.Add(KeyOperationTypes.GetStructural((KeyTrack)keyId.Track, _boundObject));
                operation.InitMove(keyId.AsObjectId, keyId.Frame, newFrame);
                moves.Add((operation, null, keyId, new KeyId(keyId.AsObjectId, keyId.Track, newFrame)));
            }

            group.CommitAndReselectKeys(_keySelection, () =>
            {
                foreach (var move in moves)
                {
                    if (move.objectOp?.MoveSkipped ?? move.audioOp.MoveSkipped) continue;
                    _keySelection.Deselect(move.oldId);
                    _keySelection.Select(move.newId);
                }
            });
        }

        // A keyframe has no menu of its own (BaseTimelineView.OpenContextMenu): delete is Delete on the
        // selection. Marquee is the one place points-have-no-span does not reach: a box selects, it does
        // not edit.

        /// <summary> Selection and Marquee - a keyframe point has no span for Edges or Scissors. </summary>
        protected override TimelineToolModeMask SupportedModes
            => TimelineToolModeMask.Selection | TimelineToolModeMask.Marquee;

        protected override TimelineToolScope ToolScope => TimelineToolScope.Local;

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // THE SURFACE THE BOX EARNS THE MOST ON: frames by tracks, where a phrase of animation is a
        // rectangle of keyframes. Adds and never clears, like every other timeline's.
        protected override void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
            if (!IsBound) return;

            for (var i = 0; i < ids.Count; i++)
            {
                if (!_bindings.TryGet(ids[i], out var keyId)) continue;
                if (_keySelection.IsSelected(keyId)) continue;
                _keySelection.Select(keyId);
            }

            if (_keySelection.SelectedCount > 1) _multiSelectMode.Enter();

            // AFTER the selection, never before - see OnPointClicked for the whole of why.
            if (_keySelection.SelectedCount > 0) _panels.SetRightPanelTab(RightPanelTab.Keyframe);
        }

        protected override void ClearMarqueeSelection() => _keySelection.DeselectAll();

        protected override void CancelItemGestures() => _itemsDrawer.CancelGesture();

        protected override bool IsOverItem(float2 contentPosition)
            => _itemsDrawer.TryGetItemAt(contentPosition, out _);

        private void OnPointClicked(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            if (EditorInputRoles.ResolveSelectionClick(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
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

            // AFTER the selection, never before: the Keyframe tab is hidden while its placeholder is up
            // (PanelTabRequest, Docs/Editor/EDITOR_VIEWS.md). Gated on the key being selected: toggling OFF
            // opens nothing.
            if (_keySelection.IsSelected(keyId))
                _panels.SetRightPanelTab(RightPanelTab.Keyframe);
        }

        // Click on empty lane space -> add a new keyframe at that (frame, track), then select it.
        private void OnEmptyLaneClicked((float frame, int lane) click)
        {
            if (!IsBound) return;
            if (click.lane < 0 || click.lane >= _activeTracks.Length) return;

            var frame = Mathf.Clamp(TimelineItemGeometry.ToFrameCell(click.frame), FrameRules.MinFrame,
                FrameRules.LastFrameOf(GetBoundDurationFrames()));
            var track = _activeTracks[click.lane];
            var keyId = IsAudioBound ? new KeyId(_boundAudioId, track, frame) : new KeyId(_boundObjectId, track, frame);

            if (_keyIdToTimelineId.ContainsKey(keyId)) return; // already a key there

            ExecuteAdd(track, frame, keyId);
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

        // ==================== Arrow navigation (see BaseTimelineView) ====================

        // Lanes here are field tracks, so up/down crosses tracks and left/right walks the frames of
        // one - the same two moves InspectorKeyView's prev/next buttons make, now with the vertical
        // half ITimelineKeyNavigation deliberately never had (it navigates within ONE lane).
        protected override void CollectNavigationItems(List<TimelineItem> buffer)
        {
            foreach (var pair in _items)
                buffer.Add(pair.Value);
        }

        protected override void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
            foreach (var key in _keySelection.SelectedKeys)
            {
                // A key of the OTHER domain (an event key, or one belonging to a different bound
                // object) is simply not drawn here, so it contributes no origin.
                if (_keyIdToTimelineId.TryGetValue(key, out var id) && _items.TryGetValue(id, out var item))
                    buffer.Add(item);
            }
        }

        protected override void NavigateToItem(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            _keySelection.DeselectAll();
            _keySelection.Select(keyId);
        }

        // ==================== Keyframe CRUD (one OpKeyXxx per track, see GameEditor.Operations.Keyframes) ====================

        // Auto-selecting the newly added keyframe is a side effect of this operation - folded into
        // its own undo step via ExecuteAndSelectKey (see EditorExtensions' own doc comment), so
        // Undo restores whatever key selection there was before, Redo reselects the new keyframe.
        private void ExecuteAdd(KeyTrack track, int frame, KeyId keyId)
        {
            if (IsAudioBound)
            {
                var audioOperation = _operationPool.Get(AudioKeyOperationTypes.GetStructural(track));
                ((IAudioKeyframeOperation)audioOperation).InitAdd(_boundAudioId, frame);
                _levelEditor.ExecuteAndSelectKey(audioOperation, _gameData, _keySelection, keyId);
                return;
            }

            var operation = _operationPool.Get(KeyOperationTypes.GetStructural(track, _boundObject));
            ((IKeyframeOperation)operation).InitAdd(_boundObjectId, frame);
            _levelEditor.ExecuteAndSelectKey(operation, _gameData, _keySelection, keyId);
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

        // ==================== Time cursor <-> PlayData (same pattern as LevelTimelineView) ====================

        private const int TimeSyncIntervalMs = 33;

        private void SetupTimeArrowSync()
        {
            _timeArrowDrawer.CurrentFrameChanged.Subscribe(OnArrowFrameChanged).AddTo(Disposables);

            var scheduled = Root.schedule.Execute(SyncArrowFromPlayData).Every(TimeSyncIntervalMs);
            Disposable.Create(() => scheduled.Pause()).AddTo(Disposables);

            SyncArrowFromPlayData();
        }

        // The arrow is in this timeline's LOCAL frame space; PlayData.timeLevel is GLOBAL, so convert
        // through the bound span start via PlayerService, never by hand: a raw time * framerate counts an
        // ELAPSED distance, not a frame.
        private void OnArrowFrameChanged(int frame)
        {
            // A template-scoped span start is local to the template's timeline, not level-absolute, and
            // Prefab Mode has no live preview: skip the sync while bound to template-scoped content.
            if (_gameData.Level == null || !IsBound || _gameData.ActivePrefabId != null) return;

            var framerate = _gameData.Level.Settings.Fps;
            var localFrame = math.clamp(frame, FrameRules.MinFrame,
                FrameRules.LastFrameOf(GetBoundDurationFrames()));
            var globalFrame = _boundBounds.Span.ToGlobalFrame(localFrame);
            _playData.timeLevel = FrameUtils.ToTime(globalFrame, framerate);
        }

        private void SyncArrowFromPlayData()
        {
            // See OnArrowFrameChanged's own comment - same reasoning in the opposite direction.
            if (_gameData.Level == null || !IsBound || _gameData.ActivePrefabId != null) return;

            var globalFrame = _playData.frameLevel;
            var boundStartFrame = _boundBounds.Span.StartFrame;
            // ToLocalFrame asserts a non-negative RESULT, so clamp the global playhead UP to the span start
            // BEFORE subtracting; clamping the local frame afterwards is too late. Mirrors
            // OnArrowFrameChanged.
            var clampedGlobalFrame = math.max(globalFrame, boundStartFrame);
            var frame = math.clamp(FrameUtils.ToLocalFrame(clampedGlobalFrame, boundStartFrame),
                FrameRules.MinFrame, FrameRules.LastFrameOf(GetBoundDurationFrames()));
            if (frame == _timeArrowDrawer.CurrentFrame) return;

            // WithoutNotify: this direction is the clock driving the cursor, and reporting it back
            // would have OnArrowFrameChanged snap the clock onto the frame grid - see
            // TimeArrowDrawer.SetFrameWithoutNotify.
            _timeArrowDrawer.SetFrameWithoutNotify(frame);
        }

        // ==================== ITimelineMarkerSource ====================

        int ITimelineMarkerSource.MarkerVersion => _dataVersion;
        IReadOnlyList<TimelineMarker> ITimelineMarkerSource.Markers => _markers;

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);
        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);
        string ITimelineItemsSource.GetItemText(int id) => string.Empty; // points don't show inline text in this pass

        Color? ITimelineItemsSource.GetItemTint(int id) =>
            _items.TryGetValue(id, out var item) && item.Lane < _laneIsPrefabRelated.Length &&
            _laneIsPrefabRelated[item.Lane]
                ? _editorSettings.Timeline.PrefabItemTintColor
                : null;

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        string ITimelineLaneSource.GetLaneText(int lane)
            => lane >= 0 && lane < _activeTracks.Length ? GetTrackDisplayName(_activeTracks[lane]) : string.Empty;

        private string GetTrackDisplayName(KeyTrack track)
        {
            var key = GetTrackKey(track);
            return key == null ? track.ToString() : _text.GetOr(key, track.ToString());
        }

        // Whole literals only, so LocalizationKeyAudit sees them. The object tracks reuse the Resolved
        // foldout's row labels and the audio tracks the inspectors' captions - one name per field.

        /// <summary> The string-table key a Local lane is labelled with, or null for a track this
        /// timeline never shows. </summary>
        private static string GetTrackKey(KeyTrack track) => track switch
        {
            KeyTrack.Position => ResolvedFieldCatalog.KeyPosition,
            KeyTrack.Rotation => ResolvedFieldCatalog.KeyRotation,
            KeyTrack.Scale => ResolvedFieldCatalog.KeyScale,
            KeyTrack.Size => ResolvedFieldCatalog.KeySize,
            KeyTrack.AnchorMin => ResolvedFieldCatalog.KeyAnchorMin,
            KeyTrack.AnchorMax => ResolvedFieldCatalog.KeyAnchorMax,
            KeyTrack.Pivot => ResolvedFieldCatalog.KeyPivot,
            KeyTrack.Color => ResolvedFieldCatalog.KeyColor,
            KeyTrack.UV => ResolvedFieldCatalog.KeyUV,
            KeyTrack.FontSize => ResolvedFieldCatalog.KeyFontSize,
            KeyTrack.Fillment => ResolvedFieldCatalog.KeyFillment,
            KeyTrack.Appearing => ResolvedFieldCatalog.KeyAppearing,
            KeyTrack.Volume => "editor_inspector-audio_volume",
            KeyTrack.StereoPan => "editor_keyframe-stereopan_foldout",
            _ => null,
        };

        // ==================== ITimelineKeyNavigation (InspectorKeyView's prev/next keyframe buttons) ====================

        public bool TryGetNeighborKey(KeyId current, int direction, out KeyId neighbor)
        {
            EnsureDataFresh(); // InspectorKeyView asks this while the timeline may be hidden
            neighbor = default;
            if (!_keyIdToTimelineId.TryGetValue(current, out var currentId) ||
                !_items.TryGetValue(currentId, out var currentItem))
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
            EnsureDataFresh();
            if (!_keyIdToTimelineId.TryGetValue(key, out var id) || !_items.TryGetValue(id, out var item)) return false;

            Focus(Mathf.RoundToInt(item.StartX + PointWidthFrames * 0.5f));
            FocusLane(item.Lane);
            return true;
        }
    }
}