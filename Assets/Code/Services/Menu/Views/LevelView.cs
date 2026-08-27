using BH.Core.Services;
using BH.Core.Extensions;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using SimpleUITK;
using UnityEngine.UIElements;
using BH.Shared.Localization;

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
        private readonly LocalizationService _localization;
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
        private readonly DropdownField _botField;
        private readonly LocalizedEnumDropdown<BotKind> _bot;
        private readonly BotWarningLabel _botWarning;
        private readonly IntegerField _seed;
        private readonly Button _seedRandomize;
        private readonly Button _seedClear;

        private readonly ILocalizedText _text;

        public LevelView(GameData gameData, ScopeManager scopeManager,
            LevelAuthorsView authorsView, LevelLicensesView licensesView,
            LocalizationService localization, ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _localization = localization;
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
            _botField = root.Q<DropdownField>("bot-kind");
            _bot = new LocalizedEnumDropdown<BotKind>(_botField, text);
            _botWarning = new BotWarningLabel(root.Q<Label>("bot-warning"), text);
            _seed = root.Q<IntegerField>("seed-value");
            _seedRandomize = root.Q<Button>("seed-randomize");
            _seedClear = root.Q<Button>("seed-clear");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _bot.Register();

            // Driven off the FIELD rather than off the localized wrapper, because what the line
            // answers is "what would pressing Play cost now" - a question about the current
            // selection, not about the moment it changed.
            _botField.RegisterValueChangedCallback(OnBotChanged);
            _back.RegisterCallback<ClickEvent>(Close);
            _play.RegisterCallback<ClickEvent>(Play);
            _authors.RegisterCallback<ClickEvent>(OpenAuthors);
            _licenses.RegisterCallback<ClickEvent>(OpenLicenses);
            _seedRandomize.RegisterCallback<ClickEvent>(RandomizeSeed);
            _seedClear.RegisterCallback<ClickEvent>(ClearSeed);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _bot.Dispose();
            _botField.UnregisterValueChangedCallback(OnBotChanged);
            _back.UnregisterCallback<ClickEvent>(Close);
            _play.UnregisterCallback<ClickEvent>(Play);
            _authors.UnregisterCallback<ClickEvent>(OpenAuthors);
            _licenses.UnregisterCallback<ClickEvent>(OpenLicenses);
            _seedRandomize.UnregisterCallback<ClickEvent>(RandomizeSeed);
            _seedClear.UnregisterCallback<ClickEvent>(ClearSeed);
        }

        // Both only touch the field - this screen commits nothing until Play, so there is no
        // operation and nothing to undo, unlike the identically named pair on the editor's Core tab
        // which edits the level's own stored seed.
        // The index IS the enum value - BotKind starts at None = 0 and every member is offered, in
        // order - which is the same reading back LocalizedEnumDropdown does, and for the same reason:
        // parsing the visible string stops working the moment the language changes.
        private void OnBotChanged(ChangeEvent<string> e) => _botWarning.Apply((BotKind)_botField.index);

        private void RandomizeSeed(ClickEvent e) => _seed.value = SettingsGroup.GenerateSeed();
        private void ClearSeed(ClickEvent e) => _seed.value = LevelRules.NullSeed;

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _gameData.AssertMeta();
            var meta = _gameData.MetaInfo.Meta;

            _logo.image = _gameData.MetaInfo.Logo;
            _name.text = _localization.Resolve(meta.LevelName);
            _description.text = _localization.Resolve(meta.LevelDescription);

            _ageRating.text = _text.GetOr(EnumKeys.Key(meta.LevelAgeRating),
                LicensingDisplayUtils.GetAgeRatingLabel(meta.LevelAgeRating));
            _contentDescriptors.text = LicensingDisplayUtils.GetDescriptorsSummary(meta.LevelContentDescriptors);

            _playerInfo = LevelPlayerInfo.Default;
            _lifeOptionsView.Initialize();
            _lifeOptionsView.SetValueWithoutNotify(_playerInfo.LifeCount);
            _speedOptionsView.Initialize();
            _speedOptionsView.SetValueWithoutNotify(_playerInfo.Speed);
            _checkpointsToggle.value = _playerInfo.UseCheckpoints;
            _bot.SetValueWithoutNotify(_playerInfo.Bot);
            _botWarning.Apply(_playerInfo.Bot);
            _seed.value = _playerInfo.Seed;
        }
        protected override void HideImpl()
        {
            base.HideImpl();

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

            // CLEARED HERE AND NOT IN HideImpl, for the same reason the modals are: a hide is not
            // only the author leaving this card. ViewManager.Clear hides every view before disposing
            // it, so tearing MenuScope down after Play ran ClearMeta on the way out and GameEntryPoint
            // then read a null LevelDirectory - the selection is exactly what has to SURVIVE that
            // teardown, since GameData is how a level crosses from one scope to the next.
            _gameData.ClearMeta();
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

            // A negative seed is not a second "unset" - it is a typo, and clamping it to unset is
            // the only reading that cannot silently pin a run to a number nobody chose.
            var seed = LevelRules.ClampSeed(_seed.value);

            _gameData.SetPlayerInfo(new LevelPlayerInfo(_checkpointsToggle.value,
                _bot.Value.Value, _lifeOptionsView.LifeCount, _speedOptionsView.Speed, seed,
                LaunchSource.Menu));
            _scopeManager.Load("Game");
        }
    }
}
