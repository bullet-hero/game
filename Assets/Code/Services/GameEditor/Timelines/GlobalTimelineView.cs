using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Services;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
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
    public class GlobalTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly SelectionService _selection;
        private readonly OperationBuffer _operationBuffer;
        private readonly PlayerService _playerService;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;

        // Geometry: objectId -> TimelineItem (the same as stored in the tree). With real data
        // there's no separate "timelineId" space anymore — the tree is keyed directly by
        // objectId (see RebuildFromLevelState). _bindings/_objectIdToTimelineId are still going
        // through BindItem(id, id) as a pass-through, kept only so the rest of the click/
        // selection wiring below doesn't need to change if a genuinely separate id space is
        // ever needed later (e.g. multiple clips per object, split by layer-over-time).
        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<int> _bindings = new();
        private readonly Dictionary<int, int> _objectIdToTimelineId = new();

        private int _dataVersion;
        
        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;
        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public GlobalTimelineView(GameData gameData, PlayData playData, SelectionService selection,
            EditorSettings settings, KeybindingsService keybindings,
            OperationBuffer operationBuffer, PlayerService playerService, VisualElement root)
            : base(keybindings, settings.TimelineConfig, root)
        {
            _gameData = gameData;
            _playData = playData;
            _selection = selection;
            _operationBuffer = operationBuffer;
            _playerService = playerService;
            
            _frameLinesDrawer = new FrameLinesDrawer(settings.FrameLinesDrawerConfig);
            _itemsDrawer = new TimelineItemsDrawer(settings.TimelineItemsDrawerConfig, this);
            _frameTextDrawer = new FrameTextDrawer(settings.FrameTextDrawerConfig);
            _laneTextDrawer = new LaneTextDrawer(settings.LaneTextDrawerConfig, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.TimeArrowDrawerConfig, 42);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            // Registration order = z-order of layers within each container:
            //   main (_view):        FrameLines < Items < TimeArrow.line   (arrow line drawn ON TOP of clips)
            //   ruler (_viewHorizontal): FrameText < TimeArrow.handle      (arrow handle drawn ON TOP of frame labels)
            // TimeArrow satisfies both constraints by being registered last.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupSelection();
            SetupTimeArrowSync();

            // === (real data) === rebuild whenever the level is (re)loaded, and whenever any
            // edit lands in the undo/redo buffer (covers Add/Undo/Redo — anything that could
            // change frame ranges, layers, or which objects exist at all).
            _playerService.LevelInitialized.Subscribe(_ => RebuildFromLevelState()).AddTo(Disposables);
            _operationBuffer.BufferUpdated.Subscribe(_ => RebuildFromLevelState()).AddTo(Disposables);

            RebuildFromLevelState(); // in case a level is already loaded by the time this view initializes
        }

        // ==================== Real data (point 1 & 2) ====================

        /// <summary>
        /// Full rebuild of the timeline's items/lanes from BH.Core.GameData.LevelState.
        /// Called on level load and on every OperationBuffer change (see InitializeImpl) —
        /// intentionally a full rebuild rather than an incremental diff for now, matching the
        /// fact that NativeQuickIntervalTree itself works in terms of a batch Build() step
        /// rather than fine-grained incremental updates.
        /// </summary>
        private void RebuildFromLevelState()
        {
            if (_gameData.Level == null || !_gameData.LevelState.Initialized) return;

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();

            var minLane = ConfigData.defaultMinLane;
            var maxLane = ConfigData.defaultMaxLane;
            
            foreach (var pair in _gameData.Level.Game.Objects)
            {
                var obj = pair.Value;
                if (!IdRules.IsValidObjectId(obj.ObjectId)) continue;
                // user objects only — camera/local-player/inframes aren't written via AddDefault anyway

                var duration = math.max(obj.EndFrame - obj.StartFrame, 1);
                
                minLane = math.min(minLane, obj.Layer);
                maxLane = math.max(maxLane, obj.Layer);

                var item = new TimelineItem(obj.ObjectId, obj.StartFrame, duration, obj.Layer);
                _items[obj.ObjectId] = item;
                AddTimelineItem(item);

                // objectId doubles as timelineId for real data — see field comments above
                BindItem(obj.ObjectId, obj.ObjectId);
            }

            // Clamp to the level's actual Layer bounds (ValueRules.MinLayer/MaxLayer), expand
            // maxLane by one since SetLaneRange's upper bound is exclusive (last real lane is
            // maxLane - 1, see BaseTimelineView.SetLaneRange doc).
            minLane = math.max(minLane, ValueRules.MinLayer);
            maxLane = math.min(maxLane, ValueRules.MaxLayer) + 1;

            SetSizeHorizontal(_gameData.Level.Settings.FrameLength);
            SetLaneRange(minLane, maxLane);

            unchecked { _dataVersion++; }
        }

        // ==================== Selection ====================

        // Click on a clip -> resolve its objectId -> toggle selection.
        // SelectionService changes (from ANY source, including FrameHierarchy) -> drive the
        // :focus highlight on the corresponding clip, if it's currently visible.
        private void SetupSelection()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnTimelineItemClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(_ => _selection.DeselectAll()).AddTo(Disposables);
            _selection.OnAdd.Subscribe(OnSelectionAdd).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnSelectionRemove).AddTo(Disposables);
        }

        private void OnTimelineItemClicked(int id)
        {
            if (!_bindings.TryGet(id, out var objectId)) return;
            _selection.ToggleSelect(objectId);
        }
        private void OnSelectionAdd(int objectId)
        {
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }
        private void OnSelectionRemove(int objectId)
        {
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // ==================== Time cursor <-> PlayData ====================

        private const int TimeSyncIntervalMs = 33; // ~30Hz — PlayData.timeLevel changes every simulation Tick, outside any UI event

        private void SetupTimeArrowSync()
        {
            _timeArrowDrawer.CurrentFrameChanged.Subscribe(OnArrowFrameChanged).AddTo(Disposables);

            var scheduled = Root.schedule.Execute(SyncArrowFromPlayData).Every(TimeSyncIntervalMs);
            Disposable.Create(() => scheduled.Pause()).AddTo(Disposables);

            SyncArrowFromPlayData(); // reflect the current time immediately, don't wait for the first poll tick
        }

        // === (fix, point 2) === Раньше "уже синхронизировано" проверялось через
        // Mathf.Approximately по FLOAT-у времени (_lastSyncedTimeLevel). Это давало
        // периодические промахи на конкретный кадр (например 138 -> 135): (а) эпсилон
        // Mathf.Approximately никак не привязан к длительности ОДНОГО кадра — на некоторых
        // framerate/значениях времени соседние кадры оказывались "приблизительно равны" и
        // легитимное изменение проглатывалось, (б) даже когда изменение НЕ проглатывалось,
        // обратная конвертация timeLevel -> frame шла через FrameUtils.ToFrame, чьё поведение
        // на пограничных float-значениях (frame/fps не представим точно в binary для
        // большинства framerate) не гарантированно инвертирует прямую конвертацию —
        // периодичность "каждые 15-20 кадров" типична именно для таких погрешностей
        // представления дроби. Раз это воспроизводилось и через внешний SetCurrentFrame(),
        // единственное разумное объяснение — ошибка именно в этом round-trip, не в UI/мыши.
        //
        // Фикс: сравниваем ЦЕЛЫЕ кадры, а не float-время, и сами конвертируем в обе стороны
        // через math.round (не через FrameUtils.ToFrame — не могу гарантировать, что она
        // округляет, а не усекает; math.round гарантированно восстанавливает исходный int
        // независимо от того, как frame/framerate округлился в float32).
        
        private void OnArrowFrameChanged(int frame)
        {
            if (_gameData.Level == null) return; // no level loaded yet — nothing to write into

            var framerate = _gameData.Level.Settings.Framerate;
            _playData.timeLevel = frame / (float)framerate;
        }
        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var frame = (int)math.round(_playData.timeLevel * framerate);
            if (frame == _timeArrowDrawer.CurrentFrame) return; // already correct — SetFrame() below would also no-op, but skip the call entirely for clarity

            _timeArrowDrawer.SetFrame(frame);
        }

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            return _bindings.TryGet(id, out var objectId)
                ? GetObjectText(objectId)
                : id.ToString();
        }

        /// <summary>
        /// STUB for getting real object text (e.g. asset/clip name) by objectId — LevelState as
        /// given doesn't expose an obvious name field, so this is left as a stub on purpose;
        /// wire it up to wherever object display names actually live.
        /// </summary>
        private string GetObjectText(int objectId) => $"Object {objectId}";

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        // Lane == Layer value now, not an arbitrary track index — label it as such.
        string ITimelineLaneSource.GetLaneText(int lane) => $"Layer {lane}";

        // ==================== Data mutations (contract sample, unrelated to real-data rebuild) ====================

        public void UpdateTestItem(in TimelineItem item)
        {
            RemoveTimelineItem(item.Id);
            AddTimelineItem(item);
            _items[item.Id] = item;
            unchecked { _dataVersion++; }
        }

        private void BindItem(int id, int objectId)
        {
            _bindings.Bind(id, objectId);
            _objectIdToTimelineId[objectId] = id;
        }
        
        // ---- Kept for manual testing only — no longer called automatically from
        // InitializeImpl (RebuildFromLevelState() replaced it). Call FillTestData()
        // yourself from somewhere if you need to sanity-check the drawers without a
        // real level loaded. ----
        private const int TestFrameCount = 5000;
        private const int TestLaneCount = 75;
        private const int TestItemCount = 2000;
        
        private void FillTestData()
        {
            SetSizeHorizontal(TestFrameCount);
            SetSizeVertical(TestLaneCount);
            
            var random = new System.Random(42);

            for (var id = 0; id < TestItemCount; id++)
            {
                var lane = random.Next(0, TestLaneCount);
                var startFrame = random.Next(0, TestFrameCount - 60);
                var durationFrames = random.Next(4, 60);

                var item = new TimelineItem(id, startFrame, durationFrames, lane);

                _items.Add(id, item);
                AddTimelineItem(item);

                BindItem(id, id);
            }

            unchecked { _dataVersion++; }
        }
    }
}