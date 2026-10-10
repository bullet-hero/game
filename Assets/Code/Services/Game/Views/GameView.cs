using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Events;
using BH.Services.Game.Services;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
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

        // Zero opacity, not display or visibility: both also stop picking, and hiding the HUD must not
        // take the pause button away. GameStyle.uss carries the rule.
        private const string HiddenClass = "hud-hidden";

        private readonly GameData _gameData;
        private readonly KeybindingsService _keybindings;
        private readonly PlayerService _service;
        private readonly PlayData _playData;
        private readonly CheckpointService _checkpoints;
        private readonly GameCycleService _cycle;

        private readonly VisualElement _bar;
        private readonly VisualElement _progressContainer;
        private readonly VisualElement _progress;
        private readonly Button _pause;

        // Two parallel lists rather than a list of pairs: the frames are what decides which notches
        // wear the reached class, and they are only ever read together with the elements.
        private readonly ObjectPool<VisualElement> _checkpointPool;
        private readonly List<VisualElement> _checkpointElements;
        private readonly List<int> _checkpointFrames;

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
            _pause = root.Q<Button>("pause");

            // A notch carries no inline style of its own any more - what one looks like is
            // GameStyle.uss' business, and only where it sits is this view's. The release hook
            // detaches it, the get hook clears the reached state a previous level left on it.
            _checkpointPool = ObjectPoolFactory.CreateDefault(CreateCheckpointTick,
                element => element.RemoveFromClassList(CheckpointTickReachedClass),
                element => element.RemoveFromHierarchy());
            _checkpointElements = new List<VisualElement>();
            _checkpointFrames = new List<int>();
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

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _pause.SubscribeCallback<ClickEvent>(Pause).AddTo(_disposables);
            _service.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(_disposables);
            _service.LevelDisposed.Subscribe(_ => OnLevelDisposed()).AddTo(_disposables);
            _service.LevelStarted.Subscribe(_ => OnLevelStarted()).AddTo(_disposables);
            _service.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(_disposables);
            _checkpoints.ReachedChanged.Subscribe(OnCheckpointReached).AddTo(_disposables);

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
            TickStartButton();

            if (_playData.levelInitialized)
            {
                var length = new Length(_service.GetLevelPercent(), LengthUnit.Percent);
                _progress.style.width = new StyleLength(length);
            }
        }

        private void OnSettingsChanged(UserSettings _) => ApplyHud();

        // The master goes on the SCREEN ROOT so it covers the on-screen touch controls too; opacity
        // multiplies down the tree, so nothing has to decide which of the three won.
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
        }

        // Built on LevelStarted, not LevelInitialized: the Editor -> Game round trip never calls InitLevel.
        // Nothing is drawn when the run turned checkpoints off; ask CheckpointService, not the level.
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
            Manager.Hide<GameResultView>();
        }

        private void OnLevelStopped()
        {
            Manager.Show<GameResultView>();
        }

        // A pad pauses on START, not Back: Back resolves to East, which is a dash in play. Polled here so
        // one tick decides both directions (a press that opened the pause cannot also close it).
        private void TickStartButton()
        {
            if (!_playData.levelInitialized) return;
            if (!ControlBindings.WasPressed(GamepadButtonMask.Start, Gamepad.current)) return;
            if (Manager.IsVisible<SettingsView>() || Manager.IsVisible<GameResultView>()) return;

            if (Manager.IsVisible<GamePauseView>())
            {
                Manager.Hide<GamePauseView>();
                _service.Resume();
            }
            else
            {
                OpenPauseView();
            }
        }

        private IDisposable _cancelDisposable;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(OnCancel);
        }

        private void OnCancel()
        {
            if (_keybindings.CancelFromGamepad) return;
            OpenPauseView();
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