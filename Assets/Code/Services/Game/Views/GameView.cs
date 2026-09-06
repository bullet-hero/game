using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.Services.Game.Services;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using UnityEngine.Pool;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Game.Views
{
    public class GameView : ViewParent, ITickable
    {
        // The two classes GameStyle.uss defines for a notch. Read as plain class-list entries, the
        // same shape safe-area-bleed has - nothing matches them from USS other than that file.
        private const string CheckpointTickClass = "checkpoint-tick";
        private const string CheckpointTickReachedClass = "checkpoint-tick--reached";

        // The third, and the one the PLAYER controls. Zero opacity rather than display or
        // visibility, because both of those also stop the element being picked - and the whole
        // promise of these three settings is that hiding the HUD does not take the pause button
        // away, only its picture. GameStyle.uss carries the rule and says the same.
        private const string HiddenClass = "hud-hidden";

        // A pip per life, and the class it wears once that life is spent. Read as plain class-list
        // entries exactly as the notch classes above are.
        private const string HealthPipClass = "health-pip";
        private const string HealthPipLostClass = "health-pip--lost";

        private readonly GameData _gameData;
        private readonly KeybindingsService _keybindings;
        private readonly PlayerService _service;
        private readonly PlayData _playData;
        private readonly CheckpointService _checkpoints;
        private readonly GameCycleService _cycle;

        private readonly VisualElement _bar;
        private readonly VisualElement _progressContainer;
        private readonly VisualElement _progress;
        private readonly VisualElement _health;
        private readonly Button _pause;

        // Two parallel lists rather than a list of pairs: the frames are what decides which notches
        // wear the reached class, and they are only ever read together with the elements.
        private readonly ObjectPool<VisualElement> _checkpointPool;
        private readonly List<VisualElement> _checkpointElements;
        private readonly List<int> _checkpointFrames;

        // One pip per life, in the order they are spent - which is the order the list holds them
        // in, so the row needs no state of its own beyond the elements themselves.
        private readonly ObjectPool<VisualElement> _healthPool;
        private readonly List<VisualElement> _healthPips;

        private readonly CompositeDisposable _disposables = new();

        public GameView(GameData gameData, KeybindingsService keybindings, PlayerService service,
            PlayData playData, CheckpointService checkpoints, GameCycleService cycle,
            OnScreenControlsView onScreenControls, VisualElement root) : base(root)
        {
            // Adopted for its initialize/dispose lifecycle only - nothing here reads it, and it reads
            // nothing from here (see OnScreenControlsView's own header).
            AddChild(onScreenControls);

            _gameData = gameData;
            _keybindings = keybindings;
            _service = service;
            _playData = playData;
            _checkpoints = checkpoints;
            _cycle = cycle;

            _bar = root.Q<VisualElement>("hud-bar");
            _progressContainer = root.Q<VisualElement>("progress-container");
            _progress = root.Q<VisualElement>("progress");
            _health = root.Q<VisualElement>("health");
            _pause = root.Q<Button>("pause");

            // A notch carries no inline style of its own any more - what one looks like is
            // GameStyle.uss' business, and only where it sits is this view's. The release hook
            // detaches it, the get hook clears the reached state a previous level left on it.
            _checkpointPool = ObjectPoolFactory.CreateDefault(CreateCheckpointTick,
                element => element.RemoveFromClassList(CheckpointTickReachedClass),
                element => element.RemoveFromHierarchy());
            _checkpointElements = new List<VisualElement>();
            _checkpointFrames = new List<int>();

            _healthPool = ObjectPoolFactory.CreateDefault(CreateHealthPip,
                element => element.RemoveFromClassList(HealthPipLostClass),
                element => element.RemoveFromHierarchy());
            _healthPips = new List<VisualElement>();
        }

        // picking-mode Ignore for the same reason every on-screen control carries it: the bar sits at
        // the bottom edge of a screen played through with a finger, and a notch that accepted a
        // pointer would swallow a touch aimed past it.
        private static VisualElement CreateCheckpointTick()
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList(CheckpointTickClass);
            return element;
        }

        // Ignore for the same reason, and here it matters more: the pip row is area the HUD did not
        // occupy before, sitting directly above a bar a finger already reaches past.
        private static VisualElement CreateHealthPip()
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList(HealthPipClass);
            return element;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _pause.SubscribeCallback<ClickEvent>(Pause).AddTo(_disposables);
            _service.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(_disposables);
            _service.LevelDisposed.Subscribe(_ => OnLevelDisposed()).AddTo(_disposables);
            _service.LevelStarted.Subscribe(_ => OnLevelStarted()).AddTo(_disposables);
            _service.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(_disposables);
            _checkpoints.ReachedChanged.Subscribe(OnCheckpointReached).AddTo(_disposables);
            _cycle.GameDamage.Subscribe(_ => RefreshHealth()).AddTo(_disposables);
            _checkpoints.Respawned.Subscribe(_ => RefreshHealth()).AddTo(_disposables);

            // Applied here as well as on change, for the reason every applier in Services.Root is:
            // settings are read from disk long before this screen loads and raise no event for it,
            // so a player who hid the HUD would see it back on the next run.
            ApplyHud();
            _gameData.OnSettingsChanged += OnSettingsChanged;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _gameData.OnSettingsChanged -= OnSettingsChanged;

            _disposables.Dispose();
        }

        public void Tick()
        {
            if (_playData.levelInitialized)
            {
                var length = new Length(_service.GetLevelPercent(), LengthUnit.Percent);
                _progress.style.width = new StyleLength(length);
            }
        }

        // THREE EVENTS, because the life count moves in three ways and no one of them implies the
        // others: a hit spends one (GameDamage), a respawn hands the whole count back
        // (CheckpointService.Respawned - which fires for the silent rewind AND for the Restart from
        // Checkpoint button), and a new attempt rebuilds the run (LevelStarted, where the row is
        // rebuilt rather than refreshed since the count itself may differ).
        //
        // THE REBUILD READS THE LAUNCH, NOT THE SERVICE, and that is what makes it independent of
        // subscription order rather than merely lucky in it: GameCycleService.Start() is wired to
        // LevelStarted by GameEntryPoint, an IAsyncStartable, so it runs AFTER this view's handler
        // and LifeCount there is still the previous attempt's. A run starts with every life intact,
        // which is exactly what Start() is about to write, so PlayerInfo is the earlier and equal
        // answer.
        //
        // NOTHING IS DRAWN UNDER IMMORTALITY (LifeCount 0, the launch screen's own first option):
        // there is no life to spend, so an empty row is the honest picture rather than a missing one.
        private void RebuildHealth()
        {
            ReleaseHealth();

            var total = _gameData.PlayerInfo.LifeCount;
            if (total <= 0) return;

            _healthPips.Capacity = total;
            for (var i = 0; i < total; i++)
            {
                var pip = _healthPool.Get();
                _healthPips.Add(pip);
                _health.Add(pip);
            }
        }

        private void ReleaseHealth()
        {
            foreach (var pip in _healthPips)
                _healthPool.Release(pip);
            _healthPips.Clear();
        }

        // Spent from the RIGHT, so the pips still lit are the ones nearest the point the progress
        // fill grows from and the row reads left to right like the bar under it does. Clamped
        // because the two events it answers can both arrive against a row built for another run -
        // a stray index is a thrown exception, and this is a HUD.
        private void RefreshHealth()
        {
            var alive = _cycle.LifeCount;
            if (alive < 0) alive = 0;

            for (var i = 0; i < _healthPips.Count; i++)
                _healthPips[i].EnableInClassList(HealthPipLostClass, i >= alive);
        }

        private void OnSettingsChanged(UserSettings _) => ApplyHud();

        // THE MASTER GOES ON THE SCREEN ROOT, so it covers the two below it AND the on-screen touch
        // controls, which are this screen's own drawing as much as the bar is. Opacity multiplies
        // down the tree, so the two individual switches keep working underneath it and nothing has
        // to reason about which of the three won.
        private void ApplyHud()
        {
            var settings = _gameData.Settings?.Interface;

            Root.EnableInClassList(HiddenClass, settings is { ShowGameInterface: false });
            _bar.EnableInClassList(HiddenClass, settings is { ShowGameProgress: false });
            _pause.EnableInClassList(HiddenClass, settings is { ShowGamePause: false });
        }

        private void OnLevelInitialized()
        {
            _progress.style.width = new StyleLength(new Length(0f, LengthUnit.Percent));
        }

        private void OnLevelDisposed()
        {
            ReleaseCheckpoints();
            ReleaseHealth();
        }

        // BUILT ON LevelStarted RATHER THAN LevelInitialized, and the difference is a whole entry
        // path: the Editor -> Game round trip never calls InitLevel (the level is already loaded, see
        // GameEntryPoint), so LevelInitialized does not fire for it and a notch built there would
        // exist on one of the two ways into this screen. Every path ends in Restart, so this one
        // fires for both - at the cost of rebuilding on each restart, which is a pooled loop over at
        // most LevelRules.MaxCheckpointEvents elements.
        //
        // NOTHING IS DRAWN WHEN THE RUN TURNED CHECKPOINTS OFF. A notch the run will never come back
        // to is a promise the bar cannot keep, and the launch screen's own toggle is what decides -
        // so this asks CheckpointService rather than the level, which carries the same checkpoints
        // either way.
        private void RebuildCheckpoints()
        {
            ReleaseCheckpoints();

            // PlayData.levelInitialized is NOT the guard here - InitLevel sets it after the Restart
            // that brings us in, so it still reads false on a fresh load's first LevelStarted.
            if (!_checkpoints.Enabled || !_gameData.ValidLevel) return;

            var checkpoints = _gameData.Level.Game.Events.Checkpoints;
            _checkpointElements.Capacity = checkpoints.Count;
            _checkpointFrames.Capacity = checkpoints.Count;

            foreach (var checkpoint in checkpoints)
            {
                if (!checkpoint.Active) continue;
                var element = _checkpointPool.Get();
                var percent = _service.GetLevelPercent(checkpoint.Frame);
                element.style.left = new StyleLength(new Length(percent, LengthUnit.Percent));
                _checkpointElements.Add(element);
                _checkpointFrames.Add(checkpoint.Frame);
                _progressContainer.Add(element);
            }

            OnCheckpointReached(_checkpoints.Reached);
        }

        private void ReleaseCheckpoints()
        {
            foreach (var checkpointElement in _checkpointElements)
                _checkpointPool.Release(checkpointElement);
            _checkpointElements.Clear();
            _checkpointFrames.Clear();
        }

        // Every notch at or before the reached one, not the reached one alone: a run past three
        // checkpoints has banked three, and one lit notch among three identical ones reads as the
        // other two having been missed.
        private void OnCheckpointReached(Checkpoint reached)
        {
            var reachedFrame = reached?.Frame ?? int.MinValue;
            for (var i = 0; i < _checkpointElements.Count; i++)
                _checkpointElements[i].EnableInClassList(CheckpointTickReachedClass,
                    _checkpointFrames[i] <= reachedFrame);
        }

        private void OnLevelStarted()
        {
            RebuildCheckpoints();
            RebuildHealth();
            Manager.Hide<GameResultView>();
        }

        private void OnLevelStopped()
        {
            Manager.Show<GameResultView>();
        }

        private IDisposable _cancelDisposable;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(OpenPauseView);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void OpenPauseView()
        {
            _service.Pause();
            Manager.Show<GamePauseView>();
        }

        private void Pause(ClickEvent evt)
        {
            _service.Pause();
            Manager.Show<GamePauseView>();
        }
    }
}