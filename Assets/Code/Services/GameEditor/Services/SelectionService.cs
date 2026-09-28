using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.GamePlayer.Providers;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Logging;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    public class SelectionService : IInitializable, IDisposable
    {
        private readonly LevelPlayer _player;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly EditorInputCameraView _inputCamera;

        private SelectionData _data;
        public NativeHashSet<ObjectId> SelectedIds;
        private readonly Subject<ObjectId> _onAdd = new();
        private readonly Subject<ObjectId> _onRemove = new();
        private readonly Subject<ObjectId> _onReaffirm = new();
        private readonly Subject<ObjectId> _onSceneSelected = new();
        private readonly Subject<Unit> _onChanged = new();
        private readonly CompositeDisposable _disposables;

        public int SelectedCount => SelectedIds.Count;

        public IObservable<ObjectId> OnAdd => _onAdd;
        public IObservable<ObjectId> OnRemove => _onRemove;

        /// <summary> One id per selected object from <see cref="ReaffirmSelection"/> - a VISUAL
        /// channel only, for listeners whose highlight follows UI Toolkit focus. Nothing that binds
        /// data may listen here: it fires after every edit, once per selected object. </summary>
        public IObservable<ObjectId> OnReaffirm => _onReaffirm;

        /// <summary>
        /// Fires once per real mutation of the set - once for the whole of SelectAll/DeselectAll,
        /// and never from <see cref="ReaffirmSelection"/>. This is what "the selection actually
        /// changed" listeners subscribe to; OnAdd/OnRemove are the per-id half of the same real
        /// changes, and <see cref="OnReaffirm"/> is the visual-only replay.
        /// </summary>
        public IObservable<Unit> OnChanged => _onChanged;

        /// <summary>
        /// Fires only when a click on the actual scene/world (Process, below) results in newly
        /// selecting an object - unlike OnAdd (every selection source: timeline clip click,
        /// FrameHierarchy, Inspector pickers, ...), this is for listeners that should react
        /// specifically to "the author clicked the object in the scene" (e.g. LevelTimelineView
        /// auto-focusing that object's Layer row - clicking the object's own clip in the timeline
        /// already shows it, so that path deliberately does NOT fire this).
        /// </summary>
        public IObservable<ObjectId> OnSceneSelected => _onSceneSelected;

        public SelectionService(LevelPlayer player, PlayerService playerService,
            PlayData playData, GameData gameData, ResourceSettings resource, LevelEditor levelEditor,
            EditorInputCameraView inputCamera)
        {
            _player = player;
            _playerService = playerService;
            _playData = playData;
            _gameData = gameData;
            _levelEditor = levelEditor;
            _inputCamera = inputCamera;

            SelectedIds = new NativeHashSet<ObjectId>(16, Allocator.Persistent);
            _data = new SelectionData(resource.InstancesCapacity);
            _disposables = new CompositeDisposable(4);
        }

        public void Initialize()
        {
            SelectedIds.AddTo(_disposables);
            _playerService.LevelSimulated.Subscribe(UpdateFrame).AddTo(_disposables);
            _data.AddTo(_disposables);

            // Raw click input now comes through EditorInputCameraView's IObservable stream instead
            // of that view calling Process directly - see EditorInputCameraView's own history.
            _inputCamera.OnClick.Subscribe(t => Process(t.worldPosition, t.multipleSelection)).AddTo(_disposables);

            // Any Inspector edit (even a plain button like the Visible toggle, not just modals
            // like the parent/texture pickers) moves real UI Toolkit panel focus away from the
            // timeline clip - and some listeners (LevelTimelineView's clip highlight, see
            // TimelineItemsDrawer.SetItemSelected) drive their "selected" visuals through that
            // literal focus. Reassert it after every operation so the highlight survives - through
            // OnReaffirm, which only those visual listeners hear, never through OnAdd.
            _levelEditor.AnyApplied.Subscribe(_ => ReaffirmSelection()).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _onAdd.Dispose();
            _onRemove.Dispose();
            _onReaffirm.Dispose();
            _onSceneSelected.Dispose();
            _onChanged.Dispose();
        }

        private void UpdateFrame(bool frameChanged)
        {
            if (!frameChanged) return;

            // DeselectAll();
        }

        public bool IsSelected(ObjectId objectId) => SelectedIds.Contains(objectId);

        public void ToggleSelect(ObjectId objectId)
        {
            if (!SelectedIds.Contains(objectId))
                Select(objectId);
            else Deselect(objectId);
        }

        // THE SET HOLDS IDS OF GameData.ActiveObjectScope, NOT OF THE LEVEL. An ObjectId is unique
        // only inside its own scope (see ObjectId's own doc comment), so a template's inner id can
        // numerically equal an unrelated Level.Game object's id. Two things keep that from mixing:
        // PrefabModeService.Enter/PopTo clear this set on EVERY transition, and every consumer that
        // resolves a selected id against LevelState/LevelFrameState - level-only data - ignores the
        // selection while GameData.ActivePrefabId is set. A consumer that resolves through
        // ActiveObjectScope needs no such branch and must not grow one.
        //
        // This used to be a no-op inside Prefab Mode, which is what made multi-selection impossible
        // there; the guard moved to the consumers rather than disappearing.

        // ObjectId.PrefabRoot IS NOT IsValid() AND IS STILL A SELECTABLE OBJECT - the same
        // distinction LocalTimelineView.IsObjectBound spells out. IsValid() means "an id the level
        // can mint" and a template's root is a reserved address instead (see ObjectId.PrefabRoot),
        // so a plain IsValid() guard here dropped every attempt to select it on the floor: the
        // Prefab timeline's root row, the inspector's "select the root" button and arrow navigation
        // all called Select and nothing happened. Everything downstream was already root-aware
        // (SelectionBuckets.Split, DeleteSelectionService, ClipboardService, TimelineFoldService) -
        // this guard was the only thing keeping the root out of the set.

        /// <summary> Whether an id names something this set may hold at all - an authored object,
        /// or a template's own root. Camera, LocalPlayer, the inframe ids and Null are not. </summary>
        public static bool IsSelectable(ObjectId objectId)
            => objectId.IsValid() || objectId == ObjectId.PrefabRoot;

        /// <summary> Whether Select All takes an id it finds in the frame - an authored object only.
        /// Stricter than <see cref="IsSelectable"/>: the template root is never swept. </summary>
        public static bool IsSweptBySelectAll(ObjectId objectId) => objectId.IsValid();

        /// <summary> Adds one object of the active scope to the selection - a template's own root
        /// (<see cref="ObjectId.PrefabRoot"/>) included. </summary>
        public void Select(ObjectId objectId)
        {
            if (!IsSelectable(objectId)) return;
            if (!SelectedIds.Add(objectId)) return;
            _onAdd.OnNext(objectId);
            _onChanged.OnNext(Unit.Default);
            BHLogger.Log<SelectionService>($"Select {objectId}, count={SelectedCount}");
        }

        public void Deselect(ObjectId objectId)
        {
            if (!IsSelectable(objectId)) return;
            if (!SelectedIds.Remove(objectId)) return;
            _onRemove.OnNext(objectId);
            _onChanged.OnNext(Unit.Default);
            BHLogger.Log<SelectionService>($"Deselect {objectId}, count={SelectedCount}");
        }

        // The two branches take their ids from different places for the same reason the rest of this
        // class is scope-relative: LevelFrameState is level-only data and holds nothing of a template,
        // so inside Prefab Mode the sweep has to read the scope's own dictionary. What it never takes
        // is ObjectId.PrefabRoot - the template's root is selectable by click but is not a clip
        // (PrefabTimelineView leaves it out of _bindings by construction), and a Select All that
        // handed Delete the root of the thing being edited would be a trap rather than a shortcut.
        //
        // THE LEVEL BRANCH FILTERS TOO, because a frame holds more than authored objects: the camera,
        // the local player, every particle an effect spawned and every dash of the selection border
        // itself are instances of the frame with ids of their own. Taking them all selected ids
        // nothing else can name, and InframeSelectionService then drew a border around each - its
        // own dashes included, one tick after the next - until a lookup came back -1 and threw.

        /// <summary> Selects everything the active scope offers - every object alive on this frame
        /// at level scope, every object of the template inside Prefab Mode. </summary>
        public void SelectAll()
        {
            var changed = false;
            if (_gameData.ActivePrefabId == null)
            {
                for (var i = 0; i < _player.LevelFrameState.FrameIds.InstanceCount; i++)
                {
                    var selectedId = _player.LevelFrameState.FrameIds.Ids[i];
                    if (!IsSweptBySelectAll(selectedId)) continue;
                    if (!SelectedIds.Add(selectedId)) continue;
                    _onAdd.OnNext(selectedId);
                    changed = true;
                }
            }
            else
            {
                var scope = _gameData.ActiveObjectScope;
                if (scope != null)
                    foreach (var selectedId in scope.Objects.Keys)
                    {
                        if (selectedId == ObjectId.PrefabRoot || !selectedId.IsValid()) continue;
                        if (!SelectedIds.Add(selectedId)) continue;
                        _onAdd.OnNext(selectedId);
                        changed = true;
                    }
            }

            // Once for the whole sweep, not once per id - a listener that rebuilds a panel off this
            // must not rebuild it N times for one action.
            if (changed) _onChanged.OnNext(Unit.Default);
            BHLogger.Log<SelectionService>($"Select all frame, count={SelectedCount}");
        }

        public void DeselectAll()
        {
            if (SelectedIds.Count == 0) return;

            using var selectedIds = SelectedIds.ToNativeArray(Allocator.Temp);
            // Clear BEFORE firing OnRemove, not after - a listener that checks SelectedCount inside
            // its own OnRemove handler (e.g. InspectorView.OnRemove's "show the placeholder once
            // nothing is left selected") must see the count already at 0, not whatever it was before
            // this call. Firing first and clearing afterward left SelectedCount non-zero for the
            // entire loop, so that kind of "is anything still selected" check never actually fired.
            SelectedIds.Clear();
            foreach (var selectedId in selectedIds)
                _onRemove.OnNext(selectedId);
            _onChanged.OnNext(Unit.Default);

            BHLogger.Log<SelectionService>($"Deselect all, lastCount={selectedIds.Length}");
        }

        // Emits OnReaffirm for everything already selected, WITHOUT touching SelectedIds itself.
        // Some listeners drive their "selected" visuals through actual UI Toolkit panel focus
        // (e.g. LevelTimelineView's clip highlight - see TimelineItemsDrawer.SetItemSelected),
        // which gets silently stolen away by clicking through unrelated UI (buttons, modals like
        // ParentSelectorView). Call this after such an interaction to make those listeners
        // reassert their visuals for the current selection.
        //
        // IT USED TO RE-EMIT OnAdd, and that reached data listeners too: on every edit the Local
        // timeline rebound once per selected object (a full track rebuild each, plus a wiped
        // keyframe selection) and KeySelectionService dropped the event/audio key selection. A
        // separate channel keeps the replay where it belongs - on the three highlight listeners.
        public void ReaffirmSelection()
        {
            using var selectedIds = SelectedIds.ToNativeArray(Allocator.Temp);
            foreach (var selectedId in selectedIds)
                _onReaffirm.OnNext(selectedId);
        }

        /// <summary> Process selection main function </summary>
        /// <param name="worldPosition">Where user click in the world (mouse or finger or pointer)</param>
        /// <param name="multipleSelection">Disable removal of previous selected ids. Decided by the
        /// caller through MultiSelectModeService.AdditiveClick - Ctrl+click on desktop, or an
        /// ordinary tap once a long press has entered the mode, which is what gives touch a way in
        /// (the "no phone support" this used to say stopped being true).</param>
        public void Process(float2 worldPosition, bool multipleSelection = false)
        {
            // THE ONE PREFAB-MODE GUARD LEFT IN THIS CLASS, and it is not about isolation any more:
            // a world click resolves through OverlapDetectionProvider.PickAll against LevelFrameState,
            // which answers with LEVEL ids, and a template has no standalone materialization in the
            // viewport to pick from. Letting it through would put a level id into a set that means
            // template ids right now. The viewport inside Prefab Mode is a separate feature.
            if (_gameData.ActivePrefabId != null) return;

            // Every ACTIVE object under the point, already ordered front to back by PickAll - a
            // shape answers with its own drawn shape and collider, an effect with the box its
            // particles are in, everything else with its rect, see PickObjectsJob.
            using var picked =
                new NativeArray<PickResult>(_player.LevelFrameState.FrameIds.InstanceCount, Allocator.TempJob);
            var pickInvisibleAABB = _gameData.Settings.GameEditor.Selection.PickInvisibleAABB;

            // Asked here and thrown away again, because bounds are a property of the simulation
            // rather than of the level: they move under a paused playhead as an effect is scrubbed,
            // so a map kept between clicks would answer for where the particles WERE. One managed
            // call per live effect, on a click and never per frame.
            using var effectBounds = new NativeHashMap<ObjectId, AABB2D>(
                math.max(1, _player.LevelFrameState.FrameIds.EffectInstanceCount), Allocator.TempJob);
            _player.Effects.CollectBounds(ref _player.LevelFrameState, effectBounds);

            var pickedCount = OverlapDetectionProvider.PickAll(worldPosition, pickInvisibleAABB,
                ref _gameData.LevelState, ref _player.LevelFrameState, effectBounds, picked);

            if (!_data.TryResolve(worldPosition, picked, pickedCount, out var result))
            {
                // Clicked nothing. A plain click drops the selection; an additive one leaves it,
                // since a miss is not a statement about what is already picked.
                if (!multipleSelection) DeselectAll();
                return;
            }

            BHLogger.Log<SelectionService>(
                $"Pick at {worldPosition}, stack={pickedCount}, id={result.ObjectId.value}, layer={result.Layer}");

            if (!SelectedIds.Contains(result.ObjectId))
            {
                // Single click (no ctrl) on a DIFFERENT, not-yet-selected object used to just
                // add it without dropping the previous selection - e.g. InspectorView never got
                // OnRemove for the old object, so a still-bound Inspector*View's Bind() no-op'd
                // and kept showing stale data for the newly clicked object. Single click now
                // replaces the selection, same as LevelTimelineView's click handling.
                if (!multipleSelection)
                    DeselectAll();
                Select(result.ObjectId);
                _onSceneSelected.OnNext(result.ObjectId);
            }
            else if (!multipleSelection)
                Deselect(result.ObjectId);
        }
    }
}