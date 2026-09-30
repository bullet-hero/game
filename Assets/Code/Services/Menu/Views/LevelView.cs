using System;
using System.Globalization;
using System.IO;
using System.Text;
using BH.SDK.Models;
using BH.SDK.Models.Statistics;
using BH.Core.Services;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.Statistics;
using BH.Services.Shared.ViewsUnmanaged;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using BH.Shared.Localization;

namespace BH.Services.Menu.Views
{
    // Everything on this screen comes from metadata.json alone - never level.json. That split is the
    // whole point of the metadata file: presenting a level has to stay cheap enough that a browser
    // can list hundreds of them. The age rating is a LevelMeta field; Authors is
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

        // WHO MADE IT, IN ONE LINE, beside the cover. The Authors modal is still there and still
        // holds the full list with each author's url - what it is bad at is being read while a
        // player decides whether to play, which is a glance rather than a click.
        private readonly Label _authorsLine;

        // WHO MADE THE MUSIC, under the level's own authors and quieter than them. The row is
        // hidden rather than left empty when there is nothing to say - see ShowImpl, and the cover
        // right above it for the same call. Which record it names is ResourceCreditUtils' answer,
        // read from metadata.json like everything else on this screen.
        private readonly Label _musicLine;
        private readonly VisualElement _musicContainer;

        // SHOWN FOR A DECLARED YES AND NOTHING ELSE. LevelMeta.ContainsAiContent is the one answer -
        // the level, its cover or any resource record saying Yes - and an unspecified declaration is
        // unknown, so it says nothing here rather than something reassuring.
        private readonly Label _aiLine;
        private readonly VisualElement _aiContainer;

        private readonly Label _identityLine;

        private LevelPlayerInfo _playerInfo;
        private readonly PlayerLifeOptionsView _lifeOptionsView;
        private readonly PlayerSpeedOptionsView _speedOptionsView;
        private readonly Toggle _checkpointsToggle;
        private readonly Toggle _noCollisionToggle;
        private readonly DropdownField _botField;
        private readonly LocalizedEnumDropdown<BotKind> _bot;
        private readonly IntegerField _seed;

        private readonly VisualElement _playerOptions;
        private readonly VisualElement _recordContainer;
        private readonly Label _recordBest;
        private readonly Label _recordAttempts;
        private readonly Label _recordClears;
        private readonly Button _seedRandomize;
        private readonly Button _seedClear;

        private readonly ILocalizedText _text;
        private readonly StatisticsService _statistics;
        private readonly LevelsCache _levelsCache;
        private readonly LaunchArgsService _launchArgs;
        private readonly KeybindingsService _keybindings;
        private readonly UpdateRequiredView _updateRequired;
        private readonly GameSavesService _saves;
        private readonly Label _recordNewer;

        private IDisposable _cancelDisposable;

        public LevelView(GameData gameData, ScopeManager scopeManager,
            LevelAuthorsView authorsView, LevelLicensesView licensesView,
            LocalizationService localization, ILocalizedText text, StatisticsService statistics,
            LevelsCache levelsCache, LaunchArgsService launchArgs, KeybindingsService keybindings,
            UpdateRequiredView updateRequired, GameSavesService saves, VisualElement root) : base(root)
        {
            _updateRequired = updateRequired;
            _saves = saves;
            _recordNewer = root.Q<Label>("record-newer");
            _keybindings = keybindings;
            _levelsCache = levelsCache;
            _launchArgs = launchArgs;
            _statistics = statistics;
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
            _authorsLine = Root.Q<Label>("authors-line");
            _musicLine = Root.Q<Label>("music-line");
            _musicContainer = Root.Q<VisualElement>("music-container");
            _aiLine = Root.Q<Label>("ai-line");
            _aiContainer = Root.Q<VisualElement>("ai-container");
            _identityLine = Root.Q<Label>("identity-line");

            _lifeOptionsView = new PlayerLifeOptionsView(_playerInfo.LifeCount, root.Q("life-options"));
            _speedOptionsView = new PlayerSpeedOptionsView(_playerInfo.Speed, root.Q("speed-options"));
            _checkpointsToggle = root.Q<Toggle>("checkpoints-toggle");
            _noCollisionToggle = root.Q<Toggle>("no-collision-toggle");
            _botField = root.Q<DropdownField>("bot-kind");
            _bot = new LocalizedEnumDropdown<BotKind>(_botField, text);
            _seed = root.Q<IntegerField>("seed-value");

            _playerOptions = root.Q<VisualElement>("player-options");
            _recordContainer = root.Q<VisualElement>("record-container");
            _recordBest = root.Q<Label>("record-best");
            _recordAttempts = root.Q<Label>("record-attempts");
            _recordClears = root.Q<Label>("record-clears");
            _seedRandomize = root.Q<Button>("seed-randomize");
            _seedClear = root.Q<Button>("seed-clear");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _bot.Register();

            _authorsLine.RegisterCallback<PointerUpLinkTagEvent>(OpenCreditLink);
            _musicLine.RegisterCallback<PointerUpLinkTagEvent>(OpenCreditLink);
            _back.RegisterCallback<ClickEvent>(Close);
            _play.RegisterCallback<ClickEvent>(Play);
            _authors.RegisterCallback<ClickEvent>(OpenAuthors);
            _licenses.RegisterCallback<ClickEvent>(OpenLicenses);
            _seedRandomize.RegisterCallback<ClickEvent>(RandomizeSeed);
            _seedClear.RegisterCallback<ClickEvent>(ClearSeed);

            // THE RECORD FOLLOWS THE OPTIONS, because a record belongs to the conditions it was set
            // under: three lives at half speed is not the same achievement as one life at double,
            // and this screen is where the player picks between them.
            //
            // Caught on the CONTAINER rather than on each control, since a ChangeEvent bubbles and
            // the two option views expose no event of their own - subscribing properly would mean
            // giving both of them one, for a screen that only wants to know that something moved.
            // One registration per value type is what a bubbling handler costs.
            _playerOptions?.RegisterCallback<ChangeEvent<int>>(OnOptionsChanged);
            _playerOptions?.RegisterCallback<ChangeEvent<float>>(OnOptionsChanged);
            _playerOptions?.RegisterCallback<ChangeEvent<bool>>(OnOptionsChanged);
            _playerOptions?.RegisterCallback<ChangeEvent<string>>(OnOptionsChanged);
            _playerOptions?.RegisterCallback<ChangeEvent<ToggleButtonGroupState>>(OnOptionsChanged);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _bot.Dispose();
            _authorsLine.UnregisterCallback<PointerUpLinkTagEvent>(OpenCreditLink);
            _musicLine.UnregisterCallback<PointerUpLinkTagEvent>(OpenCreditLink);
            _back.UnregisterCallback<ClickEvent>(Close);
            _play.UnregisterCallback<ClickEvent>(Play);
            _authors.UnregisterCallback<ClickEvent>(OpenAuthors);
            _licenses.UnregisterCallback<ClickEvent>(OpenLicenses);
            _seedRandomize.UnregisterCallback<ClickEvent>(RandomizeSeed);
            _seedClear.UnregisterCallback<ClickEvent>(ClearSeed);

            _playerOptions?.UnregisterCallback<ChangeEvent<int>>(OnOptionsChanged);
            _playerOptions?.UnregisterCallback<ChangeEvent<float>>(OnOptionsChanged);
            _playerOptions?.UnregisterCallback<ChangeEvent<bool>>(OnOptionsChanged);
            _playerOptions?.UnregisterCallback<ChangeEvent<string>>(OnOptionsChanged);
            _playerOptions?.UnregisterCallback<ChangeEvent<ToggleButtonGroupState>>(OnOptionsChanged);
        }

        private void OnOptionsChanged<T>(ChangeEvent<T> e) => RefreshRecord();

        // READS FROM MEMORY ONLY. The browser this screen was opened from has already prefetched the
        // level, so the record is there; a level somehow not prefetched simply shows nothing rather
        // than making the screen wait on a disk read while the player is choosing options.
        private void RefreshRecord()
        {
            if (_recordContainer == null) return;

            var meta = _gameData.MetaInfo.Meta;
            RefreshNewerWarning(meta);
            if (meta == null || !_statistics.TryGetLevel(meta.LevelId, out var stats) || !stats.HasValue)
            {
                ShowNoRecord();
                return;
            }

            _recordContainer.style.display = DisplayStyle.Flex;
            _recordAttempts.text = stats.Attempts.ToString(CultureInfo.InvariantCulture);
            _recordClears.text = stats.Clears.ToString(CultureInfo.InvariantCulture);

            // The record of the profile SELECTED RIGHT NOW, not the best of all of them: the point
            // of the row is telling the player what the settings under their hand are worth.
            // The bot's index IS the enum value - BotKind starts at None = 0 and every member is
            // offered, in order - the same reading back LocalizedEnumDropdown does: parsing the
            // visible string stops working the moment the language changes.
            var profile = RunProfile.FromLaunch(_lifeOptionsView.LifeCount, _speedOptionsView.Speed,
                _checkpointsToggle.value, (BotKind)_botField.index, _noCollisionToggle.value);

            var record = stats.GetRecord(profile);
            _recordBest.text = record == null
                ? _text.Get("menu_levelview_record-none")
                : StatisticsMath.FormatProgress(record.Progress);
        }

        // The whole row goes away for a level never played. An empty one would read as a level
        // played badly rather than as one never opened, and there is nothing to say yet.
        // A NEWER STATISTICS FILE WAS NOT READ, so the record above it is empty - and what happens to
        // the file next is the thing worth a sentence: the next run of the level writes over it,
        // unless game saves are suppressed, in which case nothing does.
        private void RefreshNewerWarning(LevelMeta meta)
        {
            if (_recordNewer == null) return;

            var newer = meta != null && _statistics.IsLevelNewerOnDisk(meta.LevelId);
            _recordNewer.style.display = newer ? DisplayStyle.Flex : DisplayStyle.None;
            if (!newer) return;

            _recordNewer.text = _text.Get(_saves.Suppressed
                ? "menu_levelview_record-newer-suppressed"
                : "menu_levelview_record-newer");
        }

        private void ShowNoRecord()
        {
            _recordContainer.style.display = DisplayStyle.None;
            _recordBest.text = _text.Get("menu_levelview_record-none");
            _recordAttempts.text = "0";
            _recordClears.text = "0";
        }

        // Both only touch the field - this screen commits nothing until Play, so there is no
        // operation and nothing to undo, unlike the identically named pair on the editor's Core tab
        // which edits the level's own stored seed.
        private void RandomizeSeed(ClickEvent e) => _seed.value = SettingsGroup.GenerateSeed();
        private void ClearSeed(ClickEvent e) => _seed.value = LevelRules.NullSeed;

        protected override void ShowImpl()
        {
            base.ShowImpl();

            // THIS SCREEN NEVER ANSWERED BACK, and it is the only one in the menu that did not:
            // Escape and a pad's Back both did nothing here, so the only way out was the Back
            // BUTTON. It goes through the same Close the button does, modals and selection
            // included - leaving by a different route would leave `GameData` holding a level the
            // player just walked away from.
            _cancelDisposable = _keybindings.SubscribeCancelWindow(CloseFromCancel);

            _gameData.AssertMeta();
            var meta = _gameData.MetaInfo.Meta;

            // HIDDEN, NOT LEFT EMPTY. The cover is sized by the height of its half of the hero and
            // takes its width from that, so a level with no cover would otherwise hold a blank square
            // open beside the authors and the rating for nothing. Hidden, the facts start at the
            // left edge and the description keeps the half below them either way.
            var logo = _gameData.MetaInfo.Logo;
            _logo.image = logo;
            _logo.style.display = logo == null ? DisplayStyle.None : DisplayStyle.Flex;
            _name.text = _localization.Resolve(meta.LevelName);
            _description.text = _localization.Resolve(meta.LevelDescription);

            _ageRating.text = _text.GetOr(EnumKeys.Key(meta.LevelAgeRating),
                LicensingDisplayUtils.GetAgeRatingLabel(meta.LevelAgeRating));
            _authorsLine.text = BuildAuthorsLine(meta);

            // HIDDEN, NOT LEFT EMPTY, for the cover's own reason a few lines up: a level with no
            // resource records would otherwise hold a blank row open between the authors and the
            // rating. Empty is the answer ResourceCreditUtils gives when there is nothing to say.
            var musicLine = ResourceCreditUtils.TryGetFeaturedMusic(meta, out var musicRecord)
                ? ResourceCreditUtils.BuildMusicLine(musicRecord, _localization, _text, linked: true)
                : string.Empty;
            _musicLine.text = musicLine;
            _musicContainer.style.display = string.IsNullOrEmpty(musicLine)
                ? DisplayStyle.None
                : DisplayStyle.Flex;

            var containsAi = meta.ContainsAiContent();
            _aiLine.text = containsAi ? _text.Get("menu_levelview_ai-content") : string.Empty;
            _aiContainer.style.display = containsAi ? DisplayStyle.Flex : DisplayStyle.None;

            _identityLine.text = BuildIdentityLine(_gameData.MetaInfo);

            // THE COMMAND LINE SEEDS THE CONTROLS AND THEN PRESSES THE BUTTON, rather than
            // building a launch of its own beside them: whatever `--speed`/`--lives`/`--bot`/
            // `--seed` asked for is visible on this card for the instant it is up, and the run that
            // starts is provably the one those controls describe - there is one Play path, not two.
            var autoPlay = _launchArgs.TryTakeAutoPlay();

            // Back to Options from a run reopens this card with the options that run was launched
            // with (GameData.TryTakeLaunchOptions); the handoff is consumed here, so PlayerInfo goes too.
            if (autoPlay) _playerInfo = _launchArgs.PlayerInfo;
            else if (_gameData.TryTakeLaunchOptions(out var previous))
            {
                _playerInfo = previous;
                _gameData.ClearPlayerInfo();
            }
            else _playerInfo = LevelPlayerInfo.Default;
            _lifeOptionsView.Initialize();
            _lifeOptionsView.SetValueWithoutNotify(_playerInfo.LifeCount);
            _speedOptionsView.Initialize();
            _speedOptionsView.SetValueWithoutNotify(_playerInfo.Speed);
            _checkpointsToggle.value = _playerInfo.UseCheckpoints;
            _noCollisionToggle.value = _playerInfo.NoCollision;
            _bot.SetValueWithoutNotify(_playerInfo.Bot);
            _seed.value = _playerInfo.Seed;

            RefreshRecord();

            if (autoPlay) StartPlay();
        }

        protected override void HideImpl()
        {
            base.HideImpl();

            _cancelDisposable?.Dispose();
            _cancelDisposable = null;

            _logo.image = null;
            _name.text = null;
            _description.text = null;
            _ageRating.text = null;
            _authorsLine.text = null;

            // The row is shown again here, not only cleared: the next level starts from a known
            // state rather than from whatever the last one happened to hide.
            _musicLine.text = null;
            _musicContainer.style.display = DisplayStyle.Flex;
            _aiLine.text = null;
            _aiContainer.style.display = DisplayStyle.Flex;

            _identityLine.text = null;

            _lifeOptionsView.Dispose();
            _speedOptionsView.Dispose();
        }

        // The modals are declared inside this screen's own UXML, so leaving would otherwise only
        // hide their parent and they would still be open next time. Closed from the click handlers rather
        // than from HideImpl on purpose: HideImpl already runs inside ViewManager's own hide pass,
        // and asking the manager to hide a second view from in there re-enters its stack.
        /// <summary> Escape, a pad's Back - the same exit the Back button is. </summary>
        private void CloseFromCancel() => Close(null);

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

        // Joined here rather than in the SDK because the separator is a UI decision and the names
        // are IString - they resolve through the same localization service every other level
        // string does. An empty list produces an empty line rather than a placeholder: a level
        // with no authors credited should show nothing, not the word "none".
        // WHICH LEVEL THIS ACTUALLY IS, in one line: the source it was found through, the LevelId
        // its statistics are filed under, and the folder holding it when that folder is not simply
        // the id. Those three are what separate a builtin level from the copy somebody made of it -
        // the copy shares its name, its cover, its authors and its rating, and differs in all three
        // of these.
        //
        // The FOLDER is included only when it says something the id does not. A level in
        // persistentData lives in a folder NAMED by its id, so printing both would be the same guid
        // twice; a builtin level lives in a folder named by a slug, and a workshop one will live in
        // a folder named by whatever the store calls it. That is the case worth showing.
        private string BuildIdentityLine(in LevelMetaInfo info)
        {
            if (info.IsNotValid()) return string.Empty;

            var builder = new StringBuilder();

            var sourceId = _levelsCache.SourceOf(info);
            if (!string.IsNullOrEmpty(sourceId))
                builder.Append(_text.GetOr("root_level-source_" + sourceId, sourceId)).Append(" · ");

            var levelId = info.Meta.LevelId.value.ToString();
            builder.Append(levelId);

            var folder = info.LevelDirectory?.Name;
            if (string.IsNullOrEmpty(folder) && !string.IsNullOrEmpty(info.BaseLocation))
                folder = Path.GetFileName(info.BaseLocation.TrimEnd('/', '\\'));

            if (!string.IsNullOrEmpty(folder)
                && !string.Equals(folder, levelId, StringComparison.OrdinalIgnoreCase))
                builder.Append(" · ").Append(folder);

            return builder.ToString();
        }

        private string BuildAuthorsLine(LevelMeta meta)
        {
            if (meta?.LevelAuthors == null || meta.LevelAuthors.Count == 0) return string.Empty;

            var builder = new StringBuilder();
            foreach (var author in meta.LevelAuthors)
            {
                var name = _localization.Resolve(author?.Name);
                if (string.IsNullOrWhiteSpace(name)) continue;

                if (builder.Length > 0) builder.Append(", ");
                builder.Append(ResourceCreditUtils.Link(name, author.Url));
            }

            return builder.ToString();
        }

        // A CREDIT WITH AN ADDRESS OPENS IT, straight from the card - the modal still lists every
        // url, but the name a player reads first is the one they would tap. Only an address reaches
        // here: ResourceCreditUtils.Link writes a tag around nothing else, so linkID is always one.
        private static void OpenCreditLink(PointerUpLinkTagEvent e)
        {
            if (ResourceCreditUtils.IsLinkable(e.linkID)) Application.OpenURL(e.linkID.Trim());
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

        private void Play(ClickEvent e) => StartPlay();

        private void StartPlay()
        {
            CloseModals();

            // The browser already refuses a newer level on the way in; this is the same answer for a
            // launch that reached this screen some other way, and it keeps the player in the menu.
            if (_gameData.MetaInfo.NewerThanThisBuild)
            {
                _updateRequired.Open(UpdateRequiredReason.Level);
                return;
            }

            // A negative seed is not a second "unset" - it is a typo, and clamping it to unset is
            // the only reading that cannot silently pin a run to a number nobody chose.
            var seed = LevelRules.ClampSeed(_seed.value);

            _gameData.SetPlayerInfo(new LevelPlayerInfo(_checkpointsToggle.value,
                _bot.Value.Value, _lifeOptionsView.LifeCount, _speedOptionsView.Speed, seed,
                LaunchSource.Menu, _noCollisionToggle.value));
            _scopeManager.Load("Game");
        }
    }
}