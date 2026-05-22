using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Game.Views
{
    public class GameView : View
    {
        private readonly LevelPlayerData _playerData;

        private readonly VisualElement _progressContainer;
        private readonly VisualElement _progress;
        private readonly VisualElement _checkpointMarker;
        private readonly Button _pause;
        
        public GameView(LevelPlayerData playerData, VisualElement root) : base(root)
        {
            _playerData = playerData;

            _progressContainer = root.Q<VisualElement>("progress-container");
            _progress = root.Q<VisualElement>("progress");
            _checkpointMarker = root.Q<VisualElement>("checkpoint-marker");
            _pause = root.Q<Button>("pause");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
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
            _playerData.Pause();
            Manager.Show<GamePauseView>();
        }
    }
}