using Services.Menu.Utils;
using SimpleUITK;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace Services.Menu.Views
{
    public class PlaylistsView : View, ITickable
    {
        private readonly PlaylistsExplorer _playlistsExplorer;
        
        private readonly Button _back;
        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        
        public PlaylistsView(PlaylistsExplorer playlistsExplorer, VisualElement root) : base(root)
        {
            _playlistsExplorer = playlistsExplorer;
            
            _back = Root.Q<Button>("back");
            _search = Root.Q<TextField>("search");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _back.RegisterCallback<ClickEvent>(Close);
            _search.RegisterValueChangedCallback(SearchTextChanged);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _back.UnregisterCallback<ClickEvent>(Close);
            _search.UnregisterValueChangedCallback(SearchTextChanged);
        }

        public void Tick()
        {
            _loadingImageView.Tick();
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += Close;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _loadingImageView.Hide();
            CancelAction.performed -= Close;
        }
        
        private void Close(InputAction.CallbackContext ctx)
        {
            Manager.Back();
        }
        private void Close(ClickEvent e)
        {
            Manager.Back();
        }
        private void SearchTextChanged(ChangeEvent<string> e)
        {
            Debug.Log($"Search text: {e.newValue}");
            
        }
    }
}