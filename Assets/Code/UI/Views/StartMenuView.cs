using UI.Base;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class StartMenuView : UIView
    {
        private readonly Button _story;
        private readonly Button _playlists;
        private readonly Button _multiplayer;
        private readonly Button _editor;
        private readonly Button _settings;
        
        public StartMenuView(VisualElement root, UIManager manager) : base(root, manager)
        {
            _story = Root.Q<Button>("story");
            _playlists = Root.Q<Button>("playlists");
            _multiplayer = Root.Q<Button>("multiplayer");
            _editor = Root.Q<Button>("editor");
            _settings = Root.Q<Button>("settings");
        }

        public override void Initialize()
        {
            _story.RegisterCallback<ClickEvent>(OpenStory);
            _playlists.RegisterCallback<ClickEvent>(OpenPlaylists);
            _multiplayer.RegisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.RegisterCallback<ClickEvent>(OpenEditor);
            _settings.RegisterCallback<ClickEvent>(OpenSettings);
        }
        public override void Dispose()
        {
            _story.UnregisterCallback<ClickEvent>(OpenStory);
            _playlists.UnregisterCallback<ClickEvent>(OpenPlaylists);
            _multiplayer.UnregisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.UnregisterCallback<ClickEvent>(OpenEditor);
            _settings.UnregisterCallback<ClickEvent>(OpenSettings);
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        public override void Show()
        {
            base.Show();
            CancelAction.performed += OpenCancelWindow;
        }
        public override void Hide()
        {
            base.Hide();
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
            SceneManager.LoadScene("Game");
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
            Hide();
            Manager.Show<SettingsView>();
        }
    }
}