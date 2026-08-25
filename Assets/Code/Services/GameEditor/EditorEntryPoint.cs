using System;
using System.Threading;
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

        private Action<string> _previousClampSink;
        private bool _previousClampEnabled;

        public EditorEntryPoint(ViewManager viewManager, GameData gameData,
            EditorSettings settings, UserLogger userLogger, LoadingScreenService loading)
        {
            _viewManager = viewManager;
            _gameData = gameData;
            _settings = settings;
            _userLogger = userLogger;
            _loading = loading;
        }

        public UniTask StartAsync(CancellationToken token = new())
        {
            BindValueClampReporter();

            if (_gameData.IsEditorRoundTrip && _gameData.ValidLevel && _gameData.MetaInfo.IsValid())
            {
                _gameData.ClearPlayerInfo();
                _viewManager.Show<EditorView>();
            }
            else
            {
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

        public void Dispose()
        {
            ValueClampReporter.Sink = _previousClampSink;
            ValueClampReporter.Enabled = _previousClampEnabled;
        }
    }
}