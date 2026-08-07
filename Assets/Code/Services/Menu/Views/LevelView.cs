using BH.Core.Extensions;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    // Everything on this screen comes from metadata.json alone - never level.json. That split is the
    // whole point of the metadata file: presenting a level has to stay cheap enough that a browser
    // can list hundreds of them. The age rating and descriptors are LevelMeta fields; Authors is
    // LevelMeta.LevelAuthors and Licenses is LevelMeta.ResourcesMeta plus the game's own licensing
    // assets - none of which needs the level's contents.

    public class LevelView : View
    {
        private readonly GameData _gameData;
        private readonly ScopeManager _scopeManager;
        private readonly LevelAuthorsView _authorsView;
        private readonly LevelLicensesView _licensesView;

        private readonly Button _back;
        private readonly Button _play;
        private readonly Button _authors;
        private readonly Button _licenses;
        private readonly Image _logo;
        private readonly Label _name;
        private readonly Label _description;

        private readonly Label _ageRating;
        private readonly Label _contentDescriptors;

        private LevelPlayerInfo _playerInfo;
        private readonly PlayerLifeOptionsView _lifeOptionsView;
        private readonly PlayerSpeedOptionsView _speedOptionsView;
        private readonly Toggle _checkpointsToggle;
        private readonly Toggle _autoLevelToggle;

        public LevelView(GameData gameData, ScopeManager scopeManager,
            LevelAuthorsView authorsView, LevelLicensesView licensesView,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _scopeManager = scopeManager;
            _authorsView = authorsView;
            _licensesView = licensesView;

            _back = Root.Q<Button>("back");
            _play = Root.Q<Button>("play");
            _authors = Root.Q<Button>("authors");
            _licenses = Root.Q<Button>("licenses");
            _logo = Root.Q<Image>("logo");
            _name = Root.Q<Label>("name");
            _description = Root.Q<Label>("description");

            _ageRating = Root.Q<Label>("age-rating");
            _contentDescriptors = Root.Q<Label>("content-descriptors");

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
            _authors.RegisterCallback<ClickEvent>(OpenAuthors);
            _licenses.RegisterCallback<ClickEvent>(OpenLicenses);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _back.UnregisterCallback<ClickEvent>(Close);
            _play.UnregisterCallback<ClickEvent>(Play);
            _authors.UnregisterCallback<ClickEvent>(OpenAuthors);
            _licenses.UnregisterCallback<ClickEvent>(OpenLicenses);
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _gameData.AssertMeta();
            var meta = _gameData.MetaInfo.Meta;

            _logo.image = _gameData.MetaInfo.Logo;
            _name.text = meta.LevelName.ToStringItem();
            _description.text = meta.LevelDescription.ToStringItem();

            _ageRating.text = LicensingDisplayUtils.GetAgeRatingLabel(meta.LevelAgeRating);
            _contentDescriptors.text = LicensingDisplayUtils.GetDescriptorsSummary(meta.LevelContentDescriptors);

            _playerInfo = LevelPlayerInfo.Default;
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
            _ageRating.text = null;
            _contentDescriptors.text = null;

            _lifeOptionsView.Dispose();
            _speedOptionsView.Dispose();
        }

        // The modals are declared inside this screen's own UXML, so leaving would otherwise only
        // hide their parent and they would still be open next time. Closed from the click handlers rather
        // than from HideImpl on purpose: HideImpl already runs inside ViewManager's own hide pass,
        // and asking the manager to hide a second view from in there re-enters its stack.
        private void Close(ClickEvent e)
        {
            CloseModals();
            Hide();
        }
        private void OpenAuthors(ClickEvent e)
        {
            _authorsView.Show();
        }
        private void OpenLicenses(ClickEvent e)
        {
            _licensesView.Show();
        }
        private void CloseModals()
        {
            _authorsView.Hide();
            _licensesView.Hide();
        }
        private void Play(ClickEvent e)
        {
            CloseModals();
            _gameData.SetPlayerInfo(new LevelPlayerInfo(_checkpointsToggle.value,
                _autoLevelToggle.value, _lifeOptionsView.LifeCount, _speedOptionsView.Speed, LaunchSource.Menu));
            _scopeManager.Load("Game");
        }
    }
}
