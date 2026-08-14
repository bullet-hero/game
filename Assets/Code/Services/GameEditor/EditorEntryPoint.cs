using System;
using System.Threading;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared;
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

        private Action<string> _previousClampSink;
        private bool _previousClampEnabled;

        public EditorEntryPoint(ViewManager viewManager, GameData gameData,
            EditorSettings settings, UserLogger userLogger)
        {
            _viewManager = viewManager;
            _gameData = gameData;
            _settings = settings;
            _userLogger = userLogger;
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
            ValueClampReporter.Enabled = _settings.LogValueClamps;
        }

        public void Dispose()
        {
            ValueClampReporter.Sink = _previousClampSink;
            ValueClampReporter.Enabled = _previousClampEnabled;
        }
    }
}
