using BH.Player.Models;
using Core;
using Core.Extensions;
using Services.Menu.ViewsUnmanaged;
using Services.Root;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;

namespace Services.Menu.Views
{
    public class LevelView : View
    {
        private readonly GameData _gameData;
        private readonly Button _back;
        private readonly Button _play;
        private readonly Image _logo;
        private readonly Label _name;
        private readonly Label _description;

        private LevelPlayerInfo _playerInfo;
        private readonly PlayerLifeOptionsView _lifeOptionsView;

        public LevelView(GameData gameData, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _back = Root.Q<Button>("back");
            _play = Root.Q<Button>("play");
            _logo = Root.Q<Image>("logo");
            _name = Root.Q<Label>("name");
            _description = Root.Q<Label>("description");
            
            _playerInfo = LevelPlayerInfo.CreateDefault();
            _lifeOptionsView = new PlayerLifeOptionsView(_playerInfo.LifeCount, root.Q("life-options"));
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
            _logo.image = _gameData.LevelInfo.Logo;
            _name.text = _gameData.LevelInfo.Meta.LevelName.ToStringItem();
            _description.text = _gameData.LevelInfo.Meta.LevelDescription.ToStringItem();
            
            _playerInfo = LevelPlayerInfo.CreateDefault();
            _lifeOptionsView.Initialize();
            _lifeOptionsView.SetValueWithoutNotify(_playerInfo.LifeCount);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            
            _gameData.ClearMeta();
            _logo.image = null;
            _name.text = null;
            _description.text = null;
            
            _lifeOptionsView.Dispose();
        }

        private void Close(ClickEvent e)
        {
            Hide();
        }
        private void Play(ClickEvent e)
        {
            _playerInfo = new LevelPlayerInfo(true, false, _lifeOptionsView.LifeCount, 1f);
            
            // TODO add play info
            // TODO load play scene (or maybe not?)
            Debug.Log("Play");
        }
    }
}