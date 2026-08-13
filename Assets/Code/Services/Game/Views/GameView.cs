using System;
using System.Collections.Generic;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Game.Views
{
    public class GameView : ViewParent, ITickable
    {
        private readonly GameData _gameData;
        private readonly KeybindingsService _keybindings;
        private readonly PlayerService _service;
        private readonly PlayData _playData;

        private readonly VisualElement _progressContainer;
        private readonly VisualElement _progress;
        private readonly Button _pause;

        private readonly ObjectPool<VisualElement> _checkpointPool;
        private readonly List<VisualElement> _checkpointElements;
        
        private readonly CompositeDisposable _disposables = new();
        
        public GameView(GameData gameData, KeybindingsService keybindings, PlayerService service,
            PlayData playData, TouchControlsView touchControls, VisualElement root) : base(root)
        {
            // TODO temporary - see TouchControlsView. Nothing else here knows about it; it just
            // needs an initialize/dispose owner, and this is the view that owns its element.
            AddChild(touchControls);

            _gameData = gameData;
            _keybindings = keybindings;
            _service = service;
            _playData = playData;

            _progressContainer = root.Q<VisualElement>("progress-container");
            _progress = root.Q<VisualElement>("progress");
            // _checkpointMarker = root.Q<VisualElement>("checkpoint-marker");
            _pause = root.Q<Button>("pause");
            
            _checkpointPool = ObjectPoolFactory.CreateDefault(() => new VisualElement
            {
                style =
                {
                    height = new StyleLength(new Length(100f, LengthUnit.Percent)),
                    width = new StyleLength(new Length(3f, LengthUnit.Pixel)),
                    left = new StyleLength(new Length(0f, LengthUnit.Percent)),
                    color = new StyleColor(new Color(0.13f, 0.13f, 0.13f, 1f)),
                }
            }, null, element => element.RemoveFromHierarchy());
            _checkpointElements = new List<VisualElement>();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _pause.SubscribeCallback<ClickEvent>(Pause).AddTo(_disposables);
            _service.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(_disposables);
            _service.LevelDisposed.Subscribe(_ => OnLevelDisposed()).AddTo(_disposables);
            _service.LevelStarted.Subscribe(_ => OnLevelStarted()).AddTo(_disposables);
            _service.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            
            _disposables.Dispose();
        }
        public void Tick()
        {
            if (_playData.levelInitialized)
            {
                var length = new Length(_service.GetLevelPercent(), LengthUnit.Percent);
                _progress.style.width = new StyleLength(length);
            }
        }
        
        private void OnLevelInitialized()
        {
            _progress.style.width = new StyleLength(new Length(0f, LengthUnit.Percent));
            
            _checkpointElements.Capacity = _gameData.Level.Game.Events.Checkpoints.Count;
            foreach (var checkpoint in _gameData.Level.Game.Events.Checkpoints)
            {
                if (!checkpoint.Active) continue;
                var element = _checkpointPool.Get();
                var percent = _service.GetLevelPercent(checkpoint.Frame);
                element.style.left = new StyleLength(new Length(percent, LengthUnit.Percent));
                _checkpointElements.Add(element);
                _progressContainer.Add(element);
            }
        }
        private void OnLevelDisposed()
        {
            foreach (var checkpointElement in _checkpointElements)
                _checkpointPool.Release(checkpointElement);
            _checkpointElements.Clear();
        }
        private void OnLevelStarted()
        {
            Manager.Hide<GameResultView>();
        }
        private void OnLevelStopped()
        {
            Manager.Show<GameResultView>();
        }
        
        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(OpenPauseView);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void OpenPauseView(InputAction.CallbackContext ctx)
        {
            _service.Pause();
            Manager.Show<GamePauseView>();
        }
        private void Pause(ClickEvent evt)
        {
            _service.Pause();
            Manager.Show<GamePauseView>();
        }
    }
}