using System;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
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
    // from the panel. Finishing is the only thing here that writes the flag.

    /// <summary> Drives the tutorial's steps from the sandbox's avatar and arena. </summary>
    public class SandboxTutorialService : IStartable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;
        private readonly GameCycleService _gameCycle;
        private readonly SandboxAvatarService _avatar;
        private readonly SandboxArenaService _arena;
        private readonly AppAudioService _audio;

        private readonly TutorialProgress _progress = new();
        private readonly Subject<TutorialStep> _stepChanged = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly CancellationTokenSource _cancellation = new();

        private bool _damaged;
        private bool _modeConfirmed;

        public SandboxTutorialService(GameData gameData, FileLoaderService fileLoader, GameCycleService gameCycle,
            SandboxAvatarService avatar, SandboxArenaService arena, AppAudioService audio)
        {
            _audio = audio;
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

        public void Start()
        {
            _gameCycle.GameDamage.Subscribe(_ => _damaged = true).AddTo(_disposables);

            if (!_gameData.Settings.TutorialCompleted) Begin();
        }

        /// <summary> Starts the tutorial from its first step. </summary>
        public void Begin()
        {
            _progress.Restart();
            _damaged = false;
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

            var sample = new TutorialSample(_gameData.PlayerTime.DeltaTime, _avatar.DistanceMoved,
                _avatar.DashCount, _damaged, _arena.HazardsAlive, _modeConfirmed);
            _damaged = false;
            _modeConfirmed = false;

            var tick = _progress.Advance(sample);
            if (tick.Fire) _arena.Fire(tick.Attack);

            // An OUTCOME each time, never an action: a step passed, or a hit set one back. The
            // tutorial's own sounds are the only feedback here that the player did not press for.
            if (tick.Failed) _audio.PlayUi(UiSound.Error);
            if (!tick.StepChanged) return;

            _audio.PlayUi(UiSound.Confirm);
            _stepChanged.OnNext(_progress.Step);
            if (!_progress.IsDone) return;

            Running = false;
            MarkCompletedAsync().Forget();
        }

        public void Dispose()
        {
            _cancellation.Cancel();
            _cancellation.Dispose();
            _disposables.Dispose();
            _stepChanged.Dispose();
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
