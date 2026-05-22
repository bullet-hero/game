using System.Collections.Generic;
using BH.Services.Shared;
using BH.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Game.Views
{
    public class GameView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly PlayerController _controller;

        private readonly VisualElement _progressContainer;
        private readonly VisualElement _progress;
        private readonly Button _pause;

        private readonly ObjectPool<VisualElement> _checkpointPool;
        private readonly List<VisualElement> _checkpointElements;
        
        public GameView(GameData gameData, PlayerController controller, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _controller = controller;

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
            
            _pause.RegisterCallback<ClickEvent>(Pause);
            _controller.OnLevelLoaded += OnLevelLoaded;
            _controller.OnLevelUnloaded += OnLevelUnloaded;
            _controller.OnLevelStopped += OnLevelStopped;
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            
            _pause.UnregisterCallback<ClickEvent>(Pause);
            _controller.OnLevelLoaded -= OnLevelLoaded;
            _controller.OnLevelUnloaded -= OnLevelUnloaded;
            _controller.OnLevelStopped -= OnLevelStopped;
        }
        public void Tick()
        {
            if (_controller.Data.initialized)
            {
                var length = new Length(_controller.GetLevelPercent(), LengthUnit.Percent);
                _progress.style.width = new StyleLength(length);
            }
        }
        
        private void OnLevelLoaded()
        {
            _progress.style.width = new StyleLength(new Length(0f, LengthUnit.Percent));
            
            _checkpointElements.Capacity = _gameData.Level.Game.Events.Checkpoints.Count;
            foreach (var checkpoint in _gameData.Level.Game.Events.Checkpoints)
            {
                if (!checkpoint.Active) continue;
                var element = _checkpointPool.Get();
                var percent = _controller.GetLevelPercent(checkpoint.Frame);
                element.style.left = new StyleLength(new Length(percent, LengthUnit.Percent));
                _checkpointElements.Add(element);
                _progressContainer.Add(element);
            }
        }
        private void OnLevelUnloaded()
        {
            foreach (var checkpointElement in _checkpointElements)
                _checkpointPool.Release(checkpointElement);
            _checkpointElements.Clear();
        }
        private void OnLevelStopped()
        {
            Manager.Show<GameResultView>();
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += OpenPauseView;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            CancelAction.performed -= OpenPauseView;
        }

        private void OpenPauseView(InputAction.CallbackContext ctx)
        {
            _controller.Pause();
            Manager.Show<GamePauseView>();
        }
        private void Pause(ClickEvent evt)
        {
            _controller.Pause();
            Manager.Show<GamePauseView>();
        }
    }
}