using BH.Services.Shared.Views;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    public class StartMenuView : View
    {
        private readonly Button _story;
        private readonly Button _playlists;
        private readonly Button _multiplayer;
        private readonly Button _editor;
        private readonly Button _settings;
        
        public StartMenuView(VisualElement root) : base(root)
        {
            _story = Root.Q<Button>("story");
            _playlists = Root.Q<Button>("playlists");
            _multiplayer = Root.Q<Button>("multiplayer");
            _editor = Root.Q<Button>("editor");
            _settings = Root.Q<Button>("settings");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _story.RegisterCallback<ClickEvent>(OpenStory);
            _playlists.RegisterCallback<ClickEvent>(OpenPlaylists);
            _multiplayer.RegisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.RegisterCallback<ClickEvent>(OpenEditor);
            _settings.RegisterCallback<ClickEvent>(OpenSettings);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _story.UnregisterCallback<ClickEvent>(OpenStory);
            _playlists.UnregisterCallback<ClickEvent>(OpenPlaylists);
            _multiplayer.UnregisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.UnregisterCallback<ClickEvent>(OpenEditor);
            _settings.UnregisterCallback<ClickEvent>(OpenSettings);
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += OpenCancelWindow;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            CancelAction.performed -= OpenCancelWindow;
        }

        private void OpenCancelWindow(InputAction.CallbackContext ctx)
        {
            Manager.Show<ExitGameView>();
        }
        private void OpenStory(ClickEvent e)
        {
            
        }
        private void OpenPlaylists(ClickEvent e)
        {
            Manager.Show<PlaylistsView>();
        }
        private void OpenMultiplayer(ClickEvent e)
        {
            
        }
        private void OpenEditor(ClickEvent e)
        {
            SceneManager.LoadScene("GameEditor");
        }
        private void OpenSettings(ClickEvent e)
        {
            Manager.Show<SettingsView>();
        }
    }
}