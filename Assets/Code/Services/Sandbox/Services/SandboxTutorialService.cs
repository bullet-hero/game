using System;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Services.Root.Services;
using BH.SDK.Models;
using BH.Services.Shared;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Tutorial;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Sandbox.Services
{
    // A THIN ADAPTER over Services.Shared's TutorialProgress, which holds every rule: this reads the
    // avatar's totals and the arena's hazard count into a sample, fires what a tick asks for, and
    // writes the flag when the last step is done. Nothing about WHEN a step passes lives here.
    //
    // It RUNS from the moment the sandbox opens while UserSettings.TutorialCompleted is unset - that
    // is the state a Yes to the menu's offer leaves - and otherwise only once the player starts it
    // from the panel, or picks a step there. Finishing - every step actually passed - is the only
    // thing here that writes the flag, and the only thing that counts a completion in the statistics.
    //
    // A DEATH IS A SAMPLE LIKE ANY OTHER, and it is fed before the respawn is waited out: the step
    // restarts the moment the avatar goes, and nothing advances again until it is back.

    /// <summary> Drives the tutorial's steps from the sandbox's avatar and arena. </summary>
    public class SandboxTutorialService : IStartable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;
        private readonly GameCycleService _gameCycle;
        private readonly SandboxAvatarService _avatar;
        private readonly SandboxArenaService _arena;
        private readonly AppAudioService _audio;
        private readonly StatisticsService _statistics;

        private readonly TutorialProgress _progress = new();
        private readonly Subject<TutorialStep> _stepChanged = new();
        private readonly Subject<TutorialStep> _stepFailed = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly CancellationTokenSource _cancellation = new();

        private bool _damaged;
        private bool _died;
        private bool _modeConfirmed;
        private bool _completionCounted;

        public SandboxTutorialService(GameData gameData, FileLoaderService fileLoader, GameCycleService gameCycle,
            SandboxAvatarService avatar, SandboxArenaService arena, AppAudioService audio,
            StatisticsService statistics)
        {
            _audio = audio;
            _statistics = statistics;
            _gameData = gameData;
            _fileLoader = fileLoader;
            _gameCycle = gameCycle;
            _avatar = avatar;
            _arena = arena;
        }

        /// <summary> Whether the tutorial is being played right now. </summary>
        public bool Running { get; private set; }

        /// <summary> The step the player is on. </summary>
        public TutorialStep Step => _progress.Step;

        /// <summary> How far into the current step, 0 to 1. </summary>
        public float StepFraction => _progress.StepFraction;

        /// <summary> Fires with the new step whenever it moves, and when the tutorial (re)starts. </summary>
        public IObservable<TutorialStep> StepChanged => _stepChanged;

        /// <summary> Fires with the step a setback just hit - a hit, a death, a ring that ran out. </summary>
        public IObservable<TutorialStep> StepFailed => _stepFailed;

        /// <summary> Whether <paramref name="step"/> has been passed in this run of the tutorial. </summary>
        public bool IsPassed(TutorialStep step) => _progress.IsPassed(step);

        /// <summary> Whether <paramref name="step"/> was set back and not passed since. </summary>
        public bool IsFailed(TutorialStep step) => _progress.IsFailed(step);

        public void Start()
        {
            _gameCycle.GameDamage.Subscribe(_ => _damaged = true).AddTo(_disposables);
            _gameCycle.GameDeath.Subscribe(_ => _died = true).AddTo(_disposables);

            // Quick Setup's "open the tutorial" is the other way in: it asks for a run even when the
            // tutorial was finished before, and the ask is spent here so a later visit is ordinary.
            var requested = _gameData.TutorialRequested;
            _gameData.TutorialRequested = false;

            if (requested || !_gameData.Settings.TutorialCompleted) Begin();
        }

        /// <summary> Starts the tutorial from its first step. </summary>
        public void Begin()
        {
            _progress.Restart();
            _completionCounted = false;
            Resume();
        }

        /// <summary> Plays <paramref name="step"/> from its start, passed or not - starting the
        /// tutorial there if it is not running. What was passed stays passed. </summary>
        public void Select(TutorialStep step)
        {
            _progress.Select(step);
            Resume();
        }

        private void Resume()
        {
            _damaged = false;
            _died = false;
            _modeConfirmed = false;
            Running = true;
            _stepChanged.OnNext(_progress.Step);
        }

        /// <summary> Stops the tutorial where it is, without marking it done. </summary>
        public void Stop() => Running = false;

        /// <summary> The Choose-mode step's answer: the player kept the mode the panel shows. </summary>
        public void ConfirmMode() => _modeConfirmed = true;

        public void Tick()
        {
            if (!Running || !_arena.IsRunning) return;
            if (!_died && _arena.IsRespawning) return;

            var sample = new TutorialSample(_gameData.PlayerTime.DeltaTime, _avatar.DistanceMoved,
                _avatar.DashCount, _damaged, _arena.HazardsAlive, _modeConfirmed, _died);
            _damaged = false;
            _died = false;
            _modeConfirmed = false;

            var step = _progress.Step;
            var tick = _progress.Advance(sample);
            if (tick.Fire) _arena.Fire(tick.Attack, tick.Pace);

            // An OUTCOME each time, never an action: a step passed, or a setback. The tutorial's own
            // sounds are the only feedback here that the player did not press for.
            if (tick.Failed)
            {
                _audio.PlayUi(UiSound.Error);
                _stepFailed.OnNext(step);
            }

            if (!tick.StepChanged) return;

            _audio.PlayUi(UiSound.Confirm);
            _stepChanged.OnNext(_progress.Step);
            if (!_progress.IsDone) return;

            Running = false;
            if (!_completionCounted)
            {
                _completionCounted = true;
                _statistics.AddTutorialCompletion();
            }

            MarkCompletedAsync().Forget();
        }

        public void Dispose()
        {
            _cancellation.Cancel();
            _cancellation.Dispose();
            _disposables.Dispose();
            _stepChanged.Dispose();
            _stepFailed.Dispose();
        }

        private async UniTaskVoid MarkCompletedAsync()
        {
            if (_gameData.Settings.TutorialCompleted) return;
            _gameData.Settings.TutorialCompleted = true;

            try
            {
                await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                    _gameData.Settings, token: _cancellation.Token);
                _gameData.SettingsChanged();
            }
            catch (OperationCanceledException)
            {
                // The sandbox closed inside the debounce; the flag is still set in memory, and the
                // next save of any setting carries it.
            }
            catch (Exception exception)
            {
                BHLogger.LogError($"Could not save the finished tutorial: {exception}");
            }
        }
    }
}