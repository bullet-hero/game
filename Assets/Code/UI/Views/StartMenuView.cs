using UI.Base;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class StartMenuView : UIView
    {
        private Button _story;
        private Button _levels;
        private Button _multiplayer;
        private Button _editor;
        private Button _settings;
        
        public StartMenuView(VisualElement root, UIManager manager) : base(root, manager, true)
        {
            
        }

        public override void Initialize()
        {
            _story = Root.Q<Button>("story");
            _levels = Root.Q<Button>("levels");
            _multiplayer = Root.Q<Button>("multiplayer");
            _editor = Root.Q<Button>("editor");
            _settings = Root.Q<Button>("settings");
            
            _story.RegisterCallback<ClickEvent>(OpenStory);
            _levels.RegisterCallback<ClickEvent>(OpenLevels);
            _multiplayer.RegisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.RegisterCallback<ClickEvent>(OpenEditor);
            _settings.RegisterCallback<ClickEvent>(OpenSettings);
        }
        public override void Dispose()
        {
            _story.UnregisterCallback<ClickEvent>(OpenStory);
            _levels.UnregisterCallback<ClickEvent>(OpenLevels);
            _multiplayer.UnregisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.UnregisterCallback<ClickEvent>(OpenEditor);
            _settings.UnregisterCallback<ClickEvent>(OpenSettings);
        }

        private void OpenStory(ClickEvent e)
        {
            
        }
        private void OpenLevels(ClickEvent e)
        {
            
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