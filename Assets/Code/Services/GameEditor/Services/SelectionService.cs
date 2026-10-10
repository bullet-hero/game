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
        /// Fires once per real mutation (once for SelectAll/DeselectAll), never from ReaffirmSelection: "it
        /// changed" listeners.
        /// </summary>
        public IObservable<Unit> OnChanged => _onChanged;

        /// <summary>
        /// Fires only when a click on the scene (Process) newly selects an object, unlike OnAdd (every
        /// source).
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

            // An Inspector edit moves real panel focus off the clip and some listeners draw "selected" from
            // that focus: reassert after every operation through OnReaffirm, never OnAdd.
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

        // The set holds ids of GameData.ActiveObjectScope, NOT of the level (an ObjectId is unique only
        // within its scope). PrefabModeService clears it on EVERY transition; consumers of level-only
        // LevelState ignore it while ActivePrefabId is set; ActiveObjectScope consumers need no branch.

        // ObjectId.PrefabRoot is not IsValid() and is still a SELECTABLE object (a reserved address, as in
        // LocalTimelineView.IsObjectBound): a plain IsValid() guard drops every attempt to select it.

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

        // In Prefab Mode the sweep reads the scope's own dictionary and never takes ObjectId.PrefabRoot (not
        // a clip; Delete would take it). The level branch FILTERS too: a frame also holds the camera, the
        // player, particles and the border's own dashes, ids nothing else can name.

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
            // Clear BEFORE firing OnRemove: a listener checking SelectedCount inside its handler must already
            // see 0.
            SelectedIds.Clear();
            foreach (var selectedId in selectedIds)
                _onRemove.OnNext(selectedId);
            _onChanged.OnNext(Unit.Default);

            BHLogger.Log<SelectionService>($"Deselect all, lastCount={selectedIds.Length}");
        }

        // Emits OnReaffirm for what is already selected WITHOUT touching SelectedIds: panel focus is stolen
        // by unrelated UI. A channel of its own (not OnAdd) keeps the replay on the three highlight
        // listeners; data listeners rebuilt per selected object on every edit.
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
            // The one Prefab-Mode guard left: a world click resolves to LEVEL ids through PickAll against
            // LevelFrameState, and a template has no standalone materialization in the viewport to pick from.
            if (_gameData.ActivePrefabId != null) return;

            // Every ACTIVE object under the point, already ordered front to back by PickAll - a
            // shape answers with its own drawn shape and collider, an effect with the box its
            // particles are in, everything else with its rect, see PickObjectsJob.
            using var picked =
                new NativeArray<PickResult>(_player.LevelFrameState.FrameIds.InstanceCount, Allocator.TempJob);
            var pickInvisibleAABB = _gameData.Settings.GameEditor.Selection.PickInvisibleAABB;

            // Asked here and thrown away: bounds belong to the simulation and move under a paused playhead.
            // One managed call per live effect, per click.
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
                // A single click on a different object REPLACES the selection (else a bound Inspector*View
                // never got OnRemove).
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