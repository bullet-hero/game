using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.GameEditor
{
    public class EditorEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly ViewManager _viewManager;
        private readonly GameData _gameData;
        private readonly EditorSettings _settings;
        private readonly UserLogger _userLogger;
        private readonly LoadingScreenService _loading;
        private readonly AudioApplier _audio;
        private readonly PlayerService _playerService;
        private readonly LevelSettingsView _levelSettings;

        private Action<string> _previousClampSink;
        private bool _previousClampEnabled;
        private AudioLoadMode _previousAudioLoadMode;

        public EditorEntryPoint(ViewManager viewManager, GameData gameData,
            EditorSettings settings, UserLogger userLogger, LoadingScreenService loading,
            AudioApplier audio, PlayerService playerService, LevelSettingsView levelSettings)
        {
            _levelSettings = levelSettings;
            _viewManager = viewManager;
            _gameData = gameData;
            _settings = settings;
            _userLogger = userLogger;
            _loading = loading;
            _audio = audio;
            _playerService = playerService;
        }

        public UniTask StartAsync(CancellationToken token = new())
        {
            BindValueClampReporter();
            ClaimAudioLoadMode();
            _audio.ClaimEditorFader();

            if (_gameData.IsEditorRoundTrip && _gameData.ValidLevel && _gameData.MetaInfo.IsValid())
            {
                // The return leg runs from a STARTABLE: it ends in ObserveStart, which fires LevelStarted
                // synchronously, and EditorAvatarService subscribes in its own Initialize; VContainer runs
                // every IInitializable before any IStartable.
                _playerService.ResumeEditingExistingLevel(_gameData.EditorPlayback);

                // Read BEFORE the handoff is consumed: PlayerInfo is the options Back to Options restores.
                var backToOptions = _gameData.TryTakeLaunchOptions(out var options);

                // Both halves of the handoff are consumed together: after these two lines this is an
                // ordinary editor session with a level open.
                _gameData.ClearEditorPlayback();
                _gameData.ClearPlayerInfo();

                _viewManager.Show<EditorView>();

                // Level Settings goes OVER the editor screen, exactly as opening it by hand does, so
                // closing it lands on the editor.
                if (backToOptions) _levelSettings.ShowPlayTab(options);
            }
            else
            {
                // A Back to Options that could not resume the level has nothing to reopen.
                _gameData.TryTakeLaunchOptions(out _);

                _viewManager.Show<EditorView>();
                _viewManager.Show<EditorSettingsView>();
            }

            // The editor itself loads nothing - both branches above only show a screen. Opening a level
            // from the picker is a separate operation with its own session (`EditorService`).
            _loading.EndScreenLoad();

            return UniTask.CompletedTask;
        }

        // ValueClampReporter is static (a clamp happens inside a VisualElement nothing injects into); the
        // editor claims it, routed to UserLogger so the message lands in the console beside the field.
        // Restored on Dispose: the static outlives the scope.
        private void BindValueClampReporter()
        {
            _previousClampSink = ValueClampReporter.Sink;
            _previousClampEnabled = ValueClampReporter.Enabled;

            ValueClampReporter.Sink = _userLogger.Warn;
            ValueClampReporter.Enabled = _gameData.Settings.GameEditor.Interface.LogValueClamps;
        }

        // An editor session READS its audio (waveform via AudioClip.GetData, exact-frame seeks), which a
        // compressed clip cannot answer, so it decodes on every platform (AudioLoadPlanner has the numbers).
        // Set BEFORE a level opens (GameData.SetMeta); restored on Dispose, as GameData outlives the scope.
        private void ClaimAudioLoadMode()
        {
            _previousAudioLoadMode = _gameData.AudioLoadMode;
            _gameData.AudioLoadMode = AudioLoadPlanner.Resolve(editorSession: true,
                InputPlatformRules.Resolve(UnityEngine.Application.isMobilePlatform));
        }

        public void Dispose()
        {
            ValueClampReporter.Sink = _previousClampSink;
            ValueClampReporter.Enabled = _previousClampEnabled;

            _gameData.AudioLoadMode = _previousAudioLoadMode;
            _audio.ReleaseEditorFader();
        }
    }
}