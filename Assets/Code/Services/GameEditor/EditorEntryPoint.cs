using System;
using System.Threading;
using BH.Services.GameEditor.Views;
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

        public EditorEntryPoint(ViewManager viewManager, GameData gameData)
        {
            _viewManager = viewManager;
            _gameData = gameData;
        }
        
        // Returning from a Play session started via EditorLevelView (GameData.IsEditorRoundTrip)
        // should drop straight back into the same open level, not the level picker - every other
        // exit path from Game clears PlayerInfo before leaving (see GamePauseView/GameResultView),
        // so IsEditorRoundTrip surviving here can only mean "came back from our own Play button".
        // GameEntryPoint also skipped DisposeLevel/ClearLevel on this trip (see
        // GameData.IsEditorRoundTrip), so Level/LevelState are still loaded - no need to reload
        // from disk via EditorService.LoadLevelAsync, just consume the signal and resume editing.
        public UniTask StartAsync(CancellationToken token = new())
        {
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
        public void Dispose()
        {

        }
    }
}