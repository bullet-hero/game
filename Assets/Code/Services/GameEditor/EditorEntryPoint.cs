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
                // THE RETURN LEG HAS TO RUN FROM A STARTABLE, not from an Initialize. It ends in
                // ObserveStart, which fires LevelStarted synchronously, and EditorAvatarService
                // subscribes to that in its own Initialize - VContainer runs every IInitializable
                // before any IStartable, so an entry point is the first moment every subscriber of
                // this scope is in place. Firing it from another Initialize would depend on the
                // registration order inside EditorScope, which nothing else here relies on.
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

        // ValueClampReporter is static because a clamp happens inside a VisualElement, which nothing
        // injects into - so this is where the editor claims it, and the only place in the project
        // that does. Routed to UserLogger rather than BHLogger so the message lands in the console
        // the author already has open next to the field they just typed into.
        //
        // Restored on Dispose for the same reason EditorAudioMuteService restores its mute flag:
        // the scope outlives nothing, but the static does, and leaving it pointing at a disposed
        // UserLogger would make the next screen's first clamp report into a dead object.
        private void BindValueClampReporter()
        {
            _previousClampSink = ValueClampReporter.Sink;
            _previousClampEnabled = ValueClampReporter.Enabled;

            ValueClampReporter.Sink = _userLogger.Warn;
            ValueClampReporter.Enabled = _gameData.Settings.GameEditor.Interface.LogValueClamps;
        }

        // AN EDITOR SESSION READS ITS AUDIO, it does not only play it: the timeline draws a waveform
        // out of AudioClip.GetData and the playhead seeks to an exact frame, and a clip kept
        // compressed answers neither - GetData returns nothing at all and a seek lands on the
        // nearest packet. So the editor decodes on every platform, phone included, and pays the
        // memory the game declines to (Core's AudioLoadPlanner has the numbers).
        //
        // Claimed here rather than in EditorScope because it must be set BEFORE a level is opened,
        // and GameData.SetMeta is what splices it into the ResourceContext. Restored on Dispose for
        // the same reason the clamp reporter above is: GameData outlives this scope, and leaving the
        // editor's answer on it would carry ~90 MB a track into every level played afterwards.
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