using System;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Localization;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Editor-side counterpart of Services.Menu.Views.LevelView - same player-options (life/speed/
    // checkpoints/auto-level) setup before starting gameplay, but bound to the "play-view" tab
    // inside LevelSettingsView instead of its own full screen (name/description/logo are already
    // covered by the Metadata tab). Play ASKS about unsaved edits and then hands off to the real
    // Game scope via ScopeManager, tagging LaunchSource.Editor so the pause/result menu knows to
    // offer "back to editor" (see EditorEntryPoint's resume check).
    public class EditorLevelView : View
    {
        private readonly GameData _gameData;
        private readonly UnsavedChangesGuard _unsavedChanges;
        private readonly ScopeManager _scopeManager;

        private readonly Button _play;
        private readonly BusyButtonView _playBusy;

        private IDisposable _playBusyHandle;

        private readonly PlayerLifeOptionsView _lifeOptionsView;
        private readonly PlayerSpeedOptionsView _speedOptionsView;
        private readonly Toggle _checkpointsToggle;
        private readonly Toggle _noCollisionToggle;
        private readonly DropdownField _botField;
        private readonly LocalizedEnumDropdown<BotKind> _bot;
        private readonly BotWarningLabel _botWarning;
        private readonly IntegerField _seed;
        private readonly Button _seedRandomize;
        private readonly Button _seedClear;

        public EditorLevelView(GameData gameData, UnsavedChangesGuard unsavedChanges,
            ScopeManager scopeManager,
            BusyGateService busy, ILocalizedText text, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _unsavedChanges = unsavedChanges;
            _scopeManager = scopeManager;

            _play = Root.Q<Button>("play");

            // Play may SAVE before it hands off to the Game scope, so it is a write button - and the
            // one whose press must not be repeatable, since the second one would load the scope twice.
            _playBusy = new BusyButtonView(busy, _play);

            _lifeOptionsView = new PlayerLifeOptionsView(LevelPlayerInfo.Default.LifeCount, root.Q("life-options"));
            _speedOptionsView = new PlayerSpeedOptionsView(LevelPlayerInfo.Default.Speed, root.Q("speed-options"));
            _checkpointsToggle = root.Q<Toggle>("checkpoints-toggle");
            _noCollisionToggle = root.Q<Toggle>("no-collision-toggle");
            _botField = root.Q<DropdownField>("bot-kind");
            _bot = new LocalizedEnumDropdown<BotKind>(_botField, text);
            _botWarning = new BotWarningLabel(root.Q<Label>("bot-warning"), text);
            _seed = root.Q<IntegerField>("seed-value");
            _seedRandomize = root.Q<Button>("seed-randomize");
            _seedClear = root.Q<Button>("seed-clear");
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _bot.Register();

            // THIS TAB LAUNCHES THE GAME SCREEN, so it pays exactly what the menu's own picker pays -
            // the warm bot's bake runs on every launch, round trip included. The editor's SEPARATE
            // preview player (Settings > Game Editor > Player) is the one that does not, because it
            // never goes through GameEntryPoint at all.
            _botField.RegisterValueChangedCallback(OnBotChanged);
            _play.RegisterCallback<ClickEvent>(Play);
            _playBusyHandle = _playBusy.Register();
            _seedRandomize.RegisterCallback<ClickEvent>(RandomizeSeed);
            _seedClear.RegisterCallback<ClickEvent>(ClearSeed);

            _lifeOptionsView.Initialize();
            _speedOptionsView.Initialize();

            _checkpointsToggle.value = LevelPlayerInfo.Default.UseCheckpoints;
            _noCollisionToggle.value = LevelPlayerInfo.Default.NoCollision;
            _bot.SetValueWithoutNotify(LevelPlayerInfo.Default.Bot);
            _botWarning.Apply(LevelPlayerInfo.Default.Bot);
            _seed.value = LevelPlayerInfo.Default.Seed;
        }

        private void OnBotChanged(ChangeEvent<string> e)
            => _botWarning.Apply((BotKind)_botField.index);

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _bot.Dispose();
            _botField.UnregisterValueChangedCallback(OnBotChanged);
            _play.UnregisterCallback<ClickEvent>(Play);
            _playBusyHandle?.Dispose();
            _seedRandomize.UnregisterCallback<ClickEvent>(RandomizeSeed);
            _seedClear.UnregisterCallback<ClickEvent>(ClearSeed);

            _lifeOptionsView.Dispose();
            _speedOptionsView.Dispose();
        }

        // Both only touch the field - this screen commits nothing until Play, so there is no
        // operation and nothing to undo, unlike the identically named pair on the Core tab which
        // edits the level's own stored seed.
        private void RandomizeSeed(ClickEvent e) => _seed.value = SettingsGroup.GenerateSeed();
        private void ClearSeed(ClickEvent e) => _seed.value = LevelRules.NullSeed;

        // PLAY USED TO SAVE SILENTLY, which is the one place the author could lose a decision without
        // being shown it: the level on disk was rewritten by pressing a button that says Play. It
        // asks now - and asks with TWO answers, since the trip back from Game re-reads the level from
        // disk and a Discard here would take the work at the return instead of at the press.
        //
        // Nothing saves after the guard on purpose: it returns true either because it saved, or
        // because there was nothing to save, and the round trip needs the file to match memory in
        // both of those cases and only those.
        private async void Play(ClickEvent e)
        {
            if (!await _unsavedChanges.ConfirmPlayAsync(default)) return;

            // A negative seed is not a second "unset" - it is a typo, and clamping it to unset is
            // the only reading that cannot silently pin a run to a number nobody chose.
            var seed = LevelRules.ClampSeed(_seed.value);

            _gameData.SetPlayerInfo(new LevelPlayerInfo(_checkpointsToggle.value, _bot.Value.Value,
                _lifeOptionsView.LifeCount, _speedOptionsView.Speed, seed, LaunchSource.Editor,
                _noCollisionToggle.value));
            _scopeManager.Load("Game");
        }
    }
}