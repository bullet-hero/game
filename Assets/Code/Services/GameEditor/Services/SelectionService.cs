using System;
using System.Collections.Generic;
using BH.Core;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.GamePlayer.Providers;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Logging;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    public class SelectionService : IInitializable, IDisposable
    {
        private readonly LevelPlayer _player;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly GameData _gameData;

        private SelectionData _data;
        private readonly HashSet<int> _selectedIds;
        private readonly Subject<int> _onAdd = new();
        private readonly Subject<int> _onRemove = new();
        private readonly CompositeDisposable _disposables;

        public int SelectedCount => _selectedIds.Count;
        public IEnumerable<int> SelectedIds => _selectedIds;
        
        public IObservable<int> OnAdd => _onAdd;
        public IObservable<int> OnRemove => _onRemove;
        
        public SelectionService(LevelPlayer player, PlayerService playerService,
            PlayData playData, GameData gameData, ResourceSettings resource)
        {
            _player = player;
            _playerService = playerService;
            _playData = playData;
            _gameData = gameData;
            
            _selectedIds = new HashSet<int>();
            _data = new SelectionData(resource);
            _disposables = new CompositeDisposable(4);
        }
        public void Initialize()
        {
            _playerService.LevelSimulated.Subscribe(UpdateFrame).AddTo(_disposables);
            _data.AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void UpdateFrame(bool frameChanged)
        {
            if (!frameChanged) return;

            DeselectAll();
            // TODO not delete everything, put into job collection check what should remove from here (partial removal)
        }

        // TODO add into undo/redo support

        public bool IsSelected(int id) => _selectedIds.Contains(id);
        
        public void ToggleSelect(int id)
        {
            if (!_selectedIds.Contains(id))
                Select(id);
            else Deselect(id);
        }
        public void Select(int id)
        {
            if (!IdRules.IsValidObjectId(id)) return;
            if (!_selectedIds.Add(id)) return;
            _onAdd.OnNext(id);
            BHLogger.Log<SelectionService>($"Select {id}, count={SelectedCount}");
        }
        public void Deselect(int id)
        {
            if (!IdRules.IsValidObjectId(id)) return;
            if (!_selectedIds.Remove(id)) return;
            _onRemove.OnNext(id);
            BHLogger.Log<SelectionService>($"Deselect {id}, count={SelectedCount}");
        }
        
        public void SelectAll()
        {
            for (var i = 0; i < _player.LevelFrameState.FrameIds.InstanceCount; i++)
            {
                var selectedId = _player.LevelFrameState.FrameIds.Ids[i];
                if (_selectedIds.Add(selectedId))
                    _onAdd.OnNext(selectedId);
            }
            BHLogger.Log<SelectionService>($"Select all frame, count={SelectedCount}");
        }
        public void DeselectAll()
        {
            if (_selectedIds.Count == 0) return;
            
            foreach (var selectedId in _selectedIds)
                _onRemove.OnNext(selectedId);
            
            BHLogger.Log<SelectionService>($"Deselect all, lastCount={SelectedCount}");
            _selectedIds.Clear();
        }

        /// <summary> Process selection main function </summary>
        /// <param name="worldPosition">Where user click in the world (mouse or finger or pointer)</param>
        /// <param name="multipleSelection">Disable removal of previous selected ids (ctrl+click or [no phone support])</param>
        public void Process(float2 worldPosition, bool multipleSelection = false)
        {
            Debug.Log($"Click {worldPosition}, multipleSelection {multipleSelection}");
            
            using var collisionResults = new NativeArray<CollisionResult>(_player.LevelFrameState.FrameIds.InstanceCount, Allocator.TempJob);
            var collisionResultCount = OverlapDetectionProvider.CollideAll(worldPosition, ref _player.LevelFrameState, collisionResults);
            // TODO need to sort results by layer

            if (collisionResultCount == 0) // case where selected nothing
            {
                if (!multipleSelection) // single click - deselect everything else
                {
                    DeselectAll();
                }
                return;
            }
            
            var stackChanged = _data.CompareAssign(collisionResults, collisionResultCount);

            if (stackChanged) // if stack changed
                _data.ResetIndex(); // reset to first visible id
            else _data.NextIndex(); // go to next id, more deep

            var result = _data.GetByIndex();
            
            if (!_selectedIds.Contains(result.ObjectId))
                Select(result.ObjectId);
            else if (!multipleSelection)
                Deselect(result.ObjectId);
        }
    }
}