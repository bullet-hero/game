using BH.GamePlayer.Models;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Editor-side counterpart of Services.Menu.Views.LevelView - same player-options (life/speed/
    // checkpoints/auto-level) setup before starting gameplay, but bound to the "play-view" tab
    // inside LevelSettingsView instead of its own full screen (name/description/logo are already
    // covered by the Metadata tab). Play saves the currently open level and hands off to the real
    // Game scope via ScopeManager, tagging LaunchSource.Editor so the pause/result menu knows to
    // offer "back to editor" (see EditorEntryPoint's resume check).
    public class EditorLevelView : View
    {
        private readonly GameData _gameData;
        private readonly EditorService _editorService;
        private readonly ScopeManager _scopeManager;

        private readonly Button _play;

        private readonly PlayerLifeOptionsView _lifeOptionsView;
        private readonly PlayerSpeedOptionsView _speedOptionsView;
        private readonly Toggle _checkpointsToggle;
        private readonly Toggle _autoLevelToggle;

        public EditorLevelView(GameData gameData, EditorService editorService, ScopeManager scopeManager,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _editorService = editorService;
            _scopeManager = scopeManager;

            _play = Root.Q<Button>("play");

            _lifeOptionsView = new PlayerLifeOptionsView(LevelPlayerInfo.Default.LifeCount, root.Q("life-options"));
            _speedOptionsView = new PlayerSpeedOptionsView(LevelPlayerInfo.Default.Speed, root.Q("speed-options"));
            _checkpointsToggle = root.Q<Toggle>("checkpoints-toggle");
            _autoLevelToggle = root.Q<Toggle>("auto-level-toggle");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _play.RegisterCallback<ClickEvent>(Play);

            _lifeOptionsView.Initialize();
            _speedOptionsView.Initialize();

            _checkpointsToggle.value = LevelPlayerInfo.Default.UseCheckpoints;
            _autoLevelToggle.value = LevelPlayerInfo.Default.AutoLevel;
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _play.UnregisterCallback<ClickEvent>(Play);

            _lifeOptionsView.Dispose();
            _speedOptionsView.Dispose();
        }

        private async void Play(ClickEvent e)
        {
            await _editorService.Save();

            _gameData.SetPlayerInfo(new LevelPlayerInfo(_checkpointsToggle.value, _autoLevelToggle.value,
                _lifeOptionsView.LifeCount, _speedOptionsView.Speed, LaunchSource.Editor));
            _scopeManager.Load("Game");
        }
    }
}
