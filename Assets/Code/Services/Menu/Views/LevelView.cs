using BH.Core.Extensions;
using BH.GamePlayer.Models;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    public class LevelView : View
    {
        private readonly GameData _gameData;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _back;
        private readonly Button _play;
        private readonly Image _logo;
        private readonly Label _name;
        private readonly Label _description;

        private LevelPlayerInfo _playerInfo;
        private readonly PlayerLifeOptionsView _lifeOptionsView;
        private readonly PlayerSpeedOptionsView _speedOptionsView;
        private readonly Toggle _checkpointsToggle;
        private readonly Toggle _autoLevelToggle;

        public LevelView(GameData gameData, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _scopeManager = scopeManager;
            _back = Root.Q<Button>("back");
            _play = Root.Q<Button>("play");
            _logo = Root.Q<Image>("logo");
            _name = Root.Q<Label>("name");
            _description = Root.Q<Label>("description");
            
            _playerInfo = LevelPlayerInfo.CreateDefault();
            _lifeOptionsView = new PlayerLifeOptionsView(_playerInfo.LifeCount, root.Q("life-options"));
            _speedOptionsView = new PlayerSpeedOptionsView(_playerInfo.Speed, root.Q("speed-options"));
            _checkpointsToggle = root.Q<Toggle>("checkpoints-toggle");
            _autoLevelToggle = root.Q<Toggle>("auto-level-toggle");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _back.RegisterCallback<ClickEvent>(Close);
            _play.RegisterCallback<ClickEvent>(Play);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _back.UnregisterCallback<ClickEvent>(Close);
            _play.UnregisterCallback<ClickEvent>(Play);
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            
            _gameData.AssertMeta();
            _logo.image = _gameData.MetaInfo.Logo;
            _name.text = _gameData.MetaInfo.Meta.LevelName.ToStringItem();
            _description.text = _gameData.MetaInfo.Meta.LevelDescription.ToStringItem();
            
            _playerInfo = LevelPlayerInfo.CreateDefault();
            _lifeOptionsView.Initialize();
            _lifeOptionsView.SetValueWithoutNotify(_playerInfo.LifeCount);
            _speedOptionsView.Initialize();
            _speedOptionsView.SetValueWithoutNotify(_playerInfo.Speed);
            _checkpointsToggle.value = _playerInfo.UseCheckpoints;
            _autoLevelToggle.value = _playerInfo.AutoLevel;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            
            _gameData.ClearMeta();
            _logo.image = null;
            _name.text = null;
            _description.text = null;
            
            _lifeOptionsView.Dispose();
            _speedOptionsView.Dispose();
        }

        private void Close(ClickEvent e)
        {
            Hide();
        }
        private void Play(ClickEvent e)
        {
            _gameData.SetPlayerInfo(new LevelPlayerInfo(_checkpointsToggle.value,
                _autoLevelToggle.value, _lifeOptionsView.LifeCount, _speedOptionsView.Speed));
            _scopeManager.Load("Game");
        }
    }
}